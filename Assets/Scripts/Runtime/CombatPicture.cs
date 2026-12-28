using System.Collections.Generic;
using AreArpg.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace AreArpg.UnityClient
{
    // One instance for the active runtime. All contacts come from committed combat results.
    public sealed partial class ArenaRuntime
    {
        private CombatPicture _picture;
        private CombatPicture Picture => _picture != null ? _picture :
            (_picture = gameObject.AddComponent<CombatPicture>());

        // Project after the normal arena and expedition updates, before the ribbon samples its tip.
        private void LateUpdate()
        {
            if (_storageFault || !_entryProfile || _hero == null || _weaponHost == null || _game == null) return;
            float alpha = Mathf.Clamp01(_accumulator / TickSeconds);
            var fx = Picture;
            bool reduced = _atmosphere != null && _atmosphere.ReducedEffects;
            var gear = _game.Progression.Equipment;
            bool attacking = _game.ActionKind == CombatActionKind.Strike || _game.ActionKind == CombatActionKind.HeavyStrike;
            float lead = _resourceLand != null ?
                _resourceLand.StrikeTicksToContact - Mathf.Clamp01(_resourceAccumulator / TickSeconds) :
                attacking ? _game.CurrentActionTiming.Startup + 1 - _game.ActionTick - alpha : float.MaxValue;
            // The public project has no licensed hand rig. Animate its actual starter blade on the same ticks.
            if (_weaponHost.parent == _hero && _heroMeleeAnimations.Length == 0)
            {
                float t = Mathf.Clamp01((1.7f - lead) / 3.2f);
                float travel = Mathf.Sin(t * Mathf.PI);
                _weaponHost.localRotation = Quaternion.Euler(82f * travel, 0f, -22f + 32f * travel);
                _weaponHost.localPosition = new Vector3(.85f - .54f * travel, .12f, .1f + .46f * travel);
            }
            fx.Swing(_hero, _equippedVisual != null ? _equippedVisual : _weaponHost, gear.Weapon,
                !SimulationPaused && !_game.GameOver && lead <= 1.4f && lead >= -0.75f, reduced);
            fx.Dress(_hero, _weaponHost, _shieldVisual, _lanternCore, reduced);
            if (_wildwoodViews != null && _resourceLand != null)
            {
                foreach (var view in _wildwoodViews)
                    if (view != null) fx.Near(view.Root);
            }
            else
            {
                foreach (var actor in _monsterVisuals.Values) fx.Near(actor);
                fx.Near(_roadBear);
                fx.Near(_rattler);
            }
        }

        private void ShowContact(Transform actor, MonsterState enemy, bool critical, bool shield = false)
        {
            if (actor == null || _hero == null || _game == null) return;
            var fx = Picture;
            bool reduced = _atmosphere != null && _atmosphere.ReducedEffects;
            Vector3 direction = shield ? _hero.forward : actor.position - _hero.position;
            direction.y = 0;
            direction = direction.sqrMagnitude < .001f ? _hero.forward : direction.normalized;
            Transform weapon = _equippedVisual != null ? _equippedVisual : _weaponHost;
            Vector3 point = fx.Contact(actor, shield ? null : weapon, direction, shield);
            var kind = shield ? CombatPicture.Surface.Block : CombatPicture.Classify(enemy);
            Vector3 displayedPoint = CombatFxPoint(point);
            fx.Burst(kind, displayedPoint, CombatFxDirection(direction), critical, reduced);
            if (!shield && _game.Progression.Equipment.Weapon?.Definition.Family == WeaponFamily.Mace)
                fx.Burst(CombatPicture.Surface.Dust, displayedPoint, Vector3.up, false, reduced);
            if (kind == CombatPicture.Surface.Steel || shield) fx.Flash(actor, reduced);
            if (weapon != null) fx.Flash(weapon, reduced);
            if (!shield && critical && _cameraRig != null && !reduced) _cameraRig.CriticalKick(direction);
        }
    }

    [DefaultExecutionOrder(900)]
    public sealed class CombatPicture : MonoBehaviour
    {
        public enum Surface { Steel, Blood, Ash, Block, Dust, Ember }
        public static Surface Classify(MonsterState creature)
        {
            if (creature == null) return Surface.Dust;
            if (creature.Role == MonsterRole.Shield) return Surface.Steel;
            if (creature.Family == MonsterFamily.Undead ||
                (creature.Family == MonsterFamily.Legacy && creature.Kind == 0)) return Surface.Ash;
            if (creature.Family == MonsterFamily.Animal) return Surface.Blood;
            return AshenAtmosphere.Armored(creature) ? Surface.Steel : Surface.Blood;
        }

        private readonly ParticleSystem[] bursts = new ParticleSystem[6];
        private readonly List<Renderer> parts = new List<Renderer>();
        private Transform hero, blade, tip;
        private TrailRenderer arc;
        private Material stroke;
        private WeaponItem lastWeapon;
        private bool swing, hammer;
        private Vector3 previous;
        private float nextDust, trailEnd;
        private static readonly Color[] Hues = {
            new Color(1f,.81f,.31f), new Color(.38f,.016f,.021f), new Color(.46f,.43f,.41f),
            new Color(1f,.95f,.71f), new Color(.53f,.43f,.32f), new Color(1f,.22f,.03f)
        };

        // A single shared transparent pass for the tapering ribbon and soft contact motes.
        private Material Stroke
        {
            get
            {
                if (stroke == null) stroke = new Material(Resources.Load<Shader>("AshenStroke"));
                return stroke;
            }
        }

        private ParticleSystem Pool(Surface surface)
        {
            int index = (int)surface;
            if (bursts[index] != null) return bursts[index];
            var go = new GameObject("Ashen impact " + surface);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 48;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = Stroke;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (surface == Surface.Steel || surface == Surface.Block)
            {
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = .032f;
                renderer.lengthScale = 1.3f;
            }
            var fade = ps.colorOverLifetime;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white,0), new GradientColorKey(Color.gray,1) },
                new[] { new GradientAlphaKey(1,0), new GradientAlphaKey(.72f,.42f), new GradientAlphaKey(0,1) });
            fade.color = gradient; fade.enabled = true;
            return bursts[index] = ps;
        }

        public void Burst(Surface surface, Vector3 position, Vector3 outward, bool critical, bool reduced)
        {
            var ps = Pool(surface);
            ps.transform.position = position;
            bool fan = surface == Surface.Block || surface == Surface.Steel;
            int count = reduced ? 3 : surface == Surface.Dust ? 5 : critical ? 18 : fan ? 13 : 9;
            var across = Vector3.Cross(Vector3.up, outward);
            if (across.sqrMagnitude < .01f) across = Vector3.right;
            for (int i = 0; i < count; i++)
            {
                float u = (float)i / (count-1), v = (i * 13 % 19) / 19f;
                Vector3 speed = across * (2*u-1) + Vector3.up * (.15f+v) + outward * (.16f+.28f*v);
                if (fan) speed = across * (2*u-1) + Vector3.up * (.24f + .7f*Mathf.Sin(u*Mathf.PI)) + outward * (.1f+v*.45f);
                if (surface == Surface.Blood) speed.y -= .95f;
                float size = fan ? .045f : surface == Surface.Dust ? .18f : .07f;
                ps.Emit(new ParticleSystem.EmitParams {
                    position = position, velocity = speed * (fan ? 3.5f : surface == Surface.Dust ? .48f : 1.3f),
                    startSize = size * (.65f+v), startColor = Hues[(int)surface],
                    startLifetime = (fan ? .12f : .23f) + v*.14f
                }, 1);
            }
            if (surface == Surface.Ash && !reduced) Burst(Surface.Ember, position, outward, false, true);
            if (fan && !reduced) PlayAccent(surface,position,outward);
        }

        private static bool Solid(Renderer renderer) => renderer != null && renderer.enabled &&
            (renderer is SkinnedMeshRenderer || renderer is MeshRenderer) && renderer.gameObject.activeInHierarchy;

        public Vector3 Contact(Transform actor, Transform weapon, Vector3 direction, bool shield)
        {
            Vector3 estimate = actor.position;
            if (weapon != null) estimate = tip != null && blade == weapon ? tip.position : weapon.position;
            actor.GetComponentsInChildren(false,parts);
            float best = float.MaxValue;
            Vector3 result = actor.position;
            foreach (var mesh in parts)
            {
                if (!Solid(mesh)) continue;
                Bounds box = mesh.bounds;
                if (box.size.sqrMagnitude < .005f || box.size.sqrMagnitude > 100f) continue;
                Vector3 p = box.ClosestPoint(estimate);
                float distance = (estimate-p).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                // Bias towards the visible torso instead of a loose extremity of the skinned bounds.
                result = shield ? box.center : Vector3.Lerp(p,box.center,.44f);
            }
            // A broad skinned bound (or the fallback capsule) can reach past the midpoint of the duel.
            if (!shield && hero != null)
            {
                Vector3 contactOffset = result - actor.position;
                float height = contactOffset.y;
                contactOffset.y = 0;
                Vector3 separation = actor.position - hero.position;
                separation.y = 0;
                result = actor.position + Vector3.up * height +
                    Vector3.ClampMagnitude(contactOffset,separation.magnitude * .30f);
            }
            return result - direction*.025f;
        }

        private void LocateTip(Transform weapon)
        {
            if (tip != null)
            {
                tip.gameObject.SetActive(false);
                Destroy(tip.gameObject);
            }
            var socket = new GameObject("Ashen weapon arc");
            tip = socket.transform;
            tip.SetParent(weapon,false);
            weapon.GetComponentsInChildren(false,parts);
            float far = 0;
            foreach (var renderer in parts)
            {
                if (!Solid(renderer)) continue;
                var b = renderer.localBounds;
                var ext = b.extents;
                var t = renderer.transform;
                var h = Vector3.Scale(ext, t.lossyScale);
                int axis = Mathf.Abs(h.x) > Mathf.Abs(h.y) ? 0 : 1;
                if (Mathf.Abs(h.z) > Mathf.Abs(h[axis])) axis = 2;
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Vector3 local = b.center; local[axis] += sign * ext[axis] * .92f;
                    Vector3 end = t.TransformPoint(local);
                    float d = (end - weapon.position).sqrMagnitude;
                    if (d > far && d < 16) { far = d; tip.position = end; }
                }
            }
            arc = socket.AddComponent<TrailRenderer>();
            arc.emitting = false;
            arc.sharedMaterial = Stroke;
            arc.shadowCastingMode = ShadowCastingMode.Off;
            arc.receiveShadows = false;
            arc.minVertexDistance = .008f;
            arc.textureMode = LineTextureMode.Stretch;
            arc.endWidth = 0;
            previous = tip.position;
        }

        public void Swing(Transform root, Transform weapon, WeaponItem item, bool active, bool reduced)
        {
            hero = root;
            if (blade != weapon || arc == null || lastWeapon != item)
            {
                blade = weapon; lastWeapon = item;
                LocateTip(weapon);
                var def = item?.Definition;
                var family = def?.Family ?? WeaponFamily.Sword;
                bool heavy = def != null && def.TwoHanded;
                hammer = family == WeaponFamily.Mace;
                arc.time = family == WeaponFamily.Dagger ? .055f : heavy ? .14f : .095f;
                arc.startWidth = family == WeaponFamily.Dagger ? .026f : heavy ? .155f : .079f;
                Color tint = new Color(.72f,.84f,1f,.43f);
                if (item != null && item.Value > 0)
                    tint = item.Affix == WeaponAffix.Siphon ? new Color(.94f,.19f,.09f,.64f) :
                        item.Affix == WeaponAffix.Ward ? new Color(.26f,.71f,1f,.64f) :
                        item.Affix == WeaponAffix.Haste ? new Color(.34f,1f,.83f,.58f) : new Color(1,.55f,.13f,.64f);
                arc.startColor = tint;
                tint.a = 0; arc.endColor = tint;
                nextDress = 0;
            }
            swing = active && !reduced && item?.Definition.Family != WeaponFamily.Bow;
        }

        private void LateUpdate()
        {
            if (arc == null || tip == null) return;
            float distance = (tip.position - previous).sqrMagnitude;
            bool draw = swing && distance > .000016f && distance <= 6.25f;
            if (draw)
            {
                arc.enabled = true;
                arc.emitting = true;
                trailEnd = Time.time + arc.time;
            }
            else
            {
                arc.emitting = false;
                if (Time.time >= trailEnd || distance > 6.25f)
                {
                    arc.enabled = false;
                    arc.Clear();
                }
            }
            if (draw && hammer && Time.time >= nextDust)
            {
                Burst(Surface.Dust,tip.position,Vector3.up,false,false);
                nextDust = Time.time + .075f;
            }
            previous = tip.position;
            swing = false;
        }

        private readonly List<(Animator animator, float speed, float until)> paused =
            new List<(Animator, float, float)>();
        private readonly List<Animator> rigs = new List<Animator>();

        public void PauseTarget(Transform actor, float duration)
        {
            actor.GetComponentsInChildren(false,rigs);
            foreach (var rig in rigs)
            {
                if (rig == null || rig.speed == 0) continue;
                paused.Add((rig,rig.speed,Time.unscaledTime+duration));
                rig.speed = 0;
            }
        }

        private void ReleaseRigs(bool all)
        {
            for (int i = paused.Count-1; i >= 0; --i)
            {
                var slot = paused[i];
                if (!all && Time.unscaledTime < slot.until) continue;
                if (slot.animator != null && slot.animator.speed == 0) slot.animator.speed = slot.speed;
                paused.RemoveAt(i);
            }
        }

        private void OnDisable()
        {
            ReleaseRigs(true);
            if (arc != null) { arc.emitting = false; arc.Clear(); }
        }
        // Two licensed, passive SquigglyFish prefabs. Keep stock audio and the demo scripts out of the player.
        private readonly GameObject[] accents = new GameObject[2];
        private readonly ParticleSystem[][] accentParts = new ParticleSystem[2][];
        private readonly bool[] accentChecked = new bool[2];
        private void PlayAccent(Surface surface, Vector3 point, Vector3 outward)
        {
            int index = surface == Surface.Block ? 1 : 0;
            if (!accentChecked[index])
            {
                accentChecked[index] = true;
                var prefab = Resources.Load<GameObject>("ARE/Cinema/" + surface);
                if (prefab != null)
                {
                    var instance = Instantiate(prefab,transform);
                    instance.name = "Ashen accent " + surface;
                    instance.transform.localScale = Vector3.one * (index == 1 ? .43f : .32f);
                    accents[index] = instance;
                    accentParts[index] = instance.GetComponentsInChildren<ParticleSystem>(true);
                    foreach (var ps in accentParts[index])
                    {
                        var main = ps.main;
                        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                        main.maxParticles = Mathf.Min(main.maxParticles, 24);
                        main.simulationSpeed = 1.65f;
                    }
                }
            }
            if (accents[index] == null) return;
            accents[index].transform.SetPositionAndRotation(point, Quaternion.LookRotation(outward));
            foreach (var ps in accentParts[index])
            {
                // Use the short material flashes only, without the sci-fi shield hologram or expanding ring.
                if (ps.name != "Sparks" && ps.name != "Glints" && ps.name != "Flash") continue;
                ps.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
                ps.Play(false);
            }
        }

        private Shader moon;
        private float nextDress;
        private bool dressing, bright, dim;
        private readonly List<Material> materials = new List<Material>();
        private readonly Dictionary<Material, Renderer> dressed = new Dictionary<Material, Renderer>();
        private readonly Dictionary<Material, float> flashes = new Dictionary<Material, float>();
        private readonly List<Material> finished = new List<Material>();
        private static readonly int FlashId = Shader.PropertyToID("_AshenFlash");

        public void Dress(Transform root, Transform grip, Transform shield, bool lantern, bool reduced)
        {
            dressing = Time.time >= nextDress || bright != lantern || dim != reduced;
            if (!dressing) return;
            finished.Clear();
            foreach (var pair in dressed)
                if (pair.Value == null || pair.Key == null) finished.Add(pair.Key);
            foreach (var unused in finished)
            {
                dressed.Remove(unused);
                if (unused != null) Destroy(unused);
            }
            nextDress = Time.time + .4f;
            bright = lantern; dim = reduced;
            if (moon == null) moon = Resources.Load<Shader>("AshenMoon");
            if (moon == null || !moon.isSupported) { dressing = false; return; }
            Coat(root, grip, shield, true);
        }

        public void Near(Transform actor)
        {
            if (dressing && actor != null && actor.gameObject.activeInHierarchy && hero != null &&
                (actor.position - hero.position).sqrMagnitude <= 18f*18f)
                Coat(actor, null, null, false);
        }

        private void Coat(Transform actor, Transform grip, Transform shield, bool player)
        {
            actor.GetComponentsInChildren(false,parts);
            foreach (var mesh in parts)
            {
                if (!Solid(mesh)) continue;
                bool gear = (grip != null && mesh.transform.IsChildOf(grip)) ||
                    (shield != null && mesh.transform.IsChildOf(shield));
                mesh.GetSharedMaterials(materials);
                bool changed = false;
                for (int i = 0; i < materials.Count; i++)
                {
                    var mat = materials[i];
                    if (mat == null || mat.shader == null) continue;
                    if (mat.shader != moon)
                    {
                        // Only migrate opaque Lit surfaces. Leave hair, cutouts, cloth masks and bespoke effects intact.
                        if (mat.renderQueue > 2450 || (mat.shader.name != "Universal Render Pipeline/Lit" &&
                            mat.shader.name != "Universal Render Pipeline/Simple Lit" && mat.shader.name != "Standard") ||
                            mat.IsKeywordEnabled("_ALPHATEST_ON") || mat.IsKeywordEnabled("_ALPHABLEND_ON")) continue;
                        var copy = new Material(moon) { name = "Moon / " + mat.name };
                        copy.CopyMatchingPropertiesFromMaterial(mat);
                        if (mat.HasProperty("_MainTex") && !mat.HasProperty("_BaseMap"))
                        {
                            copy.SetTexture("_BaseMap", mat.mainTexture);
                            copy.SetColor("_BaseColor",mat.color);
                        }
                        var label = (mat.name + " " + mesh.name).ToLowerInvariant();
                        bool steel = gear || label.Contains("metal") || label.Contains("steel") ||
                            label.Contains("armor") || label.Contains("sword") || label.Contains("helm") ||
                            label.Contains("plate") || label.Contains("weapon") || label.Contains("iron");
                        bool leather = label.Contains("leather") || label.Contains("leder") || label.Contains("boot");
                        if (!mat.HasProperty("_MetallicGlossMap") || mat.GetTexture("_MetallicGlossMap") == null)
                        {
                            copy.SetFloat("_Metallic",steel ? .7f : leather ? .06f : .012f);
                            copy.SetFloat("_Smoothness",steel ? .69f : leather ? .38f : .19f);
                        }
                        else copy.SetFloat("_Metallic",1f); // Lit samples the map directly, without its UI scalar.
                        if (!mat.IsKeywordEnabled("_EMISSION")) copy.SetColor("_EmissionColor",Color.black);
                        else if (!mat.HasProperty("_EmissionMap") || mat.GetTexture("_EmissionMap") == null)
                            copy.SetTexture("_EmissionMap", Texture2D.whiteTexture);
                        if (!mat.IsKeywordEnabled("_NORMALMAP")) copy.SetFloat("_BumpScale",0);
                        materials[i] = copy;
                        dressed.Add(copy, mesh);
                        mat = copy;
                        changed = true;
                    }
                    mat.SetFloat("_AshenMoon", dim ? .24f : .55f);
                    mat.SetFloat("_AshenLantern", player ? (bright ? .23f : .105f) : .045f);
                }
                if (changed) mesh.SetSharedMaterials(materials);
            }
        }

        public void Flash(Transform actor, bool reduced)
        {
            if (reduced || moon == null) return;
            actor.GetComponentsInChildren(false,parts);
            foreach (var mesh in parts)
            {
                if (!Solid(mesh)) continue;
                mesh.GetSharedMaterials(materials);
                foreach (var mat in materials)
                    if (mat != null && mat.shader == moon)
                    {
                        mat.SetFloat(FlashId,1);
                        flashes[mat] = Time.unscaledTime;
                    }
            }
        }

        private void Update()
        {
            ReleaseRigs(false);
            if (flashes.Count == 0) return;
            finished.Clear();
            foreach (var entry in flashes)
            {
                float value = Mathf.Clamp01(1f - (Time.unscaledTime - entry.Value) / .16f);
                if (entry.Key != null) entry.Key.SetFloat(FlashId,value*value);
                if (entry.Key == null || value <= 0) finished.Add(entry.Key);
            }
            foreach (var m in finished) flashes.Remove(m);
        }

        private void OnDestroy()
        {
            if (tip != null) Destroy(tip.gameObject);
            foreach (var m in dressed.Keys) if (m != null) Destroy(m);
            if (stroke != null) Destroy(stroke);
        }
    }
}
