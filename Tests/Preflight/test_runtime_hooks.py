"""Static runtime-wiring checks for ArenaRuntime partial presentations, NOT Unity runtime tests."""
import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
RUNTIME = ROOT / "Assets/Scripts/Runtime"


def _sources():
    return {p: p.read_text(encoding="utf-8") for p in sorted(RUNTIME.glob("*.cs"))}


def _method_body(text, signature):
    start = text.index(signature)
    depth, i = 0, text.index("{", start)
    for j in range(i, len(text)):
        depth += {"{": 1, "}": -1}.get(text[j], 0)
        if depth == 0:
            return text[i:j + 1]
    raise AssertionError("unterminated " + signature)


class RuntimeHookTests(unittest.TestCase):
    def test_entry_art_build_includes_the_optional_armour_builders(self):
        path = ROOT / "Assets/Editor/EntryWorldArtBuilder.cs"
        body = _method_body(path.read_text(encoding="utf-8"), "public static void Build()")
        self.assertIn("NachtvesperBuilder.TryBuild();", body)
        self.assertIn("HunterCantorBuilder.TryBuild();", body)

    def test_every_region_input_poll_runs_in_poll_inputs(self):
        sources = _sources()
        body = _method_body(sources[RUNTIME / "ArenaRuntime.cs"], "private void PollInputs()")
        polls = {m for t in sources.values() for m in re.findall(r"private bool (Poll\w+Input)\(ArenaHudLayout", t)}
        self.assertTrue(polls)
        self.assertEqual([], sorted(p for p in polls if p + "(layout)" not in body),
                         "region input defined but never polled: sneak/actions unreachable in play")

    def test_every_region_hud_draws_in_on_gui(self):
        sources = _sources()
        body = _method_body(sources[RUNTIME / "ArenaRuntime.cs"], "private void OnGUI()")
        huds = {m for t in sources.values() for m in re.findall(r"private void (Draw\w+Hud)\(ArenaHudLayout", t)}
        self.assertTrue(huds)
        self.assertEqual([], sorted(h for h in huds if h + "(layout)" not in body),
                         "region HUD defined but never drawn")

    def test_gather_hud_precedes_resource_land_return_and_keeps_context_priority(self):
        sources = _sources()
        on_gui = _method_body(sources[RUNTIME / "ArenaRuntime.cs"], "private void OnGUI()")
        self.assertLess(on_gui.index("if (ResourceLandShowsGatherHud) DrawWildwoodGatherHud(layout);"),
                        on_gui.index("if (DrawResourceLandHud(layout)) return;"))
        gather = sources[RUNTIME / "WildwoodGatheringPresentation.cs"]
        self.assertIn("!CanTalkToMansionTraveler", gather)
        self.assertIn("!CanPickUpMansionBowl", gather)
        self.assertIn("MansionCurseAction() is null", gather)
        button = _method_body(gather, "private void DrawWildwoodGatherHud(ArenaHudLayout layout)")
        self.assertIn("GUI.Button(layout.ContextActionRect", button)

    def test_visible_action_buttons_keep_camera_gestures_off(self):
        sources = _sources()
        body = _method_body(sources[RUNTIME / "ArenaRuntime.cs"], "private void PollInputs()")
        calls = len(re.findall(r"BlocksCameraGesture\(", body))
        self.assertGreaterEqual(calls, 3)
        self.assertEqual(calls, len(re.findall(r"BlocksActionHudCameraGesture\(layout,", body)),
                         "a camera gesture path ignores the lantern and gather buttons")
        lantern = _method_body(sources[RUNTIME / "LanternUpgradePresentation.cs"],
                               "private bool BlocksActionHudCameraGesture(ArenaHudLayout layout, Vector2 point)")
        for rect in ("ResourceLandShowsGatherHud", "layout.ContextActionRect", "LanternRecipeRect(layout, slot, count)",
                     "LanternRestRect(layout)", "LanternUpgradeRect(layout)"):
            self.assertIn(rect, lantern)


if __name__ == "__main__":
    unittest.main()
