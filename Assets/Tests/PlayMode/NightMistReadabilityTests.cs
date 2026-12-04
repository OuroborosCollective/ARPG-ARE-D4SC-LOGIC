#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>The cold night mist may soften the ground. It must not hide it from the player's camera.</summary>
    public sealed class NightMistReadabilityTests : EntryArtRuntimeFixture
    {
        // Photograph() returns 640 x 400 pixels, bottom row first. The lower 240 rows hold ground and lower walls.
        private const int Width = 640, GroundRows = 240;

        private struct Veil
        {
            public float Covered, Gain, Blue;
            public int Visible;
            public override string ToString()
            {
                return string.Format(CultureInfo.InvariantCulture,
                    "verdeckt={0:F3} aufhellung={1:F1} blaustich={2:F1} sichtbar={3}", Covered, Gain, Blue, Visible);
            }
        }

        private static Veil Measure(Color32[] with, Color32[] without)
        {
            var veil = new Veil();
            int ground = Width * GroundRows, covered = 0;
            double gain = 0, blue = 0;
            for (int i = 0; i < with.Length; i++)
            {
                int dr = with[i].r - without[i].r, dg = with[i].g - without[i].g, db = with[i].b - without[i].b;
                if (Mathf.Abs(dr) + Mathf.Abs(dg) + Mathf.Abs(db) > 24) veil.Visible++;
                if (i >= ground) continue;
                float lift = .2126f * dr + .7152f * dg + .0722f * db;
                if (lift > 40f) covered++;
                gain += lift;
                blue += db - dr;
            }
            veil.Covered = covered / (float)ground;
            veil.Gain = (float)(gain / ground);
            veil.Blue = (float)(blue / ground);
            return veil;
        }

        private FullScreenPassRendererFeature Mist()
        {
            var renderer = Camera.main.GetUniversalAdditionalCameraData().scriptableRenderer;
            var features = (List<ScriptableRendererFeature>)typeof(ScriptableRenderer)
                .GetProperty("rendererFeatures", Hidden).GetValue(renderer);
            return (FullScreenPassRendererFeature)features.Single(f => f && f.GetType().Name == "AshenOutdoorFogFeature");
        }

        /// <summary>A fresh arrival in Aschengrenze, seen through the rig's own travel framing.</summary>
        private Vector3[] ArriveInVillage()
        {
            var profile = CharacterProgression.CreateEntryProfile();
            typeof(CharacterProgression).GetMethod("EnterVillage", Hidden).Invoke(profile, null);
            Boot(profile);
            Present();
            var camera = Camera.main;
            var rig = camera.GetComponent<ArenaCameraRig>();
            rig.SnapToTarget();
            Present();
            Assert.IsTrue(Game.IsVillage, "Die Probe braucht die Ankunft in Aschengrenze.");
            Assert.IsTrue(rig.OutdoorFogAllowed && RenderSettings.fog, "Die Probe braucht den Außendunst der Nacht.");
            Vector3 eye = camera.transform.position;
            TestContext.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "Spielkamera Auge={0} Blick={1} Held=({2:F2}, {3:F2})", eye.ToString("F2"),
                camera.transform.forward.ToString("F2"), Game.PlayerXmm / 1000f, Game.PlayerZmm / 1000f));
            return new[] { eye, eye + camera.transform.forward * 8f };
        }

        [UnityTest, Timeout(360000)]
        public IEnumerator VillageGroundStaysReadableUnderTheNightMist()
        {
            var view = ArriveInVillage();
            yield return null;
            var mist = Mist();
            Assert.IsTrue(mist.isActive, "Die Probe braucht die echte Kamerafunktion.");
            ulong hash = Game.ComputeWorldHash();
            var first = Photograph("nachtdunst-dorf-kontrolle", view[0], view[1]);
            var with = Photograph("nachtdunst-dorf-mit", view[0], view[1]);
            Color32[] without;
            try
            {
                mist.SetActive(false);
                without = Photograph("nachtdunst-dorf-ohne", view[0], view[1]);
            }
            finally { mist.SetActive(true); }
            Veil noise = Measure(with, first), veil = Measure(with, without);
            TestContext.WriteLine("Wiederholung: " + noise);
            TestContext.WriteLine("Nachtdunst: " + veil);
            Assert.AreEqual(hash, Game.ComputeWorldHash(), "Die Aufnahme darf die Simulation nicht verändern.");
            Assert.Less(noise.Visible, 2000, "Das feste Vergleichsbild muss stabil sein.");
            Assert.LessOrEqual(veil.Covered, .08f, "Der Nachtdunst verdeckt den Boden vor der Spielkamera.");
            Assert.LessOrEqual(veil.Gain, 14f, "Der Nachtdunst hellt die Aschennacht zu einer Fläche auf.");
            Assert.Greater(veil.Visible, noise.Visible + 1500, "Der Nachtdunst bleibt als dünner Schleier sichtbar.");
        }

        private struct Candidate
        {
            public string Name;
            public float Density, Ambient, MaskOffset, MaskLength, MaskFalloff, GradientBlend;
            public Color Colour, Bottom, Top;
            public bool Lamps;
        }

        private static Candidate Ash(string name, float density, float ambient, float offset, float length, float falloff, bool lamps = false)
        {
            return new Candidate
            {
                Name = name, Density = density, Ambient = ambient, MaskOffset = offset, MaskLength = length,
                MaskFalloff = falloff, GradientBlend = .65f, Lamps = lamps,
                Colour = new Color(.42f, .45f, .50f), Bottom = new Color(.33f, .37f, .44f), Top = new Color(.42f, .39f, .42f)
            };
        }

        /// <summary>Tuning aid. Compares mist values on an in-memory copy of the settings and restores them.</summary>
        [UnityTest, Explicit("Abstimmhilfe: vergleicht Dunstwerte und stellt das Material wieder her."), Timeout(900000)]
        public IEnumerator MistCandidates()
        {
            var view = ArriveInVillage();
            yield return null;
            var mist = Mist();
            var material = mist.passMaterial;
            var saved = new Material(material);
            var candidates = new[]
            {
                Ash("b-dichte030", .030f, .50f, .5f, 1.0f, 4f),
                Ash("c-dichte018", .018f, .50f, .5f, 1.0f, 4f),
                Ash("d-dichte012", .012f, .50f, .5f, 1.0f, 4f),
                Ash("e-dichte018-umgebung025", .018f, .25f, .5f, 1.0f, 4f),
                Ash("f-dichte030-umgebung025-weich", .030f, .25f, .5f, 1.6f, 2f),
                Ash("g-dichte018-umgebung035-weich", .018f, .35f, .5f, 1.6f, 2f),
                Ash("h-dichte024-umgebung030-tief", .024f, .30f, .2f, 1.4f, 2f),
                Ash("i-dichte024-umgebung030-tief-lampen", .024f, .30f, .2f, 1.4f, 2f, true)
            };
            try
            {
                mist.SetActive(false);
                var without = Photograph("dunstwahl-ohne", view[0], view[1]);
                mist.SetActive(true);
                var current = Photograph("dunstwahl-a-bestand", view[0], view[1]);
                TestContext.WriteLine("a-bestand: " + Measure(current, without));
                foreach (var c in candidates)
                {
                    material.CopyPropertiesFromMaterial(saved);
                    material.SetFloat("_Density", c.Density);
                    material.SetFloat("_Ambient_Light_Scale", c.Ambient);
                    material.SetFloat("_Height_Mask_Offset", c.MaskOffset);
                    material.SetFloat("_Height_Mask_Length", c.MaskLength);
                    material.SetFloat("_Height_Mask_Falloff", c.MaskFalloff);
                    material.SetFloat("_Height_Gradient_Blend", c.GradientBlend);
                    material.SetColor("_Colour", c.Colour);
                    material.SetColor("_Height_Gradient_Colour_Bottom", c.Bottom);
                    material.SetColor("_Height_Gradient_Colour_Top", c.Top);
                    if (c.Lamps)
                    {
                        material.SetFloat("_ENABLE_ADDITIONAL_LIGHTS", 1f);
                        material.EnableKeyword("_ENABLE_ADDITIONAL_LIGHTS");
                    }
                    var photo = Photograph("dunstwahl-" + c.Name, view[0], view[1]);
                    TestContext.WriteLine(c.Name + ": " + Measure(photo, without));
                }
            }
            finally
            {
                material.CopyPropertiesFromMaterial(saved);
                Object.Destroy(saved);
                mist.SetActive(true);
            }
            TestContext.WriteLine("Bilder: " + System.IO.Path.Combine(Application.temporaryCachePath, "AshenCryptFigurenMarkt"));
        }
    }
}
#endif
