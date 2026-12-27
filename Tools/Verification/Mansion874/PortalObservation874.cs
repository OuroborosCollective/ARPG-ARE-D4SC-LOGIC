#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using AreArpg.Core;
using AreArpg.TestFixtures;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor;

namespace AreArpg.PlayMode.Tests
{
    internal sealed class PortalObservation874
    {
        readonly MeshRenderer[] renderers;
        internal readonly GameObject Root;
        public bool Closed => renderers[0].enabled && renderers[1].enabled;
        public bool Open => !renderers[0].enabled && !renderers[1].enabled;

        internal PortalObservation874(Scene scene)
        {
            Root=scene.GetRootGameObjects().Single(r=>r.name=="Mansion_Suedportal874");
            Assert.IsTrue(Root.activeInHierarchy);
            renderers=Enumerable.Range(0,3).Select(i=>Root.transform.Find("874-"+i).GetComponent<MeshRenderer>()).ToArray();
            Assert.IsEmpty(Root.GetComponentsInChildren<Collider>(true));
            var b=renderers[0].bounds;b.Encapsulate(renderers[1].bounds);
            Assert.AreEqual(672993,Mathf.FloorToInt(b.min.x*1000f));
            Assert.AreEqual(675297,Mathf.CeilToInt(b.max.x*1000f));
            Assert.AreEqual(261598,Mathf.FloorToInt(b.min.z*1000f));
            Assert.AreEqual(262215,Mathf.CeilToInt(b.max.z*1000f));
            var anchor=scene.GetRootGameObjects().Single(o=>o.name=="Bauwerke").transform.Find("HauntedMansion_Seitenpfad/Mansion_Eingang");
            Assert.IsNotNull(anchor);
            var original=anchor.GetComponent<MeshRenderer>().bounds;
            Assert.IsTrue(original.Intersects(b),"V6 is not at the original door");
        }

        internal static byte[] Verified(string path,string pin)
        {
            var bytes=File.ReadAllBytes(path);
            using(var h=SHA256.Create())
                Assert.AreEqual(pin,BitConverter.ToString(h.ComputeHash(bytes)).Replace("-","").ToLowerInvariant(),path);
            return bytes;
        }

        internal int PixelContribution(Camera camera, string label)
        {
            Assert.IsTrue(Closed); Assert.IsTrue(renderers[2].enabled);
            var before=camera.targetTexture;var active=RenderTexture.active;
            var target=RenderTexture.GetTemporary(960,540,24);
            var pixels=new Texture2D(960,540,TextureFormat.RGB24,false);
            Color32[] ReadFrame(string suffix)
            {
                camera.targetTexture=target;camera.Render();RenderTexture.active=target;
                pixels.ReadPixels(new Rect(0,0,960,540),0,0);pixels.Apply();
                string path=Path.Combine(Environment.GetEnvironmentVariable("QA874_OUT"),label+suffix+".png");
                File.WriteAllBytes(path,pixels.EncodeToPNG());return pixels.GetPixels32();
            }
            try
            {
                // A/B/A at the same camera pose. Reject pixels that also change on the control repeat.
                var a=ReadFrame("-closed");
                renderers[0].enabled=renderers[1].enabled=false;
                var b=ReadFrame("-hidden");
                renderers[0].enabled=renderers[1].enabled=true;
                var c=ReadFrame("-repeat");int n=0;
                int Delta(Color32 k, Color32 l)=>Math.Abs(k.r-l.r)+Math.Abs(k.g-l.g)+Math.Abs(k.b-l.b);
                for(int i=0;i<a.Length;i++)
                    if(Delta(a[i],c[i])<6 && Delta(a[i],b[i])>36 && Delta(b[i],c[i])>36)n++;
                TestContext.WriteLine("V6_ACTUAL_CAMERA "+label+" changed="+n);
                return n;
            }
            finally
            {
                renderers[0].enabled=renderers[1].enabled=true;
                camera.targetTexture=before;RenderTexture.active=active;
                RenderTexture.ReleaseTemporary(target);UnityEngine.Object.Destroy(pixels);
            }
        }
    }
}
#endif
