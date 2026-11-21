using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace EdgePals.EditorTools.Build
{
    /// <summary>
    /// P16: turns a Unity BuildReport into a plain size report - the output size and the packed
    /// assets grouped by category (textures, meshes, audio, shaders, fonts, animation, scripts and
    /// data, other) with the twenty largest files - written next to the build under
    /// Builds/Reports/ (git-ignored).
    /// </summary>
    public static class EdgePalsBuildReport
    {
        public const string ReportFolder = "Builds/Reports";

        public static string Write(BuildReport report, string name, string outputPath)
        {
            var categories = new Dictionary<string, ulong>();
            var largest = new List<(string path, ulong size)>();
            foreach (PackedAssets packed in report.packedAssets)
            {
                foreach (PackedAssetInfo info in packed.contents)
                {
                    string category = Category(info.type, info.sourceAssetPath);
                    categories.TryGetValue(category, out ulong total);
                    categories[category] = total + info.packedSize;
                    largest.Add((string.IsNullOrEmpty(info.sourceAssetPath) ? info.type.Name : info.sourceAssetPath, info.packedSize));
                }
            }

            ulong outputBytes = OutputSize(outputPath, report);
            var text = new StringBuilder();
            text.AppendLine("EdgePals build size report - " + name);
            text.AppendLine("Result: " + report.summary.result + ", platform " + report.summary.platform + ", " +
                            report.summary.totalTime.TotalSeconds.ToString("0") + " s");
            text.AppendLine("Output: " + outputPath + "  " + Mb(outputBytes) + " (Unity's total: " + Mb(report.summary.totalSize) + ")");
            text.AppendLine("Shaders: " + EdgePalsShaderStripper.Describe());
            text.AppendLine();
            text.AppendLine("Packed assets by category (uncompressed in the player data):");
            foreach (KeyValuePair<string, ulong> pair in categories.OrderByDescending(p => p.Value))
            {
                text.AppendLine("  " + pair.Key.PadRight(18) + Mb(pair.Value).PadLeft(10));
            }

            text.AppendLine();
            text.AppendLine("Largest 20 files:");
            foreach ((string path, ulong size) in largest.OrderByDescending(l => l.size).Take(20))
            {
                text.AppendLine("  " + Mb(size).PadLeft(9) + "  " + path);
            }

            Directory.CreateDirectory(ReportFolder);
            string file = Path.Combine(ReportFolder, name + "_size.txt");
            File.WriteAllText(file, text.ToString());
            Debug.Log("[EdgePals] Size report written to " + file + ":\n" + text);
            return file;
        }

        private static ulong OutputSize(string outputPath, BuildReport report)
        {
            // An APK or AAB is the whole install; a Windows .exe is only the launcher next to its data folder.
            if (File.Exists(outputPath) && !outputPath.EndsWith(".exe"))
            {
                return (ulong)new FileInfo(outputPath).Length;
            }

            string folder = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
            {
                ulong total = 0;
                foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
                {
                    if (!file.Contains("_BurstDebugInformation_DoNotShip") && !file.Contains("_BackUpThisFolder"))
                    {
                        total += (ulong)new FileInfo(file).Length;
                    }
                }

                return total;
            }

            return report.summary.totalSize;
        }

        private static string Category(System.Type type, string path)
        {
            string name = type != null ? type.Name : string.Empty;
            if (name.Contains("Texture") || name == "Sprite" || name == "Cubemap")
            {
                return "Textures";
            }

            if (name == "Mesh")
            {
                return "Meshes";
            }

            if (name == "AudioClip")
            {
                return "Audio";
            }

            if (name == "Shader" || name == "ComputeShader" || name == "ShaderVariantCollection")
            {
                return "Shaders";
            }

            if (name == "Font" || name == "TMP_FontAsset" || (path != null && path.EndsWith(".ttf")))
            {
                return "Fonts";
            }

            if (name.Contains("Animation") || name == "Avatar")
            {
                return "Animation";
            }

            if (name == "MonoScript" || name == "MonoBehaviour" || name == "TextAsset")
            {
                return "Scripts and data";
            }

            if (name == "Material")
            {
                return "Materials";
            }

            return "Other";
        }

        private static string Mb(ulong bytes)
        {
            return (bytes / 1048576.0).ToString("0.00") + " MB";
        }
    }
}
