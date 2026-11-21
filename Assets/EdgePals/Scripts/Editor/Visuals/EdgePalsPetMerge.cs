using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace EdgePals.EditorTools.Visuals
{
    /// <summary>
    /// Merges each placeholder pet's many primitive parts into two vertex-coloured meshes: one
    /// under "Body" and one under "Tail" - the only two transforms the RunnerAnimationController
    /// moves. A pet drops from ~15 draw calls to 2, which is what lets four pets fit the Vivo Y20
    /// budget.
    ///
    /// While merging it adds two cheap touches of cuteness: slightly bigger eyes with a white
    /// highlight, and pink blush cheeks. Colliders and gameplay components are not touched.
    /// Already-merged pets are left alone.
    /// </summary>
    internal static class EdgePalsPetMerge
    {
        private static readonly Color Highlight = Color.white;
        private static readonly Color Blush = new Color(1f, 0.62f, 0.68f);

        public static int MergeAllPets(Material petMaterial, string meshFolder)
        {
            int merged = 0;
            foreach (GameObject prefab in EdgePalsVisualsContent.LoadPetPrefabs())
            {
                if (MergePet(AssetDatabase.GetAssetPath(prefab), petMaterial, meshFolder))
                {
                    merged++;
                }
            }

            return merged;
        }

        private static bool MergePet(string path, Material material, string meshFolder)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Transform body = root.transform.Find("Body");
                if (body == null)
                {
                    Debug.LogWarning("[EdgePals] Pet " + path + " has no 'Body'. Not merged.");
                    return false;
                }

                Transform tail = body.Find("Tail");
                string prefabName = System.IO.Path.GetFileNameWithoutExtension(path);

                bool changed = MergeInto(body, tail, "BodyMesh", meshFolder + "/" + prefabName + "_Body.asset", material, true);
                if (tail != null)
                {
                    changed |= MergeInto(tail, null, "TailMesh", meshFolder + "/" + prefabName + "_Tail.asset", material, false);
                }

                if (changed)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }

                return changed;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static bool MergeInto(Transform owner, Transform exclude, string mergedName, string meshPath,
            Material material, bool addFace)
        {
            var builder = new EdgePalsMeshBuilder();
            var merged = new List<GameObject>();
            Matrix4x4 toOwner = owner.worldToLocalMatrix;

            foreach (MeshRenderer renderer in owner.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (renderer.gameObject.name == mergedName || renderer.gameObject == owner.gameObject)
                {
                    continue;
                }

                if (exclude != null && renderer.transform.IsChildOf(exclude))
                {
                    continue;
                }

                var filter = renderer.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null)
                {
                    continue;
                }

                Color color = renderer.sharedMaterial != null && renderer.sharedMaterial.HasProperty("_BaseColor")
                    ? renderer.sharedMaterial.GetColor("_BaseColor")
                    : Color.white;

                Matrix4x4 m = toOwner * renderer.transform.localToWorldMatrix;
                bool isEye = addFace && renderer.name.StartsWith("Eye");
                if (isEye)
                {
                    // Bigger eyes read as younger and friendlier.
                    m *= Matrix4x4.Scale(Vector3.one * 1.3f);
                }

                if (!builder.AppendPrimitive(filter.sharedMesh.name, m, color))
                {
                    builder.AppendMesh(filter.sharedMesh, m, color);
                }

                if (isEye)
                {
                    builder.Sphere(m * Matrix4x4.Translate(new Vector3(0.16f, 0.2f, 0.36f)), Vector3.one * 0.15f, 6, 4, Highlight);
                }

                if (addFace && renderer.name == "Head")
                {
                    builder.Sphere(m * Matrix4x4.Translate(new Vector3(-0.30f, -0.10f, 0.36f)), new Vector3(0.09f, 0.055f, 0.04f), 8, 6, Blush);
                    builder.Sphere(m * Matrix4x4.Translate(new Vector3(0.30f, -0.10f, 0.36f)), new Vector3(0.09f, 0.055f, 0.04f), 8, 6, Blush);
                }

                merged.Add(renderer.gameObject);
            }

            if (merged.Count == 0)
            {
                return false;
            }

            for (int i = 0; i < merged.Count; i++)
            {
                if (merged[i] != null && merged[i].transform.childCount == 0)
                {
                    Object.DestroyImmediate(merged[i]);
                }
                else if (merged[i] != null)
                {
                    // Keep anything with children (their transforms may be animated); drop only the drawing.
                    Object.DestroyImmediate(merged[i].GetComponent<MeshRenderer>());
                    Object.DestroyImmediate(merged[i].GetComponent<MeshFilter>());
                }
            }

            Mesh mesh = EdgePalsVisualsContent.SaveMesh(builder.ToMesh(mergedName, new Vector3(0.3f, 20f, 0.3f)), meshPath);

            Transform existing = owner.Find(mergedName);
            GameObject mergedObject = existing != null ? existing.gameObject : new GameObject(mergedName);
            mergedObject.transform.SetParent(owner, false);
            mergedObject.transform.localPosition = Vector3.zero;
            mergedObject.transform.localRotation = Quaternion.identity;
            mergedObject.transform.localScale = Vector3.one;
            EdgePalsVisualsContent.SetVisual(mergedObject, mesh, material, false);
            return true;
        }
    }
}
