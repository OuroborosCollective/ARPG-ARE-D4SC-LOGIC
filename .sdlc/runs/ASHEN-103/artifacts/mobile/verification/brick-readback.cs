using UnityEditor;
using UnityEngine;
using System;
using System.Linq;
if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) throw new InvalidOperationException("Editor occupied");
const string wall = "Assets/PrivateArt/Ressourcenland/Mansion/Materialien/MI_Bricks_External_Wall.mat";
const string lowerWall = "Assets/PrivateArt/Ressourcenland/Mansion/Materialien/MI_Bricks_External_BaseWall.mat";
foreach (string path in new [] {wall, lowerWall}) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PrivateArt/Ressourcenland/Mansion/Mansion_Eingang.prefab");
var materials = prefab.GetComponent<MeshRenderer>().sharedMaterials.Select(m => new {name=m.name, material=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(m)), normal=AssetDatabase.GetAssetPath(m.GetTexture("_BumpMap")), guid=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(m.GetTexture("_BumpMap"))), keyword=m.IsKeywordEnabled("_NORMALMAP"), shader=m.shader.name, supported=m.shader.isSupported}).ToArray();
new {pid=System.Diagnostics.Process.GetCurrentProcess().Id, editor=Application.unityVersion, materials=materials, dependencies=AssetDatabase.GetDependencies("Assets/PrivateArt/Ressourcenland/Mansion/Mansion_Eingang.prefab",true).Length}