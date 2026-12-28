#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AreArpg.PlayMode.Tests
{
    // Private QA overlay only. Compare the original four routes to the new hub
    // using separate native physics scenes. Never add either export to a Player.
    public sealed class OpenWorldExportPhysics874Tests
    {
        const int GroundLayer = 8;
        const int Mask = 1 << GroundLayer;
        const string HubDigest = "fd3f1f69374cbed593217808b08d7adf07ea8a477a9c20e00aec290aedac0674";
        const string OldDigest = "ab188ffecb946609dc87d9fddcf89cbd9dd7029e6c9bb77a31ae73129b31897e";
        static readonly Vector2[] Neighbours = {
            new Vector2(.002f,0), new Vector2(-.002f,0), new Vector2(0,.002f), new Vector2(0,-.002f)
        };
        [Serializable] public sealed class Point { public float x,z; }
        [Serializable] public sealed class Route { public string name; public Point[] points; }
        [Serializable] public sealed class Hit { public string name; public float height; }
        [Serializable] public sealed class Sample
        {
            public float x,z,height;
            public bool hasGround,exact_boundary;
            public Hit[] hits;
        }
        [Serializable] public sealed class Source
        {
            public Route[] routes;
            public Sample[] samples;
            public string terrainSHA,sourceSHA;
            public int meshCount,vertices,triangles;
        }

        Scene scene;
        PhysicsScene world;
        readonly List<Mesh> owned = new List<Mesh>();
        readonly RaycastHit[] seamBuffer = new RaycastHit[40];
        int edgeCorrections;

        static byte[] Read(string leaf, string digest)
        {
            string root = Environment.GetEnvironmentVariable("ARE_874_PRIVATE_EXPORTS");
            Assert.IsTrue(Path.IsPathRooted(root), "Private export root is required");
            byte[] data = File.ReadAllBytes(Path.Combine(root,leaf));
            using (var h = SHA256.Create())
                Assert.AreEqual(digest,BitConverter.ToString(h.ComputeHash(data)).Replace("-","").ToLowerInvariant(),leaf);
            TestContext.WriteLine(leaf+" SHA-256="+digest);
            return data;
        }

        static Source Json(string name,string digest) =>
            JsonUtility.FromJson<Source>(Encoding.UTF8.GetString(Read(name,digest)));

        GameObject Site(string name)
        {
            var obj = new GameObject(name);
            SceneManager.MoveGameObjectToScene(obj,scene);
            return obj;
        }

        IEnumerator Load(string name,string digest,int expectedParts,int expectedTris,int expectedVertices)
        {
            Assert.IsFalse(Physics.queriesHitBackfaces,"Fixture requires one-sided meshes.");
            Assert.IsFalse(Physics.GetIgnoreLayerCollision(0,GroundLayer),"Controller must collide with actual tiles.");
            scene = SceneManager.CreateScene("Private export physics 874", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            world = scene.GetPhysicsScene();
            Assert.IsTrue(world.IsValid());
            Assert.AreNotEqual(Physics.defaultPhysicsScene,world);
            edgeCorrections = 0;
            int vertices = 0, tris = 0;
            // Read verifies the immutable original before the common OWP1
            // conversion. Read back the indices Unity actually bound as well.
            byte[] data = Read(name, digest);
            var converted = (byte[])data.Clone();
            var reversed = new List<int>();
            using (var reader = new BinaryReader(new MemoryStream(data,false)))
            {
                Assert.AreEqual("OWP1",Encoding.ASCII.GetString(reader.ReadBytes(4)));
                Assert.AreEqual(expectedParts,reader.ReadInt32());
                for(int part=0;part<expectedParts;part++)
                {
                    int length=reader.ReadInt32();
                    Assert.That(length,Is.InRange(1,4095));
                    string key=Encoding.UTF8.GetString(reader.ReadBytes(length));
                    int v=reader.ReadInt32(),t=reader.ReadInt32();
                    Assert.That(v,Is.InRange(3,999999),key);
                    Assert.That(t,Is.InRange(1,1999999),key);
                    var points=new Vector3[v];
                    var indices=new int[3*t];
                    for(int i=0;i<v;i++) points[i]=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                    for(int i=0;i<indices.Length;i++)
                    {
                        indices[i]=reader.ReadInt32();
                        if((uint)indices[i]>=(uint)v) throw new InvalidDataException(key+" invalid vertex");
                    }
                    var mesh=new Mesh {name=key,indexFormat=v>65535 ? IndexFormat.UInt32 : IndexFormat.UInt16};
                    owned.Add(mesh);
                    if (AreArpg.UnityClient.OpenWorldPilotBridgeSurface.SetGroundGeometry(mesh, points, indices))
                        reversed.Add(part);
                    int[] actual = mesh.triangles;
                    Assert.AreEqual(indices.Length, actual.Length);
                    using (var writer = new BinaryWriter(new MemoryStream(converted), Encoding.UTF8, false))
                    {
                        writer.BaseStream.Position = reader.BaseStream.Position - 4L * actual.Length - 12L * v;
                        Assert.AreEqual(v, mesh.vertexCount);
                        foreach (var point in mesh.vertices)
                        {
                            writer.Write(point.x);
                            writer.Write(point.y);
                            writer.Write(point.z);
                        }
                        foreach (int index in actual) writer.Write(index);
                    }
                    mesh.RecalculateBounds();
                    var tile=Site(key);
                    tile.layer=GroundLayer;
                    tile.AddComponent<MeshCollider>().sharedMesh=mesh;
                    vertices+=v; tris+=t;
                    if(part%20==0)yield return null;
                }
                Assert.AreEqual(reader.BaseStream.Length,reader.BaseStream.Position);
            }
            CollectionAssert.AreEqual(digest == OldDigest ? Enumerable.Range(173, 7).ToArray() : Array.Empty<int>(),
                reversed, "Only the seven wholly inverted ground strips require conversion");
            // Independent parse of all 1,039,582 triangles. Same vertices,
            // same face order. Only 1,618 pairs of indices exchanged.
            string expected = digest == OldDigest
                ? "714f480f4ecf991038d675b9fc31a155c62a73f81f72cf55bbcd7fc9d15b63d1"
                : digest;
            using (var h = SHA256.Create())
                Assert.AreEqual(expected, BitConverter.ToString(h.ComputeHash(converted)).Replace("-", "").ToLowerInvariant());
            TestContext.WriteLine($"OWP1 ground winding: {reversed.Count} corrected, readback {expected}");
            Assert.AreEqual(expectedParts,owned.Count);
            Assert.AreEqual(expectedTris,tris);
            Assert.AreEqual(expectedVertices,vertices);
            Physics.SyncTransforms();
            world.Simulate(.02f);
            TestContext.WriteLine($"Actual MeshColliders {owned.Count}, vertices {vertices}, triangles {tris}");
        }

        [UnityTearDown]
        public IEnumerator Discard()
        {
            if (scene.IsValid() && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            foreach (var mesh in owned) if (mesh != null) Object.Destroy(mesh);
            owned.Clear();
            yield return null;
        }

        bool HitAt(float x,float z,out RaycastHit hit) =>
            world.Raycast(new Vector3(x,1000,z),Vector3.down,out hit,2200,Mask,QueryTriggerInteraction.Ignore);

        float Ground(float x,float z)
        {
            if(HitAt(x,z,out var hit))return hit.point.y;
            foreach(var d in Neighbours)
                if(HitAt(x+d.x,z+d.y,out hit)){edgeCorrections++;return hit.point.y;}
            throw new InvalidOperationException($"Missing surface x={x} z={z}");
        }

        void ReadSeam(List<RaycastHit> found,float x,float z)
        {
            int n=world.Raycast(new Vector3(x,1000,z),Vector3.down,seamBuffer,2200,Mask,QueryTriggerInteraction.Ignore);
            Assert.Less(n,seamBuffer.Length,"Raycast hit buffer saturated");
            for(int i=0;i<n;i++)found.Add(seamBuffer[i]);
        }

        static bool Match(RaycastHit hit, Hit expected) =>
            hit.collider.name==expected.name && Mathf.Abs(hit.point.y-expected.height)<=.012f;

        // The long-layout exporter labels X seams. One ray also sits on
        // a transverse tile boundary. Check the actual two source edges and
        // both sides of the contact before accepting either collider there.
        float TileEdgeHeight(string key,float x,float z,bool before)
        {
            var tile=owned.Single(m=>m.name==key);
            var vertices=tile.vertices;
            var indices=tile.triangles;
            float limit=before?vertices.Max(p=>p.z):vertices.Min(p=>p.z);
            Assert.That(Mathf.Abs(limit-z),Is.LessThan(.000001f),key+" transverse boundary");
            for(int i=0;i<indices.Length;i+=3)
                for(int j=0;j<3;j++)
                {
                    var a=vertices[indices[i+j]];
                    var b=vertices[indices[i+(j+1)%3]];
                    if(a.z!=limit || b.z!=limit || a.x==b.x ||
                       x<Mathf.Min(a.x,b.x)||x>Mathf.Max(a.x,b.x)) continue;
                    return Mathf.Lerp(a.y,b.y,(x-a.x)/(b.x-a.x));
                }
            throw new InvalidDataException(key+" no boundary edge at "+x);
        }

        Hit[] TransverseSeam(Sample q)
        {
            const string south="Wildwood_0_5",north="Wildwood_0_6";
            var saved=q.hits.Single(h=>h.name==north);
            float a=TileEdgeHeight(south,q.x,q.z,true),b=TileEdgeHeight(north,q.x,q.z,false);
            Assert.That(Mathf.Abs(a-b),Is.LessThan(.0001f),"Two different terrain heights");
            Assert.That(Mathf.Abs(saved.height-b),Is.LessThan(.0001f),"Export versus source edge");
            var adjacent=new Hit { name=south,height=a };
            var below=new List<RaycastHit>();
            var above=new List<RaycastHit>();
            ReadSeam(below,q.x,q.z-.002f);
            ReadSeam(above,q.x,q.z+.002f);
            Assert.IsTrue(below.Any(h=>Match(h,adjacent)) && !below.Any(h=>h.collider.name==north));
            Assert.IsTrue(above.Any(h=>Match(h,saved)) && !above.Any(h=>h.collider.name==south));
            TestContext.WriteLine($"Tile edge at {q.x},{q.z} south={a:F7} north={b:F7}, disjoint at +/-2 mm");
            return q.hits.Concat(new[]{adjacent}).ToArray();
        }

        void CheckSeams()
        {
            var seams=Json("OpenWorldSeams.json","45e61b23a73b040557f1d2e4653fa4820ad4106d1f3981503dba4919d2bde826").samples;
            Assert.AreEqual(30,seams.Length);
            int exact=0,transverse=0;
            foreach(var q in seams)
            {
                var found=new List<RaycastHit>();
                ReadSeam(found,q.x,q.z);
                if(q.exact_boundary)
                {
                    exact++;
                    ReadSeam(found,q.x-.002f,q.z);
                    ReadSeam(found,q.x+.002f,q.z);
                }
                Assert.IsNotEmpty(q.hits);
                foreach(var target in q.hits)
                    Assert.IsTrue(found.Any(h=>Match(h,target)),$"Seam {q.x},{q.z} missing {target.name} at {target.height}");
                if(!q.exact_boundary)
                {
                    var allowed=q.hits;
                    if(q.x==192.2f && q.z==0f)
                    {
                        transverse++;
                        allowed=TransverseSeam(q);
                    }
                    foreach(var hit in found)
                        Assert.IsTrue(allowed.Any(target=>Match(hit,target)),$"Unexpected overlap {hit.collider.name} y={hit.point.y:F6} at {q.x},{q.z}");
                }
            }
            Assert.AreEqual(10,exact);
            Assert.AreEqual(1,transverse);
            TestContext.WriteLine($"Source-aware seams {seams.Length}, of which exact boundaries {exact}");
        }

        CharacterController Traveller(Point origin)
        {
            var obj=Site("Export route traveller");
            obj.transform.position=new Vector3(origin.x,Ground(origin.x,origin.z)+.065f,origin.z);
            var controller=obj.AddComponent<CharacterController>();
            controller.radius=.45f;controller.height=2.1f;controller.center=new Vector3(0,1.05f,0);
            controller.skinWidth=.03f;controller.stepOffset=.32f;controller.slopeLimit=45;controller.minMoveDistance=0;
            Physics.SyncTransforms();
            return controller;
        }

        static float Drift(Vector3 got,Vector3 target) =>
            Vector2.Distance(new Vector2(got.x,got.z),new Vector2(target.x,target.z));

        IEnumerator Walk(Route route)
        {
            Assert.Greater(route.points.Length,1,route.name);
            var cc=Traveller(route.points[0]);
            try
            {
                yield return null;
                int steps=0;
                float maxDrift=0, maxHeight=0, metres=0;
                for(int i=1;i<route.points.Length;i++)
                {
                    var to=route.points[i];
                    int cap=0;
                    while(true)
                    {
                        Vector3 current=cc.transform.position;
                        var diff=new Vector2(to.x-current.x,to.z-current.z);
                        if(diff.magnitude<.10f)break;
                        if(++cap>=12000)Assert.Fail($"Blocked {route.name} waypoint {i} from {current}");
                        Vector2 delta=Vector2.ClampMagnitude(diff,.62f);
                        float x=current.x+delta.x,z=current.z+delta.y;
                        var expected=new Vector3(x,Ground(x,z)+.045f,z);
                        cc.Move(new Vector3(delta.x,expected.y-current.y,delta.y));
                        Vector3 got=cc.transform.position;
                        float lateral=Drift(got,expected),dy=Mathf.Abs(got.y-expected.y);
                        if(!(lateral<.19f && dy<.24f))
                            Assert.Fail($"{route.name} waypoint {i}, step {steps+1}, target {expected}, reached {got}, drift {lateral}, height {dy}");
                        maxDrift=Mathf.Max(maxDrift,lateral);
                        maxHeight=Mathf.Max(maxHeight,dy);
                        metres+=Drift(got,current);
                        steps++;
                        if(steps%24==0){world.Simulate(.02f);yield return null;}
                    }
                }
                Assert.Greater(steps,0,route.name);
                TestContext.WriteLine($"{route.name} controller steps={steps} metres={metres:F3} maxDrift={maxDrift:F5} maxHeight={maxHeight:F5}");
            }
            finally
            {
                cc.enabled=false;
                Object.Destroy(cc.gameObject);
            }
        }

        // Deliberate negative control on the already traversed, actual source terrain.
        // The extra collider exists only for this check, after every valid walk.
        void CheckObstruction(Route route)
        {
            var a=route.points[0];
            Point b=route.points.First(p=>Vector2.Distance(new Vector2(a.x,a.z),new Vector2(p.x,p.z))>3);
            var forward=new Vector3(b.x-a.x,0,b.z-a.z).normalized;
            var traveller=Traveller(a);
            var wall=Site("Deliberate path obstruction for controller control");
            wall.transform.SetPositionAndRotation(traveller.transform.position+forward*.76f+Vector3.up,Quaternion.LookRotation(forward));
            wall.layer=GroundLayer;
            var blocker=wall.AddComponent<BoxCollider>();
            blocker.size=new Vector3(3,4,.20f);
            Physics.SyncTransforms();
            var target=traveller.transform.position+forward*.62f;
            target.y=Ground(target.x,target.z)+.045f;
            var flags=traveller.Move(target-traveller.transform.position);
            Assert.AreNotEqual(0,(int)(flags & CollisionFlags.Sides));
            float miss=Drift(traveller.transform.position,target);
            Assert.GreaterOrEqual(miss,.19f,"Obstruction must violate the actual route tolerance");
            TestContext.WriteLine($"Negative control blocked, drift={miss:F5}");
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator OriginalExportPreservesEverySampleSeamAndFourWalks()
        {
            yield return Load("OpenWorldTerrain.bytes",OldDigest,247,1039582,547462);
            int covered=0;
            for(int z=-402;z<2460;z+=24)
                for(int x=-432;x<1050;x+=24){Ground(x,z);covered++;}
            Assert.AreEqual(7440,covered);
            TestContext.WriteLine($"Long layout ground rays={covered}, edge corrections={edgeCorrections}");
            CheckSeams();
            var routes=Json("OpenWorldRoutes.json","6d28c02101d089517f1d82817fde105a9f5f454982ec23027d5b2038744521db").routes;
            CollectionAssert.AreEqual(new[]{"spine","wildwood","fjord","kiln_meadow"},routes.Select(p=>p.name).ToArray());
            foreach(var route in routes) yield return Walk(route);
            TestContext.WriteLine($"Long layout total edge corrections={edgeCorrections}");
            CheckObstruction(routes[0]);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator CentralExportKeepsItsOwnContactsAndThreeWalks()
        {
            var hub=Json("CentralHubManifestV4.json","821c4b644e65c9969dc3303cfa2bad376ba7107a56352be57549d5d1750dba33");
            Assert.AreEqual(HubDigest,hub.terrainSHA);
            Assert.AreEqual("f1fd9b7b9ee571e2a82fa44a98b487beb0aad69808c20c7174610daa66bb77a6",hub.sourceSHA);
            Assert.AreEqual(237,hub.meshCount);
            Assert.AreEqual(1333601,hub.triangles);
            Assert.AreEqual(690030,hub.vertices);
            yield return Load("CentralHubTerrainV4.bytes",HubDigest,hub.meshCount,hub.triangles,hub.vertices);
            int inside=0,outside=0;
            float maxGap=0;
            foreach(var q in hub.samples)
            {
                if(!q.hasGround)
                {
                    Assert.IsFalse(HitAt(q.x,q.z,out _),$"Unexpected ground at {q.x},{q.z}");
                    outside++;
                    continue;
                }
                float err=Mathf.Abs(Ground(q.x,q.z)-q.height);
                if(!(err<=.035f))Assert.Fail($"Unexpected height difference {err} at {q.x},{q.z}");
                maxGap=Mathf.Max(maxGap,err);
                inside++;
            }
            Assert.AreEqual(13729,inside);
            Assert.AreEqual(32,outside);
            TestContext.WriteLine($"Hub contacts={inside} negative={outside} maxError={maxGap:F5} edge corrections={edgeCorrections}");
            CollectionAssert.AreEqual(new[]{"north","south","east"},hub.routes.Select(p=>p.name).ToArray());
            foreach(var route in hub.routes) yield return Walk(route);
            TestContext.WriteLine($"Hub total edge corrections={edgeCorrections}");
            CheckObstruction(hub.routes[0]);
        }
    }
}
#endif
