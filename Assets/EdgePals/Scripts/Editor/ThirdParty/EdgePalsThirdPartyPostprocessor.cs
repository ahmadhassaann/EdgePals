using UnityEditor;

namespace EdgePals.EditorTools.ThirdParty
{
    /// <summary>
    /// Import rules for everything under Assets/ThirdParty/, applied automatically.
    ///
    /// Models: file scale (the prop baker normalises each prop to its real-world height),
    /// medium mesh compression, no read/write, no lightmap UVs, no cameras or lights, and no
    /// animation unless the file sits in an "Animated" folder. Materials are imported embedded
    /// only so the baker can read each pack's colours; the game never uses them - every prop
    /// is drawn with the EdgePals toon materials.
    ///
    /// Textures: mipmaps, at most 512 px for props and 1024 px for pets, ASTC on Android.
    /// </summary>
    internal sealed class EdgePalsThirdPartyPostprocessor : AssetPostprocessor
    {
        private const string Root = "Assets/ThirdParty/";

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Root))
            {
                return;
            }

            var model = (ModelImporter)assetImporter;
            model.useFileScale = true;
            model.globalScale = 1f;
            model.meshCompression = ModelImporterMeshCompression.Medium;
            model.isReadable = false;
            model.generateSecondaryUV = false;
            model.importCameras = false;
            model.importLights = false;
            model.importVisibility = false;
            model.importAnimation = assetPath.Contains("/Animated/");
            model.animationCompression = ModelImporterAnimationCompression.Optimal;
            model.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            model.materialLocation = ModelImporterMaterialLocation.InPrefab;
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root))
            {
                return;
            }

            var texture = (TextureImporter)assetImporter;
            int maxSize = assetPath.Contains("/Pets/") ? 1024 : 512;
            texture.mipmapEnabled = true;
            texture.maxTextureSize = maxSize;
            texture.sRGBTexture = !assetPath.ToLowerInvariant().Contains("normal");

            TextureImporterPlatformSettings android = texture.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = maxSize;
            android.format = TextureImporterFormat.ASTC_6x6;
            texture.SetPlatformTextureSettings(android);
        }
    }
}
