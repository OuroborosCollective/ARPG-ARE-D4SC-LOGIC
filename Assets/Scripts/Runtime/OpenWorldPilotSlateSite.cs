using System.Collections.Generic;
using AreArpg.Core;
using UnityEngine;

namespace AreArpg.UnityClient
{
    public sealed partial class ArenaRuntime
    {
        private GameObject _slateSite;
        private Transform _slateGuard;
        private Mesh _slateDetails;
        private Material _slateInk;
        private SlateStage _shownSlate;

        private void ReleaseSlateSite()
        {
            if (_slateSite != null) { _slateSite.SetActive(false); Destroy(_slateSite); }
            if (_slateDetails != null) Destroy(_slateDetails);
            if (_slateInk != null) Destroy(_slateInk);
            if (_slateGuard != null) _actorAnimations.Remove(_slateGuard);
            _slateGuard = null;
            _slateSite = null;
            _slateDetails = null;
            _slateInk = null;
            _shownSlate = SlateStage.None;
        }

        // All pieces are passive. Core owns the visit, radius, order and guard stop.
        private void PresentSlateSite(OpenWorldPilotProjection.Pose pose)
        {
            var stage = _game.Progression.SlateTrail;
            bool gate = pose.Location == OpenWorldPilotProjection.Space.BlackCityTechnical &&
                stage >= SlateStage.Revealed && pose.WorldXmm < ArenaSimulation.SlateGuardX + 45000;
            bool site = stage >= SlateStage.Accepted && pose.Location == OpenWorldPilotProjection.Space.CliffApproach &&
                _game.Progression.PilotCliffVisit.Value.DistanceMm < 65000;
            if (!site && !gate)
            {
                if (_slateSite != null) ReleaseSlateSite();
                return;
            }
            if (_slateSite != null && stage == _shownSlate) return;
            ReleaseSlateSite();
            _slateSite = new GameObject(gate ? "Slate city gate" : "Abandoned transport site");
            _slateSite.transform.SetParent(transform, false);
            _shownSlate = stage;
            Transform Place(string name, string key, float x, float y, float z)
            {
                var host = new GameObject(name).transform;
                host.SetParent(_slateSite.transform, false);
                host.position = new Vector3(x,y,z);
                if (!PassiveArtVisuals.TryBindGrounded(host, key, y))
                    Debug.LogError("Missing transport art " + key);
                return host;
            }
            if (gate)
            {
                float x = ArenaSimulation.SlateGuardX * .001f, z = ArenaSimulation.SlateGuardZ * .001f + .8f;
                if (_pilotUpperCitySurface.TryGround(x,z,out float y))
                {
                    _slateGuard = Place("Gate watch", "Guard0", x,y,z);
                    _slateGuard.rotation = Quaternion.LookRotation(new Vector3(-1,0,-1));
                    RegisterActorMotion(_slateGuard);
                }
                return;
            }

            // Follow the measured roadbed, including both wheel ruts. The mark is
            // discovered by turning a vessel over, never displayed as a crest.
            var origin = OpenWorldPilotCliffPath.Pose(ArenaSimulation.SlateTracksMm, 0);
            var jar = OpenWorldPilotCliffPath.Pose(ArenaSimulation.SlateVesselMm, 0);
            var letter = OpenWorldPilotCliffPath.Pose(ArenaSimulation.SlateLetterMm, 0);
            for (int i = 0; i < 2; i++)
            {
                float x = jar.X * .001f + i * .72f, z = jar.Z * .001f + .88f;
                if (_pilotCliffSurface.TryGround(x,z,out float y))
                {
                    var host = Place("Delivery vessel", "Brennerhof/Vase_" + i, x,y,z);
                    // The pottery was exported with the original courtyard pivot.
                    // Place the physical base of the mesh on the measured roadbed.
                    var parts = host.GetComponentsInChildren<Renderer>();
                    if (parts.Length == 0) continue;
                    var bounds = parts[0].bounds;
                    for (int j = 1; j < parts.Length; j++) bounds.Encapsulate(parts[j].bounds);
                    host.GetChild(0).position += host.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                }
            }
            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            void Strip(float x, float z, float length, float width, float drift, Color tint, float lift)
            {
                Vector3 Ground(float px, float pz)
                {
                    if (!_pilotCliffSurface.TryGround(px,pz,out float h)) h = origin.Y * .001f;
                    return new Vector3(px,h+lift,pz);
                }
                int n = vertices.Count;
                vertices.Add(Ground(x,z));
                vertices.Add(Ground(x,z+width));
                vertices.Add(Ground(x+length,z+drift+width));
                vertices.Add(Ground(x+length,z+drift));
                for (int i = 0; i < 4; i++) colors.Add(tint);
                triangles.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
            }
            for (int i = 0; i < 24; i++)
            {
                float x = origin.X * .001f - 1.5f + i * .54f;
                float z = origin.Z * .001f + Mathf.Sin(i * .32f) * .09f;
                var soil = new Color(.115f,.079f,.061f, .56f + .14f * Mathf.Cos(i * .9f));
                Strip(x,z-.56f,.52f,.105f,.01f,soil,.021f);
                Strip(x,z+.45f,.52f,.105f,.01f,soil,.021f);
            }
            if (stage == SlateStage.Vessel)
            {
                float x = letter.X * .001f, z = letter.Z * .001f;
                Strip(x-.24f,z-.17f,.48f,.36f,.07f,new Color(.84f,.72f,.51f),.032f);
                for (int i=0; i<5; i++)
                    Strip(x-.18f,z-.1f+i*.049f,.34f,.014f,.05f,new Color(.26f,.13f,.06f),.038f);
            }
            _slateDetails = new Mesh { name = "Wheel tracks and letter" };
            _slateDetails.SetVertices(vertices);
            _slateDetails.SetColors(colors);
            _slateDetails.SetTriangles(triangles,0);
            _slateDetails.RecalculateBounds();
            _slateSite.AddComponent<MeshFilter>().sharedMesh = _slateDetails;
            _slateInk = new Material(Shader.Find("Sprites/Default"));
            _slateSite.AddComponent<MeshRenderer>().sharedMaterial = _slateInk;
        }
    }
}
