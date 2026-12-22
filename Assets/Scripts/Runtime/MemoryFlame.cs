using UnityEngine;
using UnityEngine.Rendering;

namespace AreArpg.UnityClient
{
    /// <summary>A single camera-facing projection. No trigger, persistence or quest logic.</summary>
    internal sealed class MemoryFlame : MonoBehaviour
    {
        private static readonly int Gather = Shader.PropertyToID("_Gather");
        private static readonly int Release = Shader.PropertyToID("_Release");
        private static readonly int Reduced = Shader.PropertyToID("_Reduced");
        private const float FadeSeconds = .58f;
        private Material _material;
        private ArenaRuntime _owner;
        private bool _lantern, _fading;
        private float _elapsed;

        internal static MemoryFlame Attach(Transform anchor, ArenaRuntime owner,
            bool lantern = false, bool fading = false)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = fading ? "MemoryAfterglow" : "MemoryFlame";
            var collider = quad.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            quad.transform.position = anchor.position;
            quad.transform.localScale = Vector3.one * (lantern ? .59f : 1.18f);
            // Keeping world scale avoids applying the marker's .22 scale to the flame twice.
            quad.transform.SetParent(fading ? anchor.parent : anchor, true);
            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var flame = quad.AddComponent<MemoryFlame>();
            flame._owner = owner;
            flame._lantern = lantern;
            flame._fading = fading;
            flame._material = new Material(Resources.Load<Shader>("LastLights"));
            renderer.sharedMaterial = flame._material;
            flame.Mask("_MainTex", "Waybook/Ember");
            flame.Mask("_Haze", "Waybook/Mist");
            flame.Mask("_Grain", "LastLights/GlassNoise");
            flame.Mask("_Ash", "LastLights/GiNoise");
            flame.Project();
            return flame;
        }

        private void Mask(string slot, string resource)
        {
            var texture = Resources.Load<Texture2D>("ARE/" + resource);
            if (texture != null) _material.SetTexture(slot, texture);
        }

        // The objective marker itself must vanish synchronously. Its brief afterimage belongs
        // to the current court, so a reload or region change also removes it immediately.
        internal void Taken()
        {
            if (isActiveAndEnabled) Attach(transform.parent, _owner, fading: true);
        }

        private void LateUpdate()
        {
            if (_fading)
            {
                _elapsed += Time.deltaTime;
                if (_elapsed >= FadeSeconds) { Destroy(gameObject); return; }
                _material.SetFloat(Release, _elapsed / FadeSeconds);
            }
            Project();
        }

        private void Project()
        {
            // A saved game may rebuild the court before initializing the camera and hero.
            if (!_owner) return;
            var (view, hero, air) = _owner.FlameObserver;
            if (view != null)
            {
                transform.rotation = view.transform.rotation;
                // The socket lies inside the lantern glass. Keep the wick just in front of it.
                if (_lantern) transform.position = transform.parent.position - view.transform.forward * .105f;
            }
            Vector3 offset = hero ? hero.position - transform.position : Vector3.zero;
            offset.y = 0f;
            float approach = _fading ? 1f : Mathf.InverseLerp(8f, 2.6f, offset.magnitude);
            _material.SetFloat(Gather, approach);
            _material.SetFloat(Reduced, air != null && air.ReducedEffects ? 1f : 0f);
        }

        private void OnDestroy() { if (_material != null) Destroy(_material); }
    }
}
