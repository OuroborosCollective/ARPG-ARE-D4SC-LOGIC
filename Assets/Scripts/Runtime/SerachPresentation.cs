using AreArpg.Core;
using UnityEngine;

namespace AreArpg.UnityClient
{
    public sealed partial class ArenaRuntime
    {
        private static readonly Color SerachFlame = new Color(.92f, .025f, .042f);
        internal (Camera view, Transform hero, AshenAtmosphere air) FlameObserver => (_camera, _hero, _atmosphere);
        private Transform _serachFigure;
        private Transform _childChapelDoor;
        private readonly Transform[] _childChapelHinges = new Transform[2];
        // The court face of the separating wall (64 m - 0.125 m) less half a leaf and 5 mm of air.
        private const float ChildChapelLeafZ = 63.79f;

        /// <summary>Project the Core's separated rear room in the existing choir chapel.</summary>
        private void BuildChildChapel(Transform scenery) => BuildCourtChapel(scenery, controlsDoor: true);

        // Both views project the same court-local wall and saved door pose. Only
        // the occupied court owns the hinges that respond to an interaction.
        private void BuildCourtChapel(Transform scenery, bool controlsDoor)
        {
            var root = new GameObject("Serach_Kinderkapelle_Wand").transform;
            root.SetParent(scenery, false);
            float floor = CourtLayout.HeightMm(0, 64000) * .001f;
            var stone = new Color(.30f, .29f, .28f);
            void Wall(string name, Vector3 center, Vector3 size)
            {
                var wall = Shape(PrimitiveType.Cube, name, center, size, stone);
                wall.SetParent(root, false);
            }
            Wall("Kinderkapelle_Wand_Links", new Vector3(-2.2f, floor + 1.5f, 64f), new Vector3(2f, 3f, .25f));
            Wall("Kinderkapelle_Wand_Rechts", new Vector3(2.2f, floor + 1.5f, 64f), new Vector3(2f, 3f, .25f));
            Wall("Kinderkapelle_Tuersturz", new Vector3(0f, floor + 2.85f, 64f), new Vector3(2.4f, .3f, .25f));
            Wall("Kinderkapelle_Seitenwand_Links", new Vector3(-3.2f, floor + 1.5f, 65.25f), new Vector3(.25f, 3f, 2.5f));
            Wall("Kinderkapelle_Seitenwand_Rechts", new Vector3(3.2f, floor + 1.5f, 65.25f), new Vector3(.25f, 3f, 2.5f));
            Wall("Kinderkapelle_Rueckwand", new Vector3(0f, floor + 1.5f, 66.5f), new Vector3(6.4f, 3f, .25f));
            // Two 1.2 m leaves hang on the court face of the wall. Opened, each folds flat onto its own 2.0 m wall segment and
            // stays inside the band the Core blocks in front of the wall (half wall plus player radius), out of the walkable court.
            var door = new GameObject("Serach_Kinderkapelle_Tuer").transform;
            door.SetParent(root, false);
            door.localPosition = new Vector3(0f, floor, ChildChapelLeafZ);
            var left = ChildChapelLeaf(door, "Links", -1.2f);
            var right = ChildChapelLeaf(door, "Rechts", 1.2f);
            if (controlsDoor)
            {
                _childChapelDoor = door;
                _childChapelHinges[0] = left;
                _childChapelHinges[1] = right;
            }
            PlaceChildMonument(scenery);
        }

        /// <summary>The owner's cherub monument (2026-12-13) right of the children's chapel front, turned to the pilgrim path. The
        /// Core blocks its footprint (<see cref="ChildMonument"/>); without the private model a plinth marks it.</summary>
        private void PlaceChildMonument(Transform scenery)
        {
            float x = ChildMonument.Xmm * .001f, z = ChildMonument.Zmm * .001f;
            var root = new GameObject("ARE_Engelempore").transform;
            root.SetParent(scenery, false);
            float floor = CourtLayout.HeightMm(ChildMonument.Xmm, ChildMonument.Zmm) * .001f;
            root.localPosition = new Vector3(x, floor, z);
            root.localRotation = Quaternion.LookRotation(Vector3.left); // its 1.9 m width runs along the path, its face looks west to it
            if (PassiveArtVisuals.TryBind(root, "Engelempore")) return;
            var plinth = Shape(PrimitiveType.Cube, "Engelempore_Sockel", Vector3.zero, new Vector3(1.6f, 1.2f, .7f), new Color(.33f, .31f, .29f));
            plinth.SetParent(root, false); plinth.localPosition = new Vector3(0f, .6f, 0f); plinth.localRotation = Quaternion.identity;
        }

        private Quaternion ChildChapelPose => Quaternion.Euler(0f, _game.Progression.ChildChapelOpen ? 180f : 0f, 0f);

        private Transform ChildChapelLeaf(Transform door, string side, float hingeX)
        {
            var hinge = new GameObject("Kinderkapelle_Tuerangel_" + side).transform;
            hinge.SetParent(door, false);
            hinge.localPosition = new Vector3(hingeX, 0f, 0f);
            hinge.localRotation = ChildChapelPose;
            var leaf = Shape(PrimitiveType.Cube, "Kinderkapelle_Tuerblatt_" + side, new Vector3(-hingeX * .5f, 1.35f, 0f),
                new Vector3(1.2f, 2.7f, .16f), new Color(.24f, .16f, .12f));
            leaf.SetParent(hinge, false);
            return hinge;
        }

        private void UpdateChildChapelDoor()
        {
            if (_childChapelDoor == null) return;
            var pose = ChildChapelPose;
            foreach (var hinge in _childChapelHinges) hinge.localRotation = pose;
        }

        private void PlaceChronicle(Transform scenery)
        {
            var root = new GameObject("Verbrannte Chronik").transform;
            root.SetParent(scenery, false);
            float x = ArenaSimulation.ChronicleX * .001f, z = ArenaSimulation.ChronicleZ * .001f;
            root.position = new Vector3(x, GroundHeight(x, z), z);
            if (!PassiveArtVisuals.TryBind(root, "Serach_Chronicle"))
            {
                // A missing private overlay must not prevent the public build from reading the book.
                void Part(string label, Vector3 pos, Vector3 size, Color tint, float tilt = 0)
                {
                    var t = Shape(PrimitiveType.Cube, label, root.position + pos, size, tint);
                    t.SetParent(root, true);
                    t.localRotation = Quaternion.Euler(-22, 0, tilt);
                }
                var oak = new Color(.22f, .14f, .09f);
                Part("Lesepult", new Vector3(0, .95f, 0), new Vector3(.86f,.08f,.52f), oak);
                foreach (int side in new[] { -1, 1 })
                {
                    var leg = Shape(PrimitiveType.Cube, "Holzfuß", root.position + new Vector3(.24f*side,.46f,0),
                        new Vector3(.09f,.92f,.26f), new Color(.16f,.16f,.09f));
                    leg.SetParent(root, true);
                    Part("Einband", new Vector3(side*.178f,1.04f,-.04f), new Vector3(.36f,.07f,.45f), new Color(.11f,.065f,.04f), side*6);
                    Part("Pergament", new Vector3(side*.17f,1.079f,-.057f), new Vector3(.318f,.03f,.41f), new Color(.61f,.48f,.29f), side*6);
                }
            }
            for (int i = 0; i < 3; i++)
            {
                float h = .033f + i*.019f;
                var wax = Shape(PrimitiveType.Cylinder, "Wachsrest", root.position + new Vector3(-.48f+i*.12f,h,-.27f),
                    new Vector3(.082f,h,.082f), new Color(.65f,.52f,.31f));
                wax.SetParent(root, true);
            }
        }

        private void PlaceSerach(Transform scenery)
        {
            PlaceChronicle(scenery);
            var old = scenery.Find("Art_EntryCourtWorld/Glockenhof/Dochtpilger");
            if (old != null) old.gameObject.SetActive(false);
            _serachFigure = CreateSerachVisual(scenery);
            // The lantern socket follows the animated hand even during a camera
            // rebase. Only the resident speaker needs continuous bone updates.
            foreach (var rig in _serachFigure.GetComponentsInChildren<Animator>(true))
                rig.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _serachFigure.gameObject.SetActive(_game.Progression.SerachPerson.CanSpeak);
        }

        // Coordinates in the authored court. Only PlaceSerach owns the interaction
        // anchor. The village can render the same model without registering a target.
        private Transform CreateSerachVisual(Transform scenery)
        {
            var figure = new GameObject(CourtLore.SerachName).transform;
            figure.SetParent(scenery, false);
            float x = CourtLore.SerachXmm * .001f, z = CourtLore.SerachZmm * .001f;
            float floor = CourtLayout.HeightMm(CourtLore.SerachXmm, CourtLore.SerachZmm) * .001f;
            figure.localPosition = new Vector3(x, floor, z);
            // He turns to the hero who comes up the pilgrim path into the bell court (#323), not to the exit.
            var towardArrival = new Vector3(-x, 0f, CourtLayout.BellCourtZmm * .001f - z);
            figure.localRotation = towardArrival.sqrMagnitude > .01f ? Quaternion.LookRotation(towardArrival) : Quaternion.Euler(0f, 180f, 0f);

            // The owner's revised model (Serach, der Dochtpilger, 2026-12-12) first; the first Pilgerkutte and the primitive
            // figure only where it is not provisioned.
            if (PassiveArtVisuals.TryBind(figure, "Serach_Dochtpilger") || PassiveArtVisuals.TryBind(figure, "Serach_Pilgerkutte"))
                TintSerachLantern(figure);
            else BuildSerachFallback(figure);
            // The authored socket follows the lantern idle at every level of detail.
            Transform wick = null;
            foreach (var part in figure.GetComponentsInChildren<Transform>(true))
            {
                if (part.name == "Socket_Lantern_Flame") { wick = part; break; }
                if (part.name == "Serach_Erinnerungsflamme") wick = part;
            }
            if (wick != null) MemoryFlame.Attach(wick, this, lantern: true);

            // The grave is a visual marker. It stays east of the pilgrim path and adds no collision.
            var grave = SerachShape(figure, PrimitiveType.Cube, "Serach_Grabstein", new Vector3(-.9f, .28f, -.3f),
                new Vector3(.47f, .57f, .19f), new Color(.29f, .28f, .26f));
            grave.localRotation = Quaternion.Euler(-8f, 0f, -7f);
            return figure;
        }

        private static void TintSerachLantern(Transform figure)
        {
            var properties = new MaterialPropertyBlock();
            int emission = Shader.PropertyToID("_EmissionColor");
            foreach (var renderer in figure.GetComponentsInChildren<Renderer>())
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

        private Transform SerachShape(Transform figure, PrimitiveType type, string name, Vector3 offset, Vector3 size, Color color)
        {
            var part = Shape(type, name, Vector3.zero, size, color);
            part.SetParent(figure, false);
            part.localPosition = offset;
            return part;
        }

        private void BuildSerachFallback(Transform figure)
        {
            var robe = new Color(.17f, .13f, .14f);
            SerachShape(figure, PrimitiveType.Capsule, "Serach_Kutte", new Vector3(0f, .81f, 0f), new Vector3(.7f, .81f, .55f), robe);
            SerachShape(figure, PrimitiveType.Sphere, "Serach_Kapuze", new Vector3(0f, 1.55f, .02f), new Vector3(.46f, .51f, .43f), robe);
            SerachShape(figure, PrimitiveType.Sphere, "Serach_Schleier", new Vector3(0f, 1.53f, .17f), new Vector3(.30f, .34f, .16f),
                new Color(.08f, .061f, .07f));

            var wood = new Color(.26f, .15f, .09f);
            SerachShape(figure, PrimitiveType.Cylinder, "Serach_Stab", new Vector3(.43f, .96f, .14f), new Vector3(.074f, .96f, .074f),
                wood).localRotation = Quaternion.Euler(0f, 0f, -6f);
            SerachShape(figure, PrimitiveType.Cylinder, "Serach_Stabkrümmung", new Vector3(.65f, 1.96f, .14f),
                new Vector3(.071f, .15f, .071f), wood).localRotation = Quaternion.Euler(0f, 0f, -52f);
            SerachShape(figure, PrimitiveType.Cube, "Serach_Laterne", new Vector3(-.38f, .91f, .22f), new Vector3(.17f, .25f, .17f), wood);
            var flame = SerachShape(figure, PrimitiveType.Sphere, "Serach_Erinnerungsflamme", new Vector3(-.38f, 1.08f, .22f),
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
