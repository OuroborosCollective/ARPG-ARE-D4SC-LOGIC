#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AreArpg.PlayMode.Tests
{
    // Do not change global physics flags or the colliders of the real game.
    public sealed class MansionPhysics874Tests
    {
        readonly List<Mesh> owned = new List<Mesh>();
        Scene scene;
        static Vector3 Point(BinaryReader input) => new Vector3(input.ReadSingle(),input.ReadSingle(),input.ReadSingle());
        static BinaryReader Input(string path,string pin) =>
            new BinaryReader(new MemoryStream(PortalObservation874.Verified(path,pin)));

        int Measure(string file,string sha,string probes)
        {
            var root=new GameObject("874 isolated contacts");
            SceneManager.MoveGameObjectToScene(root,scene);
            var physics=scene.GetPhysicsScene();
            var unique=new HashSet<string>();
            int stoneTris=0;
            using(var src=Input(file,sha))
            {
                Assert.AreEqual("OWP1",Encoding.ASCII.GetString(src.ReadBytes(4)));
                Assert.AreEqual(62,src.ReadInt32());
                for(int i=0;i<62;i++)
                {
                    var name=Encoding.UTF8.GetString(src.ReadBytes(src.ReadInt32()));
                    Assert.IsTrue(unique.Add(name));
                    var v=new Vector3[src.ReadInt32()];var t=new int[3*src.ReadInt32()];
                    for(int j=0;j<v.Length;j++)v[j]=Point(src);
                    for(int j=0;j<t.Length;j++)t[j]=src.ReadInt32();
                    var m=new Mesh {name=name, indexFormat=UnityEngine.Rendering.IndexFormat.UInt32,vertices=v,triangles=t};
                    owned.Add(m);m.RecalculateBounds();
                    if(i<58){StringAssert.StartsWith("ContactStone",name);stoneTris+=t.Length/3;}
                    if(i>=59)Assert.That(m.bounds.min.y,Is.EqualTo(22.06925f).Within(.003f));
                    var part=new GameObject(name);part.transform.SetParent(root.transform,false);
                    part.layer=i<58?11:i==58?12:13;
                    part.AddComponent<MeshCollider>().sharedMesh=m;
                }
                Assert.AreEqual(src.BaseStream.Length,src.BaseStream.Position);
                Assert.AreEqual(2672,stoneTris);
            }
            Physics.SyncTransforms();
            int supported=0,openBefore=0,closed=0;
            float highest=0;
            using(var p=Input(probes,"e4127db4eb3134e983c1773f3e6dcf4e4796fd274ecd36a0f4f5bad341d8ed34"))
            {
                Assert.AreEqual(3674,p.ReadInt32());
                for(int i=0;i<3674;i++)
                {
                    var q=Point(p);
                    if(physics.Raycast(q+Vector3.up*.005f,Vector3.down,out var hit,.055f,1<<11,QueryTriggerInteraction.Ignore))
                    {supported++;highest=Mathf.Max(highest,q.y-hit.point.y);}
                }
                for(int i=0;i<1215;i++)
                {
                    var a=Point(p);var b=Point(p);
                    Assert.That((a-b).magnitude,Is.EqualTo(2.4f).Within(.001f));
                    if(!physics.Raycast(a,b-a,out _,2.4f,1<<12,QueryTriggerInteraction.Ignore))openBefore++;
                    if(physics.Raycast(a,b-a,out _,2.4f,1<<13,QueryTriggerInteraction.Ignore))closed++;
                }
                Assert.AreEqual(p.BaseStream.Length,p.BaseStream.Position);
            }
            root.SetActive(false);Physics.SyncTransforms();
            TestContext.WriteLine($"874_PHYSICS {Path.GetFileName(file)} supported={supported} max={highest:F6} initialOpen={openBefore} closed={closed}");
            Assert.AreEqual(3674,supported);Assert.LessOrEqual(highest,.05f);Assert.AreEqual(1215,openBefore);
            return 1215-closed;
        }

        [UnityTest]
        public IEnumerator SouthDoorSeamAndStoneSupports()
        {
            var qa=Environment.GetEnvironmentVariable("QA874");
            var authored=Environment.GetEnvironmentVariable("QA874_ART");
            var probes=Path.Combine(authored,"ExteriorProbes.bytes");
            scene=SceneManager.CreateScene("Mansion874Physics",new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            Assert.AreNotEqual(Physics.defaultPhysicsScene,scene.GetPhysicsScene());
            int old=Measure(Path.Combine(qa,"control-v4.bytes"),"d957a5e7f359dafd2f75fe1670913ee44cbaf691d42ee0c12d67656bce0cd29a",probes);
            yield return null;
            int current=Measure(Path.Combine(authored,"v6-detail.bytes"),"662c670e97bc1bd5f750a56e8df78937d68ab0b760ab1c646d5532b4d45c1ef7",probes);
            Assert.AreEqual(27,old,"negative control must reproduce the original seam");
            Assert.Zero(current,"closed door still admits rays");
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if(scene.IsValid() && scene.isLoaded)yield return SceneManager.UnloadSceneAsync(scene);
            foreach(var m in owned)if(m)UnityEngine.Object.Destroy(m);
            owned.Clear();
        }
    }
}
#endif
