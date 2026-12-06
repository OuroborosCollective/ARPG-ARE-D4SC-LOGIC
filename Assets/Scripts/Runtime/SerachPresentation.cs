using AreArpg.Core;
using UnityEngine;

namespace AreArpg.UnityClient
{
    public sealed partial class ArenaRuntime
    {
        private static readonly Color SerachFlame = new Color(.92f, .025f, .042f);
        private Transform _serachFigure;

        private void PlaceSerach(Transform scenery)
        {
            var old = scenery.Find("Art_EntryCourtWorld/Glockenhof/Dochtpilger");
            _serachFigure = new GameObject(CourtLore.SerachName).transform;
            _serachFigure.SetParent(scenery, false);
            float x = CourtLore.SerachXmm * .001f, z = CourtLore.SerachZmm * .001f;
            _serachFigure.position = new Vector3(x, old != null ? old.position.y : GroundHeight(x, z), z);
            _serachFigure.rotation = old != null ? old.rotation : Quaternion.Euler(0f, 180f, 0f);

            if (PassiveArtVisuals.TryBind(_serachFigure, "Serach_Pilgerkutte")) TintSerachLantern();
            else BuildSerachFallback();
            if (old != null) old.gameObject.SetActive(false);

            // The grave is a visual marker. It stays east of the pilgrim path and adds no collision.
            var grave = SerachShape(PrimitiveType.Cube, "Serach_Grabstein", new Vector3(-.9f, .28f, -.3f),
                new Vector3(.47f, .57f, .19f), new Color(.29f, .28f, .26f));
            grave.localRotation = Quaternion.Euler(-8f, 0f, -7f);
        }

        private void TintSerachLantern()
        {
            var properties = new MaterialPropertyBlock();
            int emission = Shader.PropertyToID("_EmissionColor");
            foreach (var renderer in _serachFigure.GetComponentsInChildren<Renderer>())
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var material = materials[i];
                    if (material == null || material.name != "MAT_AW_Dochtpilger_Lantern" || !material.HasProperty(emission)) continue;
                    renderer.GetPropertyBlock(properties, i);
                    properties.SetColor(emission, SerachFlame);
                    renderer.SetPropertyBlock(properties, i);
                }
            }
        }

        private Transform SerachShape(PrimitiveType type, string name, Vector3 offset, Vector3 size, Color color)
        {
            var part = Shape(type, name, Vector3.zero, size, color);
            part.SetParent(_serachFigure, false);
            part.localPosition = offset;
            return part;
        }

        private void BuildSerachFallback()
        {
            var robe = new Color(.17f, .13f, .14f);
            SerachShape(PrimitiveType.Capsule, "Serach_Kutte", new Vector3(0f, .81f, 0f), new Vector3(.7f, .81f, .55f), robe);
            SerachShape(PrimitiveType.Sphere, "Serach_Kapuze", new Vector3(0f, 1.55f, .02f), new Vector3(.46f, .51f, .43f), robe);
            SerachShape(PrimitiveType.Sphere, "Serach_Schleier", new Vector3(0f, 1.53f, .17f), new Vector3(.30f, .34f, .16f),
                new Color(.08f, .061f, .07f));

            var wood = new Color(.26f, .15f, .09f);
            SerachShape(PrimitiveType.Cylinder, "Serach_Stab", new Vector3(.43f, .96f, .14f), new Vector3(.074f, .96f, .074f),
                wood).localRotation = Quaternion.Euler(0f, 0f, -6f);
            SerachShape(PrimitiveType.Cylinder, "Serach_Stabkrümmung", new Vector3(.65f, 1.96f, .14f),
                new Vector3(.071f, .15f, .071f), wood).localRotation = Quaternion.Euler(0f, 0f, -52f);
            SerachShape(PrimitiveType.Cube, "Serach_Laterne", new Vector3(-.38f, .91f, .22f), new Vector3(.17f, .25f, .17f), wood);
            var flame = SerachShape(PrimitiveType.Sphere, "Serach_Erinnerungsflamme", new Vector3(-.38f, 1.08f, .22f),
                new Vector3(.095f, .19f, .095f), new Color(.52f, .026f, .038f));
            var material = flame.GetComponent<Renderer>().sharedMaterial;
            if (material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", SerachFlame);
            }
        }
    }
}
