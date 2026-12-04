using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

internal static class FjordProofReadback
{
    public static void ReadArt()
    {
        const string route = "Assets/Resources/ARE/Visuals/FjordCastleRoute.prefab";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(route);
        if (!prefab) throw new InvalidOperationException("The private castle route prefab did not import");
        var paths = AssetDatabase.GetDependencies(route, true).Where(p => p.StartsWith("Assets/", StringComparison.Ordinal))
            .OrderBy(p => p, StringComparer.Ordinal).ToArray();
        if (paths.Length < 4) throw new InvalidOperationException("The castle prefab has no meaningful asset dependency closure");
        var proof = Environment.GetEnvironmentVariable("NIGHT_PROOF");
        File.WriteAllLines(Path.Combine(proof,"night-art-deps.txt"),paths);
        var renderers = prefab.GetComponentsInChildren<Renderer>(true);
        var missing = renderers.Count(r => r.sharedMaterials.Any(m => !m || !m.shader));
        Debug.Log($"FJORD_ASSET_IMPORT paths={paths.Length} renderers={renderers.Length} missingMaterials={missing}");
        if (missing > 0) throw new InvalidOperationException($"Missing materials on {missing} renderers");
    }
}
