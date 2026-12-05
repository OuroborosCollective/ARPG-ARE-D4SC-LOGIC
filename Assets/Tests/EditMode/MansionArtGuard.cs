using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace AreArpg.EditMode.Tests
{
    /// <summary>
    /// The Mansion modules and the Wildwood scene are licensed private art. A source-only checkout has neither and
    /// ignores these placement tests; a checkout that has only one of them is broken and fails.
    /// </summary>
    internal static class MansionArtGuard
    {
        internal const string ScenePath = "Assets/PrivateArt/Ressourcenland/Ressourcenland_Wildwood.unity";

        internal static void Require(string prefabPath)
        {
            bool scene = File.Exists(ScenePath);
            bool prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null;
            if (!scene && !prefab)
                Assert.Ignore("The licensed Mansion art is unavailable in this source-only checkout.");
            Assert.IsTrue(scene && prefab, "Mansion art is only partly provisioned: scene " + scene + ", " +
                Path.GetFileName(prefabPath) + " " + prefab + ".");
        }
    }
}
