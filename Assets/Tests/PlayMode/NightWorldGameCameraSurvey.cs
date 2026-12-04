#if UNITY_EDITOR
using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using AreArpg.Core;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    /// <summary>Survey for the art plan, not a gate: every entry place through the rig's own framing.</summary>
    public sealed class NightWorldGameCameraSurvey : EntryArtRuntimeFixture
    {
        private const int W = 1152, H = 648;
        private static string Folder => Path.Combine(Application.temporaryCachePath, "AshenBestand");
        private readonly StringBuilder _index = new StringBuilder();

        private void Install(CharacterProgression profile, int depth)
        {
            var sim = new ArenaSimulation(71, profile, depth, LootCatalog.Version1);
            typeof(ArenaRuntime).GetMethod("InstallNewRun", Hidden).Invoke(_runtime, new object[] { sim, "Bestand" });
        }

        private static bool Call(CharacterProgression profile, string method)
        {
            return (bool)typeof(CharacterProgression).GetMethod(method, Hidden).Invoke(profile, null);
        }

        /// <summary>Walks through the normal simulation. A blocked way is reported, the survey goes on.</summary>
        private bool Go(long x, long z)
        {
            for (int tick = 0; tick < 400; tick++)
            {
                long dx = x - Game.PlayerXmm, dz = z - Game.PlayerZmm;
                if (System.Math.Abs(dx) < 600 && System.Math.Abs(dz) < 600) { Game.SetMoveInput(0, 0); return true; }
                if (Game.GameOver) return false;
                Game.SetMoveInput(System.Math.Abs(dx) < 500 ? 0 : System.Math.Sign(dx) * 10000,
                    System.Math.Abs(dz) < 500 ? 0 : System.Math.Sign(dz) * 10000);
                Game.Step();
            }
            Game.SetMoveInput(0, 0);
            return false;
        }

        private void Shot(string label)
        {
            Present();
            var cam = Camera.main;
            cam.GetComponent<ArenaCameraRig>().SnapToTarget();
            Present();
            var target = RenderTexture.GetTemporary(W, H, 24);
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            var previous = cam.targetTexture; var active = RenderTexture.active;
            try
            {
                cam.targetTexture = target; cam.Render(); RenderTexture.active = target;
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
                File.WriteAllBytes(Path.Combine(Folder, label + ".jpg"), tex.EncodeToJPG(88));
            }
            finally
            {
                cam.targetTexture = previous; RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(target); Object.Destroy(tex);
            }
            _index.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0}\t{1}\t{2:F1}\t{3:F1}\t{4}\t{5}\t{6}\t{7:F4}\t{8}\t{9}\t{10}", label, Game.CurrentAreaId,
                Game.PlayerXmm / 1000f, Game.PlayerZmm / 1000f, WorldHorizonSite.For(Game) ?? "-",
                WorldHorizonSite.IsOutdoors(Game) ? "aussen" : "innen", RenderSettings.fog ? "nebel" : "klar",
                RenderSettings.fogDensity, ColorUtility.ToHtmlStringRGB(RenderSettings.ambientLight),
                cam.transform.position.ToString("F1"), Game.GameOver ? "tot" : "lebt"));
        }

        private static readonly string[] Names =
        {
            "", "", "aschengrenze", "wegwacht", "radmacherhof", "gewoelbelager", "stifterhalle", "schiefernest",
            "westwald", "baerengalerie", "zollkai", "schlackenschmiede"
        };

        [UnityTest, Explicit("Bestandsaufnahme für den Gestaltungsplan; keine Abnahme."), Timeout(1500000)]
        public IEnumerator EveryEntryPlaceThroughTheGameCamera()
        {
            Directory.CreateDirectory(Folder);
            foreach (string old in Directory.GetFiles(Folder)) File.Delete(old);
            _index.AppendLine("bild\tgebiet\tx\tz\tort\tlage\tnebel\tdichte\tumgebung\tkamera\theld");

            Boot(CharacterProgression.CreateEntryProfile());
            yield return null; yield return null;
            Shot("akt01a-startkrypta-ankunft");
            long x0 = Game.PlayerXmm, z0 = Game.PlayerZmm;
            _index.AppendLine("# krypta nord=" + Go(x0, z0 + 7000)); Shot("akt01a-startkrypta-nord");
            _index.AppendLine("# krypta ost=" + Go(x0 + 7000, Game.PlayerZmm)); Shot("akt01a-startkrypta-ost");
            _index.AppendLine("# krypta west=" + Go(x0 - 7000, Game.PlayerZmm)); Shot("akt01a-startkrypta-west");
            yield return null;

            var court = CharacterProgression.CreateEntryProfile();
            _index.AppendLine("# EnterCourt=" + Call(court, "EnterCourt"));
            Install(court, 1);
            yield return null; yield return null;
            Shot("akt01b-graebervorhof-ankunft");
            x0 = Game.PlayerXmm; z0 = Game.PlayerZmm;
            _index.AppendLine("# hof nord=" + Go(x0, z0 + 9000)); Shot("akt01b-graebervorhof-nord");
            _index.AppendLine("# hof weiter=" + Go(x0, z0 + 18000)); Shot("akt01b-graebervorhof-glockenhof");
            yield return null;

            var kiln = CharacterProgression.CreateEntryProfile();
            _index.AppendLine("# EnterCourt=" + Call(kiln, "EnterCourt") + " EnterKilnYard=" + Call(kiln, "EnterKilnYard"));
            Install(kiln, 1);
            yield return null; yield return null;
            Shot("akt01c-brennerhof-ankunft");
            x0 = Game.PlayerXmm; z0 = Game.PlayerZmm;
            _index.AppendLine("# brennerhof ost=" + Go(x0 + 6000, z0)); Shot("akt01c-brennerhof-ost");
            _index.AppendLine("# brennerhof nord=" + Go(Game.PlayerXmm, z0 + 6000)); Shot("akt01c-brennerhof-nord");
            yield return null;

            foreach (int act in new[] { 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 })
            {
                CharacterProgression p;
                if (act == 11) p = new CharacterProgression();
                else
                {
                    p = CharacterProgression.CreateEntryProfile();
                    typeof(CharacterProgression).GetProperty("EntryAct").SetValue(p, act);
                }
                Install(p, act == 11 ? 2 : 1);
                yield return null; yield return null;
                string tag = "akt" + act.ToString("00", CultureInfo.InvariantCulture) + "-" + Names[act];
                Shot(tag + "-ankunft");
                var c = RegionalCourt.For(act);
                if (c == null)
                {
                    x0 = Game.PlayerXmm; z0 = Game.PlayerZmm;
                    _index.AppendLine("# " + tag + " nord=" + Go(x0, z0 + 9000)); Shot(tag + "-nord");
                    _index.AppendLine("# " + tag + " ost=" + Go(x0 + 9000, Game.PlayerZmm)); Shot(tag + "-ost");
                    yield return null;
                    continue;
                }
                bool way = Go(0, c.Centre * 1000L);
                if (act == 2) { way &= Go(0, -9000); way &= Go(22000, -9000); }
                if (act == 11) { way &= Go(0, -11000); way &= Go(23000, -11000); }
                way &= Go((c.Threshold - 1) * 1000L, c.Centre * 1000L); Shot(tag + "-hof-schwelle");
                way &= Go((c.Hall + 1) * 1000L, c.Centre * 1000L); Shot(tag + "-hof-halle");
                way &= Go((c.End - 2) * 1000L, c.Centre * 1000L); Shot(tag + "-hof-ende");
                _index.AppendLine("# " + tag + " weg=" + way);
                yield return null;
            }
            File.WriteAllText(Path.Combine(Folder, "index.tsv"), _index.ToString());
            TestContext.WriteLine("Bilder: " + Folder);
            Assert.Greater(Directory.GetFiles(Folder, "*.jpg").Length, 30, "Die Bestandsaufnahme braucht ihre Bilder.");
        }
    }
}
#endif
