using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

static class HcapPrimaryReadback
{
    [Serializable] private class Readback
    {
        public string unity,project,clip,error;
        public bool ok,playing;
        public int tracks;
        public float wristTurn;
    }
    [InitializeOnLoadMethod] static void OnLoaded()
    {
        if (!Application.isBatchMode) EditorApplication.update += Inspect;
    }
    static void Inspect()
    {
        string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"..","Temp"));
        string flag=Path.Combine(folder,"hcap-owner-readback.request");
        if (!File.Exists(flag)) { EditorApplication.update -= Inspect; return; }
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        EditorApplication.update -= Inspect;
        var scene=EditorSceneManager.NewPreviewScene();
        var r=new Readback{unity=Application.unityVersion,project=Application.dataPath,playing=EditorApplication.isPlaying};
        try
        {
            var prefab=Resources.Load<GameObject>("ARE/Visuals/EntryHero");
            var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);
            var rig=go.GetComponentsInChildren<Animator>(true).Single(value => value.isHuman);
            var hand=rig.GetBoneTransform(HumanBodyBones.RightHand);
            var clip=Resources.Load<AnimationClip>("ARE/Hcap/straight_sword__attack_01");
            r.clip=clip.name; r.tracks=AnimationUtility.GetCurveBindings(clip).Length;
            clip.SampleAnimation(rig.gameObject,0);
            var first=hand.localRotation;
            for(int i=1;i<=12;i++){clip.SampleAnimation(rig.gameObject,clip.length*i/12);r.wristTurn=Mathf.Max(r.wristTurn,Quaternion.Angle(first,hand.localRotation));}
            r.ok=r.wristTurn>3 && r.tracks>0;
        }
        catch(Exception e){r.error=e.ToString();}
        finally { EditorSceneManager.ClosePreviewScene(scene); File.WriteAllText(Path.Combine(folder,"hcap-owner-readback.json"),JsonUtility.ToJson(r,true)); File.Delete(flag); }
    }
}
