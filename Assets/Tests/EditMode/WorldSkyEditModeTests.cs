using NUnit.Framework;
using UnityEngine;

namespace AreArpg.EditMode.Tests
{
    /// <summary>Tests the actual imported URP sky shader, not a substitute material.</summary>
    public class WorldSkyEditModeTests
    {
        [Test]
        public void MobileSkyShaderImportsWithMoonCloudAndStarControls()
        {
            var shader = Resources.Load<Shader>("AshenWorldSky");
            Assert.IsNotNull(shader, "A real sky shader must be packed into Resources for Android");
            Assert.IsTrue(shader.isSupported, "URP sky shader must be supported by this Unity graphics context");
            var material = new Material(shader);
            try
            {
                Assert.IsTrue(material.HasProperty("_MoonDirection"), "Moon direction follows the tracked Core clock");
                Assert.That(material.GetFloat("_Daylight"), Is.Zero);
                Assert.That(material.GetFloat("_MoonRadius"), Is.InRange(.06f,.13f));
                Assert.IsTrue(material.HasProperty("_MoonPhase"), "The moon wanes to a crescent and returns to full");
                Assert.That(material.GetFloat("_MoonPhase"), Is.Zero, "The material starts as the full moon");
                Assert.IsTrue(material.HasProperty("_CloudAmount"), "The mobile reduction toggle must lower cloud cost");
                Assert.IsTrue(material.HasProperty("_StarAmount"), "Night needs visible stars without any simulation authority");
            }
            finally { Object.DestroyImmediate(material); }
        }
    }
}
