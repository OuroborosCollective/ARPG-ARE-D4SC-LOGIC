"""Summarize matched true victories separately from outcomes of a different kind."""
import csv
import sys
from collections import Counter, defaultdict


def compare(rows, axis, alternatives):
    controls = ["weapon", "level", "encounter", "policy", "world_seed", "roll"]
    controls.remove(axis)
    groups = defaultdict(dict)
    for row in rows:
        group = groups[tuple(row[key] for key in controls)]
        value = row[axis]
        if value in group:
            raise ValueError(f"duplicate {axis} value {value}")
        group[value] = row

    counts = Counter()
    for key, group in groups.items():
        if set(group) != set(alternatives):
            raise ValueError(f"incomplete {axis} pair {key}")
        a, b = (group[value] for value in alternatives)
        columns = ("power_bp", "haste_bp", "ward_bp", "siphon_bp")
        first, second = ([int(row[column]) for column in columns] for row in (a, b))
        if a["rarity"] != b["rarity"] or a["upgrade_points"] != b["upgrade_points"]:
            raise ValueError(f"unmatched equipment {key}")
        if axis == "world_seed":
            if a["receipt_hash"] != b["receipt_hash"] or first != second:
                raise ValueError(f"changed equipment between world seeds {key}")
        elif (a["receipt_hash"] == b["receipt_hash"] or first == second or
              [v > 0 for v in first] != [v > 0 for v in second]):
            raise ValueError(f"unmatched affix sets {key}")
        counts["pairs"] += 1
        counts["outcome_changed"] += a["outcome"] != b["outcome"]
        if a["outcome"] == b["outcome"] == "win":
            ticks_a, ticks_b = int(a["ticks"]), int(b["ticks"])
            metric = "same_ttk" if ticks_a == ticks_b else "shorter_ttk" if ticks_b < ticks_a else "longer_ttk"
            counts[metric] += 1
        elif a["outcome"] == b["outcome"]:
            counts["same_nonwin"] += 1
    return counts


if __name__ == "__main__":
    with open(sys.argv[1], newline="", encoding="utf-8") as source:
        rows = list(csv.DictReader(source))
    for axis, alternatives in [("world_seed", ("123", "98765")), ("roll", ("reference", "alternate"))]:
        print(axis, dict(sorted(compare(rows, axis, alternatives).items())))
