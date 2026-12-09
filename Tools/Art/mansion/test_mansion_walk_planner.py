"""Regression tests for mansion_walk_planner.py on a small synthetic layout (no bake needed).
Run: python -m unittest test_mansion_walk_planner (from Tools/Art/mansion)."""
import json, os, sys, tempfile, unittest
from pathlib import Path

HERE = Path(__file__).resolve().parent
_layout = Path(tempfile.mkdtemp()) / "layout.json"
_layout.write_text(json.dumps({"x0": -4.0, "z0": -14.0, "columns": 280, "rows": 240, "classes": ["." * 280] * 240}))
os.environ["LAYOUT"] = str(_layout)
sys.path.insert(0, str(HERE))
import mansion_walk_planner as planner  # noqa: E402


class PlannerTests(unittest.TestCase):
    def test_kitchen_wall_east_of_the_wing_opening_stays_solid_as_in_core(self):
        # Core (ResourceLandExpedition.WestWingRoom): the annex opening east of local X 0 starts at Z 34000.
        self.assertFalse(planner.west(200, 33200))
        self.assertTrue(planner.west(-200, 33200))
        self.assertTrue(planner.west(200, 34200))

    def test_a_goal_that_no_clear_line_reaches_is_not_returned(self):
        start = planner.World(20125, 20125); goal = planner.World(20200, 20200)  # one search cell
        original = planner.valid
        planner.valid = lambda x, z, mansion: (x, z) != goal and original(x, z, mansion)
        try:
            self.assertIsNone(planner.plan(start, goal))
        finally:
            planner.valid = original

    def test_a_clear_direct_leg_still_plans(self):
        start = planner.World(20125, 20125); goal = planner.World(22125, 20125)
        self.assertEqual([start, goal], planner.plan(start, goal))


if __name__ == "__main__":
    unittest.main()
