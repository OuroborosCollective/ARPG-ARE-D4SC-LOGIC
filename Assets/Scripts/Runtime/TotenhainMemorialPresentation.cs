using AreArpg.Core;
using UnityEngine;

namespace AreArpg.UnityClient
{
    /// <summary>
    /// Projection of the memorial grave in the Totenhain (#266): the broken stone with one white flower, the inscription and
    /// her story on a reading panel, and Serach's remembrance at his existing conversation. Presentation only: nothing here
    /// saves, and the Core decides who may read and ask. The texts are the owner's approved wording from the Core.
    /// </summary>
    public sealed partial class ArenaRuntime
    {
        public const string MemorialArtKey = "TotenhainGedenkgrab";
        // Labels without a counterpart in the approved wording: short and neutral, no new lore.
        private const string MemorialVerb = "Lesen", MemorialTitle = "Gedenkgrab", MemorialStoryLabel = "Ihre Geschichte lesen",
            MemorialInscriptionLabel = "Zur Inschrift";
        private static readonly Color MemorialStone = new Color(.49f, .46f, .40f), MemorialPetal = new Color(.94f, .93f, .90f),
            MemorialStem = new Color(.26f, .32f, .20f);
        private Transform _memorialGrave;
        private GUIStyle _memorialStyle;

        /// <summary>The stone and its flower at the Core's place. Private art when installed, plain shapes otherwise; no collider.</summary>
        private void BuildMemorialGrave(Transform scenery)
        {
            float x = TotenhainMemorial.StoneXmm * .001f, z = TotenhainMemorial.StoneZmm * .001f, y = GroundHeight(x, z);
            _memorialGrave = new GameObject("Totenhain_Gedenkgrab").transform;
            _memorialGrave.SetParent(scenery, false);
            _memorialGrave.position = new Vector3(x, y, z);
            if (PassiveArtVisuals.TryBind(_memorialGrave, MemorialArtKey)) return;
            // Development stand-in: a broken slab on a plinth and a single white bloom, where the private art would stand.
            MemorialShape(PrimitiveType.Cube, "Gedenkgrab_Sockel", new Vector3(0f, .09f, 0f), new Vector3(1.2f, .18f, .6f), MemorialStone * .8f);
            MemorialShape(PrimitiveType.Cube, "Gedenkgrab_Stein", new Vector3(-.12f, .72f, 0f), new Vector3(.78f, 1.1f, .2f), MemorialStone)
                .localRotation = Quaternion.Euler(0f, 0f, 4f);
            MemorialShape(PrimitiveType.Cube, "Gedenkgrab_Bruchstueck", new Vector3(.38f, .5f, 0f), new Vector3(.3f, .66f, .2f), MemorialStone)
                .localRotation = Quaternion.Euler(0f, 0f, -12f);
            float fx = (TotenhainMemorial.FlowerXmm - TotenhainMemorial.StoneXmm) * .001f, fz = (TotenhainMemorial.FlowerZmm - TotenhainMemorial.StoneZmm) * .001f;
            MemorialShape(PrimitiveType.Cylinder, "Gedenkgrab_Blume_Stiel", new Vector3(fx, .17f, fz), new Vector3(.025f, .17f, .025f), MemorialStem);
            MemorialShape(PrimitiveType.Sphere, "Gedenkgrab_Blume_Bluete", new Vector3(fx, .38f, fz), new Vector3(.14f, .09f, .14f), MemorialPetal);
        }

        /// <summary>The ground around stone and flower that the Totenhain's stand-in blocks leave free.</summary>
        private static bool MemorialFootprint(long x, long z)
        {
            long dx = x - TotenhainMemorial.StoneXmm, dz = z - TotenhainMemorial.StoneZmm;
            return dx * dx + dz * dz <= 1250L * 1250L;
        }

        private Transform MemorialShape(PrimitiveType primitive, string label, Vector3 local, Vector3 size, Color color)
        {
            var shape = Shape(primitive, label, Vector3.zero, size, color);
            shape.SetParent(_memorialGrave, false);
            shape.localPosition = local;
            return shape;
        }

        private void AddMemorialTarget()
        {
            if (_game.CanReadMemorial && _memorialGrave != null)
                AddWorldTarget(WorldTargetKind.Memorial, 0, TotenhainMemorial.StoneXmm, TotenhainMemorial.StoneZmm, MemorialVerb, 1.25f);
        }

        /// <summary>Opening the panel reads the name for this stay; nothing is saved.</summary>
        private bool OpenMemorial(WorldTarget target)
        {
            if (!_game.TryReadMemorial()) return false;
            target.MemorialPage = 0;
            return true;
        }

        /// <summary>Page 0: the inscription as it is set on the stone. Page 1: her story.</summary>
        private static string MemorialPageText(int page, bool localize = false)
        {
            var text = new System.Text.StringBuilder();
            if (page == 0)
            {
                var lines = TotenhainMemorial.Inscription;
                for (int i = 0; i < lines.Length; i++)
                {
                    // The name and its line stand together, the closing line stands apart.
                    if (i == 2 || i == lines.Length - 1) text.Append('\n');
                    string line = localize ? UiText.Dialogue(lines[i].Text) : lines[i].Text;
                    text.Append(lines[i].Emphasis ? "<i>" + line + "</i>" : line);
                    if (i < lines.Length - 1) text.Append('\n');
                }
                return text.ToString();
            }
            text.Append(localize ? UiText.T(TotenhainMemorial.StoryTitle) : TotenhainMemorial.StoryTitle);
            foreach (string paragraph in TotenhainMemorial.Story) text.Append("\n\n").Append(localize ? UiText.Dialogue(paragraph) : paragraph);
            return text.ToString();
        }

        private static string MemorialSerachText(bool localize = false)
        {
            if (!localize) return string.Join("\n\n", TotenhainMemorial.SerachRemembrance);
            return string.Join("\n\n", System.Array.ConvertAll(TotenhainMemorial.SerachRemembrance, UiText.Dialogue));
        }

        private void AddMemorialAnswers(WorldTarget target)
        {
            if (target.MemorialPage == 0) _worldAnswers.Add((MemorialStoryLabel, () => target.MemorialPage = 1));
            else _worldAnswers.Add((MemorialInscriptionLabel, () => target.MemorialPage = 0));
        }

        /// <summary>At Serach's greeting: the name the wanderer read, once he has met him. His answer is a page only.</summary>
        private void AddSerachMemorialAnswer(WorldTarget target)
        {
            if (_game.CanAskSerachAboutMemorial)
                _worldAnswers.Add((TotenhainMemorial.Name, () => { if (_game.CanAskSerachAboutMemorial) target.SerachMemorial = true; else _worldConversation = null; }));
        }

        /// <summary>The reading panel sets the two emphasised lines of the inscription in italics.</summary>
        private GUIStyle MemorialStyle()
        {
            if (_memorialStyle == null) _memorialStyle = new GUIStyle(_smallStyle) { richText = true };
            return _memorialStyle;
        }
    }
}
