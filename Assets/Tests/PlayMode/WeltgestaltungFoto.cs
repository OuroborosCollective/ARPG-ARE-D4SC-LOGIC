using System;
using System.IO;
using System.Linq;
using AreArpg.UnityClient;
using NUnit.Framework;
using UnityEngine;

namespace AreArpg.PlayMode.Tests
{
    public sealed partial class EntryJourneyRuntimeTests
    {
        private static void WorldDesignPhoto(string name,Vector3 eye,Vector3 focus,float fov)
        {
            var cam=Camera.main;
            var rig=cam.GetComponent<ArenaCameraRig>();
            bool oldRig=rig && rig.enabled;
            bool oldCamera=cam.enabled;
            var oldTarget=cam.targetTexture;
            var oldActive=RenderTexture.active;
            var origin=cam.transform.position;var rotation=cam.transform.rotation;var oldFov=cam.fieldOfView;
            const int w=1152,h=648;
            var destination=Environment.GetEnvironmentVariable("OSSUARY_PROOF") ?? Application.temporaryCachePath;
            var rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,1);
            var pixels=new Texture2D(w,h,TextureFormat.RGB24,false);
            try {
                if(rig)rig.enabled=false;
                cam.enabled=false;
                cam.transform.position=eye;cam.transform.LookAt(focus);cam.fieldOfView=fov;
                cam.targetTexture=rt;cam.aspect=(float)w/h;cam.Render();cam.Render();
                RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,w,h),0,0);pixels.Apply(false);
                Assert.Greater(pixels.GetPixels32().Select(c=>(c.r<<16)|(c.g<<8)|c.b).Distinct().Take(200).Count(),150);
                Directory.CreateDirectory(destination);var target=System.IO.Path.Combine(destination,name+".png");
                var png=pixels.EncodeToPNG();File.WriteAllBytes(target,png);CollectionAssert.AreEqual(png,File.ReadAllBytes(target));
            } finally {
                cam.targetTexture=oldTarget;cam.ResetAspect();cam.fieldOfView=oldFov;
                cam.transform.SetPositionAndRotation(origin,rotation);cam.enabled=oldCamera;
                if(rig)rig.enabled=oldRig;
                RenderTexture.active=oldActive;RenderTexture.ReleaseTemporary(rt);UnityEngine.Object.Destroy(pixels);
            }
        }
    }
}
