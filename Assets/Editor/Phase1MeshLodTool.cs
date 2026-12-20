using System.IO;
using UnityEditor;
using UnityEngine;

namespace BreathAndBullet.Editor
{
    /// <summary>
    /// Phase 1 utility: enables Unity 6 native Mesh LOD generation on FlipGameDev cliff & small rock FBX assets
    /// and ensures small decorative rocks cull cleanly at distance for Meta Quest 2 performance.
    /// </summary>
    public static class Phase1MeshLodTool
    {
        private static readonly string[] RockFbxFolders =
        {
            "Assets/Extern/FlipGameDev/Terrain&GrassPack/Art/Meshes/Rocks",
            "Assets/Extern/FlipGameDev/Terrain&GrassPack/Art/Meshes/Rocks_Small"
        };

        private static readonly string[] SmallRockPrefabFolders =
        {
            "Assets/Extern/FlipGameDev/Terrain&GrassPack/Prefabs/Rocks_Small",
            "Assets/Extern/FlipGameDev/Terrain&GrassPack/Prefabs/Rocks_Variation"
        };

        [MenuItem("Breath & Bullet/Phase 1/Generate Mesh LODs (FlipGameDev Rocks)")]
        public static void GenerateFlipGameDevRockMeshLods()
        {
            int reimportedCount = 0;

            foreach (string folder in RockFbxFolders)
            {
                if (!AssetDatabase.IsValidFolder(folder))
                    continue;

                string[] guids = AssetDatabase.FindAssets("t:Model", new[] { folder });
                foreach (string guid in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase))
                        continue;

                    var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                    if (importer == null)
                        continue;

                    if (!importer.generateMeshLods)
                    {
                        importer.generateMeshLods = true;
                        importer.SaveAndReimport();
                        reimportedCount++;
                    }
                }
            }

            int smallPrefabCount = AddCullLodGroupToSmallRocks();
            AssetDatabase.SaveAssets();

            Debug.Log($"[Phase1MeshLodTool] Mesh LODs enabled on {reimportedCount} FlipGameDev rock FBX(s). " +
                      $"Cull LODGroup ensured on {smallPrefabCount} small rock prefab(s).");
        }

        private static int AddCullLodGroupToSmallRocks()
        {
            int updated = 0;

            foreach (string folder in SmallRockPrefabFolders)
            {
                if (!AssetDatabase.IsValidFolder(folder))
                    continue;

                string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { folder });
                foreach (string guid in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    string fileName = Path.GetFileNameWithoutExtension(path);

                    // Only add aggressive distance culling to small/road rocks, not large piles if used near cliffs.
                    if (!fileName.StartsWith("Rock_Small") && !fileName.StartsWith("Road_Rocks"))
                        continue;

                    using (var scope = new PrefabUtility.EditPrefabContentsScope(path))
                    {
                        GameObject root = scope.prefabContentsRoot;
                        if (root.GetComponent<LODGroup>() != null)
                            continue;

                        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
                        if (renderers == null || renderers.Length == 0)
                            continue;

                        var lodGroup = root.AddComponent<LODGroup>();
                        lodGroup.SetLODs(new[]
                        {
                            new LOD(0.025f, renderers) // Cull small rocks below 2.5% screen height (matches Holotna Pebbles)
                        });
                        lodGroup.RecalculateBounds();
                        updated++;
                    }
                }
            }

            return updated;
        }
    }
}
