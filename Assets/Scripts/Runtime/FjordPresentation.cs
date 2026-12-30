using System.Collections.Generic;
using System.Linq;
using AreArpg.Core;
using UnityEngine;

namespace AreArpg.UnityClient
{
    /// <summary>
    /// Rotwellen-Fjord und Klippenburg (Akt 10, westlich der Aschenzoll-Station). Nur Darstellung: Böden, Gebäude und
    /// Räume kommen aus den Ankern der gebackenen Karte; die Begehbarkeit entscheidet allein der Core. Mit der privaten
    /// Baukunst (Resources/ARE/Visuals/FjordCastleRoute) wird diese gebunden, sonst stehen Primitive an denselben Stellen.
    /// Mobile-Budget: Außenburg und Saal werden nach Raum geschaltet, höchstens zwei Feuer werfen Licht.
    /// </summary>
    public sealed partial class ArenaRuntime
    {
        private const string FjordExteriorName = "Fjord und Außenburg", FjordInteriorName = "Saal und Seitenkammern";
        private Transform _fjordExterior, _fjordInterior, _fjordGorge, _fjordHuntress, _pilotHubBarrier;

        // Torgefälle, on the east shoulder of the approach. This waypoint does not own movement, quests or saves.
        private const long FjordHuntressXmm = -40000, FjordHuntressZmm = 23000;
        private const string FjordHuntressLine = "Ich habe Spuren vom Nordtor bis zur Torbrücke verfolgt. Bleib auf dem Klippenweg durch die Kehre. Hinter der Brücke liegt die Vorburg.";
        private readonly List<Light> _fjordLamps = new List<Light>();

        // FjordBaukunst batches the pier under its material, separately
        // from the village and the castle. Stage only that reviewed mesh.
        private const string BakedPier = "Hafenweg-Wing10";
        private static void StageFjordPier(Transform approach)
        {
            var route = Resources.Load<GameObject>("ARE/Visuals/FjordCastleRoute");
            var pier = route != null ? route.transform.Find(FjordExteriorName + "/" + BakedPier) : null;
            if (pier == null) return;
            var host = new GameObject(BakedPier).transform;
            host.SetParent(approach, false);
            host.SetLocalPositionAndRotation(pier.localPosition, pier.localRotation);
            if (!PassiveArtVisuals.TryBindPrefab(host, pier.gameObject)) Destroy(host.gameObject);
        }

        private void BuildFjordScenery()
        {
            _fjordLamps.Clear();
            _fjordExterior = _fjordInterior = _fjordGorge = _fjordHuntress = _pilotHubBarrier = null;
            var layout = _journeyMaps?.Borderland?.FjordLayout;
            if (_game.FjordMap == null || layout == null) return;
            var root = new GameObject("Rotwellen und Klippenburg").transform;
            _chapterScenery.Add(root);
            if (PassiveArtVisuals.TryBind(root, "FjordCastleRoute"))
            {
                var bound = root.GetChild(root.childCount - 1);
                _fjordExterior = bound.Find(FjordExteriorName);
                _fjordInterior = bound.Find(FjordInteriorName);
            }
            if (_fjordExterior == null || _fjordInterior == null)
            {
                for (int i = root.childCount - 1; i >= 0; i--) Destroy(root.GetChild(i).gameObject);
                _fjordExterior = new GameObject(FjordExteriorName).transform; _fjordExterior.SetParent(root, false);
                _fjordInterior = new GameObject(FjordInteriorName).transform; _fjordInterior.SetParent(root, false);
                BuildFjordPrimitives(layout);
            }
            BuildFjordGorge(root, layout);
            BuildFjordHuntress();
            FjordFire(_fjordExterior, "Hafenfenster", -55.5f, 2.4f, 1.8f, 9f, 2.7f);
            FjordFire(_fjordExterior, "Laterne am Nordtor", -46.5f, 5.6f, 15.3f, 11f, 3.8f);
            FjordFire(_fjordExterior, "Signalfeuer West", -48.1f, 4.79f, 65.6f, 16f, 7.1f);
            FjordFire(_fjordExterior, "Signalfeuer Ost", -35.9f, 4.79f, 65.6f, 16f, 7.1f);
            FjordFire(_fjordExterior, "Glut unter dem Wehrgang", -59, 3.5f, 84.8f, 16f, 4.7f);
            FjordFire(_fjordExterior, "Wachtfeuer der Saalpforte", -36, 3.41f, 97.8f, 15f, 6f);
            FjordFire(_fjordInterior, "Bogenfeuer West", -53, 3.3f, 107.8f, 16f, 5.8f);
            FjordFire(_fjordInterior, "Bogenfeuer Ost", -31, 3.4f, 120.8f, 16f, 5.1f);
            FjordFire(_fjordInterior, "Archivkerzen", -63.4f, 2.1f, 109.7f, 9f, 3f);
            FjordFire(_fjordInterior, "Feuer der Rüstkammer", -20.7f, 2.1f, 109.7f, 9f, 3f);
            FjordFire(_fjordInterior, "Thronglut", -48.8f, 4.1f, 133.7f, 15f, 6f);
            if(!_game.FjordBarrierSide.HasValue)FreightSign("Fjord_Westweg", "← Rotwellen", new Vector3(-12.2f, 1.1f, -1.15f));
            FreightSign("Fjord_Nordtor", "↑ Klippenburg", new Vector3(-46.4f, 1.1f, 13.8f));
            RefreshFjordRooms();
        }

        private void BuildFjordHuntress()
        {
            var map = _game.FjordMap;
            if (map == null || !map.CanStand(FjordHuntressXmm, FjordHuntressZmm, ArenaSimulation.PlayerRadiusMm)) return;
            var prefab = Resources.Load<GameObject>("ARE/Visuals/FjordHuntress");
            if (prefab == null) return;
            float floor = BorderlandMaps.FjordHeightMm(map, FjordHuntressXmm, FjordHuntressZmm) * .001f;
            var actor = new GameObject("Rotwellen_Huntress").transform;
            actor.SetParent(_fjordExterior, false);
            actor.position = new Vector3(FjordHuntressXmm * .001f, floor, FjordHuntressZmm * .001f);
            if (!PassiveArtVisuals.TryBindGroundedPrefab(actor, prefab, floor))
            {
                actor.gameObject.SetActive(false);
                Destroy(actor.gameObject);
                return;
            }
            actor.rotation = Quaternion.Euler(0, -90f, 0); // Faces the road, not the cliff.
            _fjordHuntress = actor;
        }

        private bool CanSpeakToFjordHuntress()
        {
            if (_fjordHuntress == null || !_fjordHuntress.gameObject.activeInHierarchy ||
                _game.GameOver || _game.FjordPlace != FjordPlace.CastleRoad || _game.FjordMap == null) return false;
            long dx = FjordHuntressXmm - _game.PlayerXmm, dz = FjordHuntressZmm - _game.PlayerZmm;
            return dx * dx + dz * dz <= 1800L * 1800 &&
                _game.FjordMap.HasSight(_game.PlayerXmm, _game.PlayerZmm, FjordHuntressXmm, FjordHuntressZmm);
        }

        private void BuildFjordPrimitives(FjordLayout layout)
        {
            var map = _game.FjordMap;
            // Dark fjord water below every floor; the walk boundary stays the bake's.
            var water = ChapterShape(PrimitiveType.Cube, "Fjordwasser", new Vector3(-41f, -.75f, 58f), new Vector3(58f, .1f, 160f), new Color(.17f, .2f, .19f) * .6f); // WetStone, darkened
            water.SetParent(_fjordExterior, true);
            foreach (var zone in layout.Zones)
            {
                float x = (zone.West + zone.East) * .0005f, z = (zone.South + zone.North) * .0005f;
                float y = BorderlandMaps.FjordHeightMm(map, (long)(x * 1000), (long)(z * 1000)) * .001f;
                // Swatches of the measured Aschenwacht architecture family: Bark deck, Slate hall floor, WeatheredStone roads.
                var color = zone.Place == FjordPlace.HarbourRoad ? new Color(.33f, .29f, .24f) : zone.Place == FjordPlace.Hall ?
                    new Color(.28f, .31f, .33f) : new Color(.4f, .39f, .35f);
                var deck = ChapterShape(PrimitiveType.Cube, zone.Name, new Vector3(x, y - .1f, z),
                    new Vector3((zone.East - zone.West) * .001f, .2f, (zone.North - zone.South) * .001f), color);
                deck.SetParent(zone.Place == FjordPlace.Hall ? _fjordInterior : _fjordExterior, true);
                if (zone.Name == "Throntreppe")
                {
                    // 2.4 m rise over 6 m: lay the deck on the slope the Core uses for heights.
                    float run = (zone.North - zone.South) * .001f;
                    deck.localScale = new Vector3(deck.localScale.x, .2f, Mathf.Sqrt(run * run + 2.4f * 2.4f));
                    deck.rotation = Quaternion.Euler(-Mathf.Atan2(2.4f, run) * Mathf.Rad2Deg, 0, 0);
                }
            }
            foreach (var b in layout.Buildings)
            {
                bool pillar = b.Place == FjordPlace.Hall;
                float height = pillar ? 10f : b.Place == FjordPlace.Bailey ? 9f : 5f;
                var block = ChapterShape(PrimitiveType.Cube, b.Name, new Vector3((b.West + b.East) * .0005f, height * .5f, (b.South + b.North) * .0005f),
                    new Vector3((b.East - b.West) * .001f, height, (b.North - b.South) * .001f),
                    pillar ? new Color(.4f, .39f, .35f) : b.Place == FjordPlace.Village ? new Color(.33f, .29f, .24f) : new Color(.26f, .3f, .29f));
                block.SetParent(pillar ? _fjordInterior : _fjordExterior, true);
            }
            var vault = ChapterShape(PrimitiveType.Cube, "Rittersaaldecke", new Vector3(-42, 10, 119), new Vector3(30, .3f, 36), new Color(.17f, .17f, .18f)); // Char
            vault.SetParent(_fjordInterior, true);
        }

        /// <summary>
        /// Owner 7.12.: Rotwellen stays hidden from outside. Rock massifs flank the ferry pier on the void cells west of
        /// the station (x -24..-14 m); they and the pier stay visible from the station, the village only appears once the
        /// player stands on the pier. The castle (bearing about 338 degrees) rises north of the massifs, as on the horizon plate.
        /// </summary>
        private void BuildFjordGorge(Transform root, FjordLayout layout)
        {
            _fjordGorge = new GameObject("Felsmassiv am Fährsteg").transform; _fjordGorge.SetParent(root, false);
            var rock = new Color(.26f, .3f, .29f) * .8f; // WetStone
            InstallStationLandmarks(true, _fjordGorge);
            var stagedPier = _fjordGorge.Find(BakedPier);
            var freshPier = _fjordExterior.Find(BakedPier);
            if (stagedPier != null && freshPier != null)
            {
                // Only one deck may enter the first station render. If a new
                // bake differs, retain the full station's own version.
                var staged = stagedPier.GetComponentInChildren<MeshFilter>();
                bool same = staged != null && staged.sharedMesh != null &&
                    freshPier.TryGetComponent(out MeshFilter fresh) && fresh.sharedMesh == staged.sharedMesh;
                var unused = same ? freshPier : stagedPier;
                unused.gameObject.SetActive(false);
                Destroy(unused.gameObject);
                if (same) freshPier = null;
            }
            // A cold station load has no approach. Keep the authored deck visible
            // when RefreshFjordRooms hides the rest of the exterior at the station.
            if (freshPier != null) freshPier.SetParent(_fjordGorge, true);
            if(_game.FjordBarrierSide.HasValue)
            {
                // Match the source gorge's side rock masses; no invented gate, quest or physics owner.
                // The actual Core pilot visit collision owns the boundary x=-14m.
                bool south=_game.FjordBarrierSide==OpenWorldPilotSpoke.South;
                float x=south?-12f:-16f;
                _pilotHubBarrier=new GameObject("OpenWorld hub rock separation").transform;
                _pilotHubBarrier.SetParent(_fjordGorge,false);
                // Keep the exact existing pilot boundary volume, but cover the visibly flat
                // rectangular block with the reviewed native rock wall. The original host
                // remains a fallback when private art is unavailable; Core still owns travel.
                var wall=ChapterShape(PrimitiveType.Cube,"OpenWorld_Hub_StoneBoundary",new Vector3(x,3.6f,-4f),new Vector3(4f,8f,6f),rock,"CaveRockWall");
                wall.SetParent(_pilotHubBarrier,true);
                var wallRenderers=wall.GetComponentsInChildren<Renderer>(true).Where(r=>r.enabled).ToArray();
                if(wallRenderers.Length>0)
                {
                    Bounds b=wallRenderers[0].bounds;foreach(var r in wallRenderers)b.Encapsulate(r.bounds);
                    float shift=south?Mathf.Max(0,-14f-b.min.x):Mathf.Min(0,-14f-b.max.x);
                    wall.position+=Vector3.right*shift;
                }
                // Existing ashen rock visual breaks the flat face. Keep its actual bounds
                // beyond the legal half, even when a private mesh has unusual dimensions.
                var cap=ChapterShape(PrimitiveType.Cube,"OpenWorld_Hub_RockDetail",new Vector3(x,4f,-4f),new Vector3(3.8f,7.8f,5.8f),rock,"AshRocks");
                cap.SetParent(_pilotHubBarrier,true);
                var renderers=cap.GetComponentsInChildren<Renderer>(true);
                if(renderers.Length>0)
                {
                    Bounds b=renderers[0].bounds;foreach(var r in renderers)b.Encapsulate(r.bounds);
                    float shift=south?Mathf.Max(0,-14f-b.min.x):Mathf.Min(0,-14f-b.max.x);
                    cap.position+=Vector3.right*shift;
                }
            }
            foreach (var deck in _fjordExterior.GetComponentsInChildren<Transform>(true))
                if (deck.parent == _fjordExterior && layout.Zones.Any(z => z.Place == FjordPlace.HarbourRoad && z.Name == deck.name))
                { deck.SetParent(_fjordGorge, true); break; }
        }

        private void FjordFire(Transform parent, string name, float x, float y, float z, float range, float intensity)
        {
            var lamp = new GameObject(name).AddComponent<Light>();
            lamp.transform.SetParent(parent, false); lamp.transform.position = new Vector3(x, y, z);
            lamp.type = LightType.Point; lamp.color = new Color(1f, .57f, .29f);
            lamp.range = range; lamp.intensity = intensity; lamp.shadows = LightShadows.None;
            lamp.enabled = false; _fjordLamps.Add(lamp);
        }

        /// <summary>Room culling and the light budget: the hall hides the exterior, only the two nearest fires light.</summary>
        private void RefreshFjordRooms()
        {
            if (_fjordExterior == null || _fjordInterior == null) return;
            if (_pilotHubBarrier != null)
                _pilotHubBarrier.gameObject.SetActive(_game.FjordBarrierActive);
            var place = _game.FjordPlace;
            bool hall = place == FjordPlace.Hall;
            bool hallVisible = hall || place == FjordPlace.Bailey || place == FjordPlace.CastleRoad;
            // From the station (place None) the fjord stays behind its massifs; only the gorge and pier are drawn.
            bool exterior = place != FjordPlace.None && !hall;
            if (_fjordExterior.gameObject.activeSelf != exterior) _fjordExterior.gameObject.SetActive(exterior);
            if (_fjordInterior.gameObject.activeSelf != hallVisible) _fjordInterior.gameObject.SetActive(hallVisible);
            var activeLights = hall ? _fjordInterior : _fjordExterior;
            Light first = null, second = null;
            float closest = 32 * 32, next = 32 * 32;
            float x = _game.PlayerXmm * .001f, z = _game.PlayerZmm * .001f;
            foreach (var lamp in _fjordLamps)
            {
                if (lamp == null || lamp.transform.parent != activeLights || !lamp.gameObject.activeInHierarchy) continue;
                var p = lamp.transform.position; float dx = p.x - x, dz = p.z - z, d = dx * dx + dz * dz;
                if (d < closest) { second = first; next = closest; first = lamp; closest = d; }
                else if (d < next) { second = lamp; next = d; }
            }
            if (_atmosphere != null && _atmosphere.ReducedEffects) second = null;
            foreach (var lamp in _fjordLamps)
                if (lamp != null) lamp.enabled = lamp == first || lamp == second;
        }
    }
}
