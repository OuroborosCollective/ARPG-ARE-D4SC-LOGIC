using UnityEngine;

namespace AreArpg.UnityClient
{
    internal static class MarketGoodsPresentation
    {
        internal static void Dress(Transform village)
        {
            foreach (Transform site in village.GetComponentsInChildren<Transform>(true))
            {
                switch (site.name)
                {
                    case "west-market-barrels": Replace(site, "Markt_Seilerstand"); break;
                    case "east-market-barrels": Replace(site, "Markt_Toepferstand"); break;
                    case "Mara supply chest": Replace(site, "Markt_Vorratskisten"); break;
                }
            }
        }

        // All trade and walkability remain with the existing site. Fit the goods to its occupied footprint.
        private static void Replace(Transform site, string key)
        {
            Renderer[] original = site.GetComponentsInChildren<Renderer>();
            if (original.Length == 0) return;
            Bounds envelope = original[0].bounds;
            foreach (Renderer part in original) envelope.Encapsulate(part.bounds);
            Transform display = new GameObject(key).transform;
            display.SetParent(site, false);
            display.rotation = Quaternion.identity;
            var inherited = display.lossyScale;
            display.localScale = new Vector3(1f / inherited.x, 1f / inherited.y, 1f / inherited.z);
            if (!PassiveArtVisuals.TryBind(display, key))
            {
                Object.Destroy(display.gameObject);
                return;
            }
            Renderer[] pieces = display.GetComponentsInChildren<Renderer>();
            Bounds size = pieces[0].bounds;
            foreach (Renderer piece in pieces) size.Encapsulate(piece.bounds);
            float scale = Mathf.Min(envelope.size.x / size.size.x, envelope.size.y / size.size.y, envelope.size.z / size.size.z);
            display.localScale *= scale;
            var fitted = pieces[0].bounds;
            foreach (Renderer piece in pieces) fitted.Encapsulate(piece.bounds);
            display.position += new Vector3(envelope.center.x - fitted.center.x, envelope.min.y - fitted.min.y, envelope.center.z - fitted.center.z);
            foreach (Renderer part in original) part.enabled = false;
        }
    }
}
