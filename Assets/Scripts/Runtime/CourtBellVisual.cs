using AreArpg.Core;
using UnityEngine;

namespace AreArpg.UnityClient
{
    /// <summary>Only the bell's actual bronze body changes. Roof ornament, arch, path and all Core collision remain untouched.</summary>
    public sealed class CourtBellVisual : MonoBehaviour
    {
        private CourtBellArt _art;
        private MeshFilter _tower;
        private MeshRenderer _towerRenderer;
        private Material _bronze;
        private Transform _bell;
        private Transform _debris;
        private Transform _courtFrame;
        private float _tollTime = -1f;
        public bool BellVisible => _bell != null && _bell.gameObject.activeSelf;
        public int VisibleFragmentCount => _debris != null && _debris.gameObject.activeSelf ? _debris.childCount : 0;

        public static CourtBellVisual Bind(Transform tower) => BindInCourt(tower, null);

        // A neighbouring courtyard has already been translated and rotated.
        // Use the same meshes without registering a second sound or quest owner.
        internal static CourtBellVisual BindInCourt(Transform tower, Transform courtFrame)
        {
            if (tower == null) return null;
            var existing = tower.GetComponent<CourtBellVisual>();
            if (existing != null) return existing;
            var art = Resources.Load<CourtBellArt>(CourtBellArt.ResourceKey);
            var filter = tower.GetComponentInChildren<MeshFilter>();
            var renderer = filter != null ? filter.GetComponent<MeshRenderer>() : null;
            if (art == null || !art.Valid || filter == null || filter.sharedMesh != art.SourceMesh ||
                renderer == null || renderer.sharedMaterials.Length <= CourtBellArt.BronzeSlot) return null;
            var view = tower.gameObject.AddComponent<CourtBellVisual>();
            view._courtFrame = courtFrame;
            view._art = art; view._tower = filter; view._towerRenderer = renderer;
            view._bronze = renderer.sharedMaterials[CourtBellArt.BronzeSlot];
            filter.sharedMesh = art.TowerWithoutBell;
            view._bell = view.Part("ARE_CourtBell_Bronze", art.Bell, tower).transform;
            view._bell.localPosition = art.Pivot;
            return view;
        }

        private GameObject Part(string name, Mesh mesh, Transform parent)
        {
            var part = new GameObject(name); part.transform.SetParent(parent, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _bronze;
            renderer.shadowCastingMode = _towerRenderer.shadowCastingMode;
            renderer.receiveShadows = _towerRenderer.receiveShadows;
            return part;
        }

        public void Project(BellState state)
        {
            bool broken = state == BellState.Broken;
            _bell.gameObject.SetActive(!broken);
            if (broken)
            {
                _tollTime = -1f;
                _bell.localRotation = Quaternion.identity;
                if (_debris == null) BuildDebris();
            }
            if (_debris != null) _debris.gameObject.SetActive(broken);
        }

        private void BuildDebris()
        {
            _debris = new GameObject("ARE_CourtBell_BronzeFragments").transform;
            _debris.SetParent(transform, false);
            // The western foot of the tower, away from the southern village passage. These are passive props.
            Vector3[] offsets = {
                new Vector3(-2.30f, 0f, -.65f), new Vector3(-2.85f, 0f, .20f),
                new Vector3(-2.35f, 0f, 1.05f), new Vector3(-2.95f, 0f, 1.50f)
            };
            for (int i = 0; i < _art.Fragments.Length; i++)
            {
                var part = Part("Bronzetrümmer " + (i + 1), _art.Fragments[i], _debris);
                var t = part.transform; t.localPosition = offsets[i];
                t.localRotation = Quaternion.Euler(58f + 9f * i, 17f + 73f * i, 22f - 11f * i);
                Vector3 p = _courtFrame == null ? t.position : _courtFrame.InverseTransformPoint(t.position);
                float ground = CourtLayout.HeightMm((long)(p.x * 1000), (long)(p.z * 1000)) / 1000f;
                if (_courtFrame != null)
                    ground = _courtFrame.TransformPoint(new Vector3(p.x, ground, p.z)).y;
                t.position += Vector3.up * (ground + .035f - part.GetComponent<MeshRenderer>().bounds.min.y);
            }
        }

        public void Toll()
        {
            if (BellVisible) _tollTime = 0f;
        }

        private void Update()
        {
            if (_tollTime < 0f || !BellVisible) return;
            _tollTime += Time.deltaTime;
            if (_tollTime >= 9.73f)
            {
                _bell.localRotation = Quaternion.identity; _tollTime = -1f; return;
            }
            _bell.localRotation = Quaternion.Euler(0f, 0f,
                12f * Mathf.Sin(_tollTime * 2.7f) * (1f - _tollTime / 9.73f));
        }

        private void OnDestroy()
        {
            if (_tower != null && _art != null && _tower.sharedMesh == _art.TowerWithoutBell)
                _tower.sharedMesh = _art.SourceMesh;
        }
    }
}
