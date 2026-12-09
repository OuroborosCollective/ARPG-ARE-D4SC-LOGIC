"""Regression test for the kitchen-door opening of mansion_layout_bake.py. Run: python3 test_mansion_layout_bake.py"""
import sys, unittest
from pathlib import Path
import numpy as np
sys.path.insert(0, str(Path(__file__).resolve().parent))
import mansion_layout_bake as bake  # noqa: E402


class OpeningTests(unittest.TestCase):
    zc = np.arange(34.125, 39.2, 0.25)

    def test_one_clear_run_gives_its_edges(self):
        opening = (self.zc > 35.0) & (self.zc < 38.25)
        self.assertEqual((35.0, 38.25), tuple(round(v, 3) for v in bake.single_opening(self.zc, opening)))

    def test_two_runs_with_a_wall_between_are_refused(self):
        opening = ((self.zc > 34.5) & (self.zc < 35.5)) | ((self.zc > 37.0) & (self.zc < 38.5))
        with self.assertRaises(ValueError):
            bake.single_opening(self.zc, opening)

    def test_no_clear_row_is_refused(self):
        with self.assertRaises(ValueError):
            bake.single_opening(self.zc, np.zeros_like(self.zc, bool))


if __name__ == "__main__":
    unittest.main()
