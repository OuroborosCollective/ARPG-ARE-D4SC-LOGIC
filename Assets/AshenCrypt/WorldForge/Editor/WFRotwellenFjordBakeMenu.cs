using System;
using System.IO;
using System.Linq;
using AshenCrypt.WorldForge.Core;
using UnityEditor;
using UnityEngine;

namespace AshenCrypt.WorldForge.EditorTools
{
    /// <summary>Backt den Rotwellen-Fjord im Editor. Gleiche Regel wie die übrigen Grenzregionen: veröffentlichte Bytes bleiben.</summary>
    public static class WFRotwellenFjordBakeMenu
    {
        [MenuItem("Tools/World Forge/Grenzregion/Rotwellen-Fjord backen")]
        public static void Bake()
        {
            string path = WFRotwellenFjordPlan.ResourceFolder + "/" + WFRotwellenFjordPlan.AssetName + ".bytes";
            byte[] bytes = WFRotwellenFjordPlan.Bake().ToBytes();
            if (File.Exists(path))
            {
                if (!File.ReadAllBytes(path).SequenceEqual(bytes))
                    throw new InvalidOperationException("Veröffentlichte Fjordkarte weicht ab; neue Version backen: " + path);
            }
            else File.WriteAllBytes(path, bytes);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("ROTWELLEN_FJORD " + path + " " + ForgedWorldMap.FromBytes(bytes).ContentHash.ToString("X16"));
        }
    }
}
