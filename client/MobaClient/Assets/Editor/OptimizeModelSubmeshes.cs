using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Moba.Client.Editor
{
    /// <summary>
    /// Collapses redundant multi-submesh slots on champion/minion SkinnedMeshRenderers into a single
    /// submesh (1 DrawCall per unit) while preserving 100% of vertices, normals, UVs, boneWeights,
    /// bindposes, and Legacy Animation tracks [STEP-06A Leverage 3].
    /// </summary>
    public sealed class OptimizeModelSubmeshes : AssetPostprocessor
    {
        private void OnPostprocessModel(GameObject root)
        {
            if (root == null || string.IsNullOrEmpty(assetPath))
            {
                return;
            }
            string normalized = assetPath.Replace('\\', '/');
            if (!normalized.Contains("/Resources/Models/"))
            {
                return;
            }

            SkinnedMeshRenderer[] smrs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < smrs.Length; i++)
            {
                SkinnedMeshRenderer smr = smrs[i];
                if (smr == null || smr.sharedMesh == null)
                {
                    continue;
                }
                Mesh mesh = smr.sharedMesh;
                if (mesh.subMeshCount <= 1)
                {
                    continue;
                }

                // Skip merging submeshes that carry distinct named materials on champions (e.g. hidden spell/weapon FX submeshes)
                // while always collapsing multi-submesh minions and identical-material meshes into 1 DrawCall.
                Material[] mats = smr.sharedMaterials;
                bool isMinion = normalized.Contains("/minion_");
                if (!isMinion && mats != null && mats.Length > 1)
                {
                    bool allSame = true;
                    Material firstMat = mats[0];
                    for (int m = 1; m < mats.Length; m++)
                    {
                        if (mats[m] != firstMat) { allSame = false; break; }
                    }
                    if (!allSame)
                    {
                        continue;
                    }
                }

                List<int> mergedTriangles = new List<int>(mesh.triangles.Length);
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    mergedTriangles.AddRange(mesh.GetTriangles(s));
                }

                mesh.subMeshCount = 1;
                mesh.SetTriangles(mergedTriangles, 0, true);
                mesh.RecalculateBounds();

                if (mats != null && mats.Length > 1)
                {
                    smr.sharedMaterials = new Material[] { mats[0] };
                }
            }
        }
    }
}
