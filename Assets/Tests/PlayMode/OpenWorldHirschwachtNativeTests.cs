#if UNITY_EDITOR && ASHEN_OPEN_WORLD_PALLISADE
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.TestTools;
using NUnit.Framework;
using AreArpg.UnityClient;
using Object=UnityEngine.Object;
namespace AreArpg.PlayMode.Tests
{
    public sealed class OpenWorldHirschwachtNativeTests
    {
        static readonly string[] Names={"Watch","Walk","Run","Salute","Guard_Shield","Strike_Shield","Guard_Greatsword","Strike_Greatsword","Fall","Victory"};
        static bool Finite(Vector3 v)=>!float.IsNaN(v.x)&&!float.IsInfinity(v.x)&&!float.IsNaN(v.y)&&!float.IsInfinity(v.y)&&!float.IsNaN(v.z)&&!float.IsInfinity(v.z);
        static void SetPose(Animator a,string name,float fraction)
        {
            a.SetInteger("Stance",name.EndsWith("_Shield")?1:name.EndsWith("_Greatsword")?2:0);
            a.SetFloat("MoveMagnitude",name=="Run"?1f:name=="Walk"?.4f:0f);
            a.Play("Base Layer."+name,0,fraction);a.Update(0f);
            Assert.AreEqual(Animator.StringToHash(name),a.GetCurrentAnimatorStateInfo(0).shortNameHash,name+" actual native state");
        }
        [UnityTest,Timeout(180000)]
        public IEnumerator OwnerModelHasTenActualClipsAndWeaponSpecificPosesWithoutAuthority()
        {
            Assert.AreEqual("OuroborosCollective",Application.companyName);
            var prefab=Resources.Load<GameObject>("ARE/Fjordwellen/Guard");Assert.IsNotNull(prefab);
            Assert.AreEqual(0,prefab.GetComponentsInChildren<Collider>(true).Length);
            var host=new GameObject("QA isolated source Hirschwacht");
            try
            {
                host.transform.position=new Vector3(1000,0,1000);
                Assert.IsTrue(PassiveArtVisuals.TryBindGroundedPrefab(host.transform,prefab,0));
                var skin=host.GetComponentsInChildren<SkinnedMeshRenderer>().Single();
                var anim=host.GetComponentInChildren<Animator>();Assert.IsTrue(anim.avatar.isValid);Assert.IsFalse(anim.avatar.isHuman);Assert.IsFalse(anim.applyRootMotion);
                anim.cullingMode=AnimatorCullingMode.AlwaysAnimate;yield return null;
                long triangles=Enumerable.Range(0,skin.sharedMesh.subMeshCount).Sum(i=>(long)skin.sharedMesh.GetIndexCount(i)/3);
                Assert.AreEqual(85266L,triangles);Assert.AreEqual(12,skin.sharedMaterials.Distinct().Count());
                Assert.IsTrue(skin.sharedMaterials.All(m=>m&&m.shader.isSupported&&m.shader.name=="Universal Render Pipeline/Lit"));
                Assert.AreEqual(4,skin.sharedMaterials.Count(m=>m.GetTexture("_BaseMap")!=null));
                var clips=anim.runtimeAnimatorController.animationClips.ToDictionary(c=>c.name.Split('|').Last());Assert.AreEqual(10,clips.Count);
                var loops=new[]{"Watch","Walk","Run","Guard_Shield","Guard_Greatsword"};
                var blade=anim.GetComponentsInChildren<Transform>().Single(x=>x.name=="Blade");
                var shield=anim.GetComponentsInChildren<Transform>().Single(x=>x.name=="Shield");
                var start=host.transform.position;int checks=0;float maxHeight=0,watchHeight=0;
                foreach(var name in Names)
                {
                    Assert.IsTrue(clips.ContainsKey(name));Assert.AreEqual(loops.Contains(name),clips[name].isLooping,name);
                    Assert.IsTrue(anim.HasState(0,Animator.StringToHash("Base Layer."+name)),name);
                    foreach(float fraction in new[]{0f,.25f,.5f,.75f,.99f})
                    {
                        SetPose(anim,name,fraction);
                        var b=new Mesh();
                        try
                        {
                            skin.BakeMesh(b);float low=float.PositiveInfinity,high=float.NegativeInfinity;
                            foreach(var v in b.vertices)
                            {
                                var w=host.transform.InverseTransformPoint(skin.transform.TransformPoint(v));
                                if(!Finite(w))Assert.Fail("nonfinite "+name);
                                low=Mathf.Min(low,w.y);high=Mathf.Max(high,w.y);checks++;
                            }
                            Assert.Greater(low,-.16f,name+" grounded");Assert.Less(high,2.50f,name+" human scale");maxHeight=Mathf.Max(maxHeight,high);
                            if(name=="Watch")watchHeight=Mathf.Max(watchHeight,high);
                        }finally{Object.DestroyImmediate(b);}
                        Assert.AreEqual(start,host.transform.position,"animation must never move bound authority host");
                    }
                    SetPose(anim,name,.5f);
                    if(name=="Watch"){Assert.Less(blade.localScale.magnitude,.01f);Assert.Less(shield.localScale.magnitude,.01f);}
                    if(name.EndsWith("_Shield")){Assert.Greater(blade.localScale.magnitude,.5f);Assert.Greater(shield.localScale.magnitude,.5f);}
                    if(name.EndsWith("_Greatsword")){Assert.Greater(blade.localScale.magnitude,.5f);Assert.Less(shield.localScale.magnitude,.01f);}
                }
                Assert.That(watchHeight,Is.InRange(1.95f,2.35f));Assert.Greater(checks,1000000);
                // Prove the reusable controller dispatches each real stance's own attack.
                SetPose(anim,"Guard_Shield",.15f);anim.SetTrigger("Attack");anim.Update(.15f);anim.Update(.15f);
                Assert.AreEqual(Animator.StringToHash("Strike_Shield"),anim.GetCurrentAnimatorStateInfo(0).shortNameHash);
                SetPose(anim,"Guard_Greatsword",.15f);anim.SetTrigger("Attack");anim.Update(.15f);anim.Update(.15f);
                Assert.AreEqual(Animator.StringToHash("Strike_Greatsword"),anim.GetCurrentAnimatorStateInfo(0).shortNameHash);
                Assert.AreEqual(start,host.transform.position);
                Debug.Log($"HIRSCHWACHT_NATIVE_PASS triangles={triangles} clips={clips.Count} bakedVertices={checks} watchHeight={watchHeight:F3} maxHeight={maxHeight:F3} distinctWeaponPoses=true");
            }
            finally{Object.DestroyImmediate(host);}
        }
    }
}
#endif
