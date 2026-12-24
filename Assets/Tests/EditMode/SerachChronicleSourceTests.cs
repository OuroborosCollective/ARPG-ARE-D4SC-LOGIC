using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace AreArpg.EditMode.Tests
{
    public sealed class SerachChronicleSourceTests
    {
        private const string Pack = "Assets/Blue Olive Studio/Magic Spellbook & Book Stand – Wizard Props/";

        [TestCase(Pack + "URP/Magic Book-Stand 4.prefab", true)]
        [TestCase(Pack + "URP/Magic Book-Stand.prefab", false)]
        [TestCase(Pack + "URP/Magic Book-Stand 3.prefab", false)]
        [TestCase(Pack + "URP/Magic Book-Opened.prefab", false)]
        [TestCase(Pack + "Built-In/Magic Book-Stand 4.prefab", false)]
        [TestCase(Pack + "Source/Mesh/Magic Book-Stand 1.fbx", false)]
        [TestCase("Assets/PrivateArt/Magic Props/URP/Book_Stand.prefab", true)]
        [TestCase("Assets/Unrelated/URP/Magic Book-Stand 4.prefab", false)]
        public void ChronicleSelectsOnlyTheReviewedOpenBookAssembly(string path, bool expected)
        {
            var builder = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("AreArpg.EditorTools.SerachChronicleBuilder")).FirstOrDefault(t => t != null);
            Assert.IsNotNull(builder);
            var candidate = builder.GetMethod("IsChronicleCandidate", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(candidate);
            Assert.AreEqual(expected, candidate.Invoke(null, new object[] { path }));
        }
    }
}
