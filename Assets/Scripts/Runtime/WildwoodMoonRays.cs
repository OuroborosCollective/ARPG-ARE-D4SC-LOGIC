using UnityEngine;
using UnityEngine.Rendering;

namespace AreArpg.UnityClient
{
    internal sealed class WildwoodMoonRays : MonoBehaviour
    {
        private Material _material;

        internal void Build(Shader shader, params Vector3[] bases)
        {
            _material = new Material(shader);
            for (int i = 0; i < bases.Length; i++)
            {
                var ray = GameObject.CreatePrimitive(PrimitiveType.Quad);
                ray.name = "Mondlicht " + (i + 1);
                var col = ray.GetComponent<Collider>();
                if (col != null) { col.enabled = false; if (Application.isPlaying) Destroy(col); else DestroyImmediate(col); }
                ray.transform.SetParent(transform, false);
                ray.transform.localPosition = bases[i] + new Vector3(.35f, 2.8f, 0f);
                ray.transform.localRotation = Quaternion.Euler(10f, i * 52f, -16f);
                ray.transform.localScale = new Vector3(.9f + .2f * i, 5.4f, 1f);
                var renderer = ray.GetComponent<Renderer>();
                renderer.sharedMaterial = _material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }

        private void OnDestroy()
        {
            if (_material == null) return;
            if (Application.isPlaying) Destroy(_material); else DestroyImmediate(_material);
        }
    }
}
