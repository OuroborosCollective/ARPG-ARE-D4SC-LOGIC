using AreArpg.Core;
using UnityEngine;

namespace AreArpg.UnityClient
{
    /// <summary>
    /// The Glockenlaterne, the rest point instead of a campfire (owner 2026-12-09, issue #320): in every area it stands at the Core's
    /// checkpoint anchor. The approved model (draft 3, Resources/ARE/Visuals/Glockenlaterne) gets a warm, non-glaring point light
    /// that is visible from afar and embers rising from the glowing ground to just below the bell. It burns brighter once the hero
    /// has lit it. Only the picture: the Core owns the anchor, lighting, resting and respawning.
    /// </summary>
    public sealed partial class ArenaRuntime
    {
        public const string CheckpointLanternKey = "Glockenlaterne";
        public const float CheckpointLanternUnlitIntensity = 1.1f, CheckpointLanternLitIntensity = 3.2f;
        // The hero rests and respawns on the anchor itself: the lantern stands this far beside it, outside the 4 m path
        // corridor the anchor usually lies on (the crypt exit, #320 on GitHub's Unity run); the approved model is 1.64 m wide.
        internal const long CheckpointLanternOffsetMm = 3000;
        private Transform _checkpointLantern;
        private Light _checkpointLanternLight;

        private void PlaceCheckpointLantern()
        {
            _checkpointLantern = null; _checkpointLanternLight = null;
            // The plain arena (chapter 2) has no rest point; the Nordwechsel rift shares chapter 2 but is checkpoint area 16.
            if (_game == null || (_game.ChapterId == 2 && !_game.InNordwechselRift) || _game.InsidePlace != VillagePlace.None) return;
            if (!_game.TryGetCheckpointLanternAnchor(out long ax, out long az)) return;
            _checkpointLantern = PlaceLanternArt(ax, az, 0, Vector3.zero, out _checkpointLanternLight);
            RefreshCheckpointLantern();
        }

        // A neighbouring checkpoint is scenery until its Core region owns input.
        // Never install a second interaction, rest state or respawn delegate.
        private void PlaceStreetLantern(int area, Vector3 origin)
        {
            PlaceLanternArt(0, ArenaSimulation.DefaultCheckpointLanternZmm, area, origin, out var glow);
            glow.intensity = _game.Progression.IsCheckpointLanternLit(area)
                ? CheckpointLanternLitIntensity : CheckpointLanternUnlitIntensity;
        }

        private Transform PlaceLanternArt(long ax, long az, int neighbour, Vector3 origin, out Light glow)
        {
            long x = ax, z = az;
            foreach (var (dx, dz) in new[] { (CheckpointLanternOffsetMm, 0L), (-CheckpointLanternOffsetMm, 0L), (0L, CheckpointLanternOffsetMm), (0L, -CheckpointLanternOffsetMm) })
                if (neighbour == 0 ? _game.CanStand(ax + dx, az + dz)
                    : ArenaSimulation.CanStandInHungerRegion(neighbour, ax + dx, az + dz)) { x = ax + dx; z = az + dz; break; }
            float fx = x * .001f, fz = z * .001f;
            var root = new GameObject(neighbour == 0 ? "ARE_Glockenlaterne" : "Street lantern approach").transform;
            root.position = origin + new Vector3(fx, neighbour == 0 ? GroundHeight(fx, fz) : 0f, fz);
            var towardsRest = new Vector3((ax - x) * .001f, 0f, (az - z) * .001f);
            if (towardsRest.sqrMagnitude > .01f) root.rotation = Quaternion.LookRotation(towardsRest);
            _chapterScenery.Add(root);
            if (!PassiveArtVisuals.TryBind(root, CheckpointLanternKey)) BuildCheckpointLanternFallback(root);

            glow = new GameObject("Glockenlaterne_Licht").AddComponent<Light>();
            glow.transform.SetParent(root, false);
            glow.transform.localPosition = new Vector3(0f, 1.45f, 0f);
            glow.type = LightType.Point; glow.shadows = LightShadows.None;
            glow.color = new Color(1f, .62f, .3f); glow.range = 9f;
            var ember = Resources.Load<Material>(KilnKit + "Glutflug");
            bool reduced = _atmosphere != null && _atmosphere.ReducedEffects;
            if (ember != null) KilnParticles(root, Vector3.zero, ember, reduced ? 2f : 5f, new Color(1f, .58f, .22f), .025f, .06f, .3f, .55f, 2.2f);
            return root;
        }

        /// <summary>The lit state comes from the Core; called after placing and after every rest at the lantern.</summary>
        private void RefreshCheckpointLantern()
        {
            if (_checkpointLanternLight == null) return;
            _checkpointLanternLight.intensity = _game.CheckpointLanternLit ? CheckpointLanternLitIntensity : CheckpointLanternUnlitIntensity;
        }

        /// <summary>Without the private model: a crooked staff with a bell, so the rest point is still found.</summary>
        private void BuildCheckpointLanternFallback(Transform root)
        {
            var staff = Shape(PrimitiveType.Cylinder, "Glockenlaterne_Stab", Vector3.zero, new Vector3(.12f, .82f, .12f), new Color(.24f, .16f, .1f));
            staff.SetParent(root, false); staff.localPosition = new Vector3(0f, .82f, 0f); staff.localRotation = Quaternion.Euler(0f, 0f, 4f);
            var bell = Shape(PrimitiveType.Sphere, "Glockenlaterne_Glocke", Vector3.zero, new Vector3(.36f, .42f, .36f), new Color(.55f, .4f, .2f));
            bell.SetParent(root, false); bell.localPosition = new Vector3(.18f, 1.48f, 0f);
        }
    }
}
