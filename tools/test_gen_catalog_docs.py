"""Self-tests for tools/gen-catalog-docs.py."""
from __future__ import annotations

import importlib.util
import shutil
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
_spec = importlib.util.spec_from_file_location("gen_catalog_docs", ROOT / "tools/gen-catalog-docs.py")
assert _spec is not None and _spec.loader is not None
gen = importlib.util.module_from_spec(_spec)
sys.modules["gen_catalog_docs"] = gen
_spec.loader.exec_module(gen)


class GenCatalogDocsTests(unittest.TestCase):
    def test_all_tunable_timing_keys_parsed(self) -> None:
        timing = gen.parse_tunable_timing(ROOT)
        sections, classes = gen.parse_tunables(ROOT)
        self.assertGreaterEqual(len(sections), 30)
        parsed_keys = {(cls_name, f.name) for cls_name, cls in classes.items() for f in cls.fields}
        missing = sorted(set(timing.keys()) - parsed_keys)
        self.assertEqual(missing, [], f"TunableTiming entries missing from parsed tunables: {missing}")

    def test_balance_multi_declarator_fields_parsed(self) -> None:
        _, classes = gen.parse_tunables(ROOT)
        names = {f.name for f in classes["BalanceTunables"].fields}
        for expected in ("StationFuelTypedMin", "StationFuelTypedMax", "StationFuelUntypedMin", "StationFuelUntypedMax"):
            self.assertIn(expected, names)

    def test_content_completeness_and_regressions(self) -> None:
        timing = gen.parse_tunable_timing(ROOT)
        sections, classes = gen.parse_tunables(ROOT)
        lookup = gen.build_tunables_lookup(sections, classes, timing)

        missions = gen.parse_all_missions(ROOT, lookup)
        stage_missions = [m for m in missions if m.offer_kind == "stage"]
        world_missions = [m for m in missions if m.offer_kind == "world"]
        self.assertEqual(len(stage_missions), 10)
        self.assertEqual(len(world_missions), 4)
        self.assertGreaterEqual(len(missions), 35)
        self.assertIn("rivals", {m.id for m in missions})
        self.assertIn("rivals_return", {m.id for m in missions})

        chains = gen.parse_all_chains(ROOT)
        self.assertEqual(len(chains), 6)
        chains_md = gen.generate_chains_catalog(chains)
        self.assertEqual(chains_md.count("```mermaid"), 6)

        events = gen.parse_all_events(ROOT)
        self.assertGreaterEqual(len(events), 50)
        # Interpolated string in choice label must not confuse initializer parsing (ResearchTrade).
        archive = next(p for p in events if p.id == "research_trade")
        self.assertTrue(
            any("unlocks research" in o.effects for c in archive.choices for o in c.outcomes),
            archive,
        )

    def test_md_cell_preserves_placeholders_and_strips_rich_tags(self) -> None:
        self.assertEqual(gen.md_cell("<b>Hi</b> <player name> | ok"), r"Hi <player name> \| ok")

    def test_check_and_drift_detection(self) -> None:
        self.assertEqual(gen.run(ROOT, check=True), 0)
        with tempfile.TemporaryDirectory() as td:
            tmp = Path(td)
            # Copy only the small set of generated docs + symlink source dirs for a fast drift test.
            for sub in ("src", "mod"):
                (tmp / sub).symlink_to(ROOT / sub)
            docs = ("TUNABLES.md", "TELEMETRY.md", "MISSIONS.md", "WORLDS.md", "CHAINS.md", "EVENTS.md")
            for d in docs:
                shutil.copy2(ROOT / d, tmp / d)

            # Up to date -> 0
            self.assertEqual(gen.run(tmp, check=True), 0)

            # Introduce drift in WORLDS.md -> check fails, regenerate fixes it
            worlds = tmp / "WORLDS.md"
            worlds.write_text(worlds.read_text(encoding="utf-8").replace("Trade Hub", "Stale Hub", 1), encoding="utf-8")
            self.assertEqual(gen.run(tmp, check=True), 1)
            self.assertEqual(gen.run(tmp, check=False), 0)
            self.assertEqual(gen.run(tmp, check=True), 0)
            self.assertEqual(worlds.read_text(encoding="utf-8"), (ROOT / "WORLDS.md").read_text(encoding="utf-8"))

            # Missing marker -> check fails
            worlds.write_text("# Empty\n", encoding="utf-8")
            self.assertEqual(gen.run(tmp, check=True), 1)


if __name__ == "__main__":
    unittest.main()
