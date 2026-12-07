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
    /// <summary>Picture book of the first crypt for the owner's art review; not a gate.</summary>
    public sealed class GothicCryptLookbook : EntryArtRuntimeFixture
    {
        private const int W = 1152, H = 648;
        private static string Folder => Path.Combine(Application.temporaryCachePath, "AshenGotik");
        private readonly StringBuilder _index = new StringBuilder();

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

        private void Save(Camera cam, string label)
        {
            var target = RenderTexture.GetTemporary(W, H, 24);
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            var previous = cam.targetTexture; var active = RenderTexture.active;
            try
            {
                cam.targetTexture = target; cam.Render(); RenderTexture.active = target;
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
                File.WriteAllBytes(Path.Combine(Folder, label + ".jpg"), tex.EncodeToJPG(90));
            }
            finally
            {
                cam.targetTexture = previous; RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(target); Object.Destroy(tex);
            }
            long tris = 0; int drawn = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r.isVisible) continue;
                var f = r.GetComponent<MeshFilter>(); if (!f || !f.sharedMesh) continue;
                drawn++; for (int i = 0; i < f.sharedMesh.subMeshCount; i++) tris += f.sharedMesh.GetIndexCount(i) / 3;
            }
            _index.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0}\t{1}\t{2}\t{3}\t{4}\t{5:F4}\t{6}",
                label, cam.transform.position.ToString("F1"), cam.transform.eulerAngles.ToString("F0"), drawn, tris,
                RenderSettings.fogDensity, ColorUtility.ToHtmlStringRGB(RenderSettings.ambientLight)));
        }

        private void GameShot(string label)
        {
            Present();
            var cam = Camera.main;
            cam.GetComponent<ArenaCameraRig>().SnapToTarget();
            Present();
            Save(cam, label);
        }

        private void FreeShot(string label, Vector3 eye, Vector3 focus, float fov = 60f)
        {
            Present();
            var cam = Camera.main;
            var rig = cam.GetComponent<ArenaCameraRig>();
            Vector3 p = cam.transform.position; Quaternion q = cam.transform.rotation; float f = cam.fieldOfView; bool on = rig.enabled;
            try
            {
                rig.enabled = false;
                cam.transform.position = eye; cam.transform.rotation = Quaternion.LookRotation(focus - eye, Vector3.up); cam.fieldOfView = fov;
                Save(cam, label);
            }
            finally { cam.transform.position = p; cam.transform.rotation = q; cam.fieldOfView = f; rig.enabled = on; }
        }

        [UnityTest, Explicit("Bilderbuch der Startkrypta für die Gestaltungsabnahme; keine Abnahme."), Timeout(600000)]
        public IEnumerator StartkryptaLookbook()
        {
            Directory.CreateDirectory(Folder);
            foreach (string old in Directory.GetFiles(Folder)) File.Delete(old);
            _index.AppendLine("bild\tkamera\twinkel\tsichtbareRenderer\tsichtbareDreiecke\tnebel\tumgebung");
            Boot(CharacterProgression.CreateEntryProfile());
            yield return null; yield return null;
            GameShot("01-spiel-ankunft");
            FreeShot("02-langhaus-nach-norden", new Vector3(0f, 3.2f, -23f), new Vector3(0f, 15f, 28f));
            FreeShot("03-langhaus-nach-sueden", new Vector3(0f, 3.2f, 21f), new Vector3(0f, 12f, -28f));
            FreeShot("04-gewoelbe", new Vector3(0f, 2.5f, -12f), new Vector3(0f, 43f, 4f), 70f);
            FreeShot("05-seitenschiff-west", new Vector3(-21.5f, 2.6f, -25f), new Vector3(-21.5f, 8f, 28f));
            FreeShot("06-ostwand", new Vector3(2f, 3f, 0f), new Vector3(28f, 8f, 3f));
            FreeShot("07-ueberblick", new Vector3(-11f, 22f, -25f), new Vector3(7f, 6f, 22f), 70f);
            FreeShot("08-nordportal", new Vector3(0f, 2.2f, 6f), new Vector3(0f, 12f, 28f));
            long x0 = Game.PlayerXmm, z0 = Game.PlayerZmm;
            _index.AppendLine("# nord=" + Go(x0, z0 + 7000)); GameShot("09-spiel-nord");
            _index.AppendLine("# west=" + Go(x0 - 9000, Game.PlayerZmm)); GameShot("10-spiel-west");
            yield return null;
            File.WriteAllText(Path.Combine(Folder, "index.tsv"), _index.ToString());
            TestContext.WriteLine("Bilder: " + Folder);
            Assert.GreaterOrEqual(Directory.GetFiles(Folder, "*.jpg").Length, 10, "Das Bilderbuch braucht seine Bilder.");
        }
    }
}
#endif
