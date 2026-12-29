using System;
using UnityEngine;

namespace AreArpg.UnityClient
{
    // Baked exclusively from the private authoring scene. Resource keys allow Unity to load
    // individual cells without pulling every mesh into memory when it reads the index.
    [Serializable]
    public sealed class WildwoodOutdoorIndex
    {
        public const string Directory = "ARE/ResourceLand/Outdoor/";
        public const string Key = Directory + "Index";
        public string sourceHash;
        public WildwoodOutdoorCell[] cells;
    }

    [Serializable]
    public sealed class WildwoodOutdoorCell
    {
        public string key;
        public string parent;
        public Bounds bounds;
    }

    internal sealed class WildwoodOutdoorContent
    {
        readonly WildwoodOutdoorIndex index;
        readonly GameObject[] cells;
        readonly ResourceRequest[] requests;
        readonly Transform root;
        readonly GameObject landmarks;
        Vector3 last;
        bool positioned, indoor, pending;

        internal bool IsPresent => root != null;
        internal GameObject[] Roots { get; }


        internal WildwoodOutdoorContent(Transform owner, Vector3 origin, WildwoodOutdoorIndex index)
        {
            this.index = index;
            cells = new GameObject[index.cells.Length];
            requests = new ResourceRequest[cells.Length];
            var prefab = Resources.Load<GameObject>(WildwoodOutdoorIndex.Directory + "Landmarks");
            if (prefab == null) throw new InvalidOperationException("Wildwood landmark bake is missing.");
            landmarks = UnityEngine.Object.Instantiate(prefab, owner);
            root = landmarks.transform;
            root.name = "Wildwood exterior";
            root.position = origin;
            Roots = new GameObject[root.childCount];
            for (int i = 0; i < Roots.Length; ++i) Roots[i] = root.GetChild(i).gameObject;
        }

        internal void Place(Vector3 worldPosition, bool underRoof = false)
        {
            if (!pending && positioned && underRoof == indoor && (worldPosition - last).sqrMagnitude < 16f) return;
            bool roofChanged = !positioned || indoor != underRoof;
            pending = false;
            positioned = true;
            indoor = underRoof;
            last = worldPosition;
            Vector3 local = root.InverseTransformPoint(worldPosition);
            for (int i = 0; i < cells.Length; ++i)
            {
                var cell = index.cells[i];
                Vector3 point = local;
                point.y = cell.bounds.center.y;
                float distance = cell.bounds.SqrDistance(point);
                if (distance > 196f * 196f)
                {
                    if (cells[i] != null)
                    {
                        cells[i].SetActive(false);
                        UnityEngine.Object.Destroy(cells[i]);
                        cells[i] = null;
                    }
                    requests[i] = null;
                    continue;
                }
                if (cells[i] != null)
                {
                    if (roofChanged) SetVisible(cells[i], !underRoof);
                    continue;
                }
                string path = WildwoodOutdoorIndex.Directory + cell.key;
                if (requests[i] == null) requests[i] = Resources.LoadAsync<GameObject>(path);
                if (!requests[i].isDone && distance > 64f * 64f) { pending = true; continue; }
                // A cold start can put the hero directly in a cell without a prefetch frame.
                var prefab = requests[i].isDone ? requests[i].asset as GameObject : Resources.Load<GameObject>(path);
                if (prefab == null) throw new InvalidOperationException("Wildwood cell is missing: " + path);
                cells[i] = UnityEngine.Object.Instantiate(prefab, root.Find(cell.parent), false);
                if (underRoof) SetVisible(cells[i], false);
                requests[i] = null;
            }
        }

        static void SetVisible(GameObject cell, bool visible)
        {
            foreach (var renderer in cell.GetComponentsInChildren<Renderer>(true))
                renderer.forceRenderingOff = !visible;
        }

        internal void Dispose()
        {
            if (root == null) return;
            root.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(root.gameObject);
        }
    }
}
