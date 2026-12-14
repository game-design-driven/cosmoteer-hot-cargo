import json
import tempfile
import unittest
from pathlib import Path

from tools.reliability import category, report


class ReliabilityTest(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        self.current = self.root / "current"
        self.baseline = self.root / "baseline"

    def write(self, filename, failure=None, seconds=10, folder=None, **metadata):
        path = (folder or self.current) / (filename + ".history.txt")
        path.parent.mkdir(parents=True, exist_ok=True)
        record = {
            "runner": "sim-Linux",
            "suite": path.name,
            "revision": "abc",
            "state": "done",
            "tests": {"mp:trade": {"failure": failure, "seconds": seconds}},
        }
        record.update(metadata)
        path.write_text(json.dumps(record))

    def test_launcher_failure(self):
        self.write("a", "runner error: worker.sh: line 98: File: unbound variable")
        result = report([self.current])
        self.assertIn("incomplete suites 1", result)
        self.assertIn("runner error 1", result)

    def test_local_copy_and_overlapping_roots(self):
        self.write("a", "missing result", None, state="dead")
        self.write(
            "nested/copy", "missing result", None, state="dead", suite="a.history.txt"
        )
        self.write("b", runner="pc")
        self.assertEqual(
            report([self.current, self.root]),
            """## Test reliability

First results 2 · Runs 2
duplicate results excluded 1 · incomplete suites 1

result collection 1

### Failures by test
- **single failure** local `sim-Linux` `mp:trade` · 1/1 failed · 1× `missing result` · `a.history.txt`""",
        )

    def test_ci_retries_and_overlapping_shards(self):
        url = "https://github.com/org/repo/actions/runs/23"
        self.write("23-1-game-tests-1-run-sim-a")
        self.write("other", "FAIL sale", url=url + "/job/72", shard=2, pr=9)
        self.write("23-2-game-tests-1-run-sim-b")
        self.write("retry-only", attempt="2")
        self.write("local-replay", replay_of="sample")
        self.write("later", url=url + "/attempts/3")
        self.write("24-1-game-tests-1-run-sim-c", "FAIL sale", pr="#10")
        result = report([self.current])
        self.assertIn("retry files excluded 4", result)
        self.assertIn(
            "**persistent** CI `sim-Linux` `mp:trade` · 2/2 failed across 2 known PRs · 2× `FAIL sale`",
            result,
        )
        self.assertIn(f"[run 23, PR #9, shard 2]({url}/job/72)", result)
        self.assertIn("/actions/runs/24)", result)

    def test_configuration_and_distinct_prs(self):
        self.write("1-1-job", "script-timeout", seed=0, speed=2, pr=4)
        self.write("2-1-job", "script-timeout", seed="0", speed="2", pr=4)
        self.write("3-1-job", seed=0, speed=2)
        self.write("4-1-job", seed=1, speed=2)
        self.write("5-1-job", seed=0, speed=4)
        result = report([self.current])
        self.assertIn(
            "**flaky candidate** CI `sim-Linux` `mp:trade` speed `2` · 2/4 failed on 1 known PR",
            result,
        )
        self.assertIn("timeout 2", result)

    def test_jitter_group(self):
        self.write("11-1-job", tests={"core": {"failure": "FAIL load", "seconds": 10}}, seed=123, order=["core"])
        self.write("12-1-job", tests={"core": {"failure": None, "seconds": 11}}, seed=124, order=["core"])
        self.assertIn("seed `jitter` · 1/2 failed", report([self.current]))

    def test_categories(self):
        reasons = [
            "worker-crashed",
            "wait for cargo",
            "invalid result",
            "STOPPED trade",
            "no failure detail",
        ]
        self.assertEqual(
            list(map(category, reasons)),
            [
                "startup or crash",
                "timeout",
                "result collection",
                "test failure",
                "other",
            ],
        )

    def test_implicit_baseline_uses_numeric_order_and_completed_passes(self):
        for i, seconds in enumerate([10, 12, 9, 12, 12, 100], 7):
            self.write(f"{i}-1-job", seconds=seconds)
        self.write("13-1-job", "FAIL sale", seconds=1)
        self.write("14-1-job", seconds=None)
        self.write("15-1-job", seconds=1, state="dead")
        self.assertIn("10s → 12s (3 vs 3) +20%", report([self.current]))

    def test_explicit_baseline_excludes_overlap_and_small_changes(self):
        for i in range(3):
            self.write(str(i), folder=self.baseline)
        self.write("2", seconds=20)
        self.assertNotIn("Slower", report([self.current], [self.baseline]))
        self.write("3", folder=self.baseline)
        self.write("4", seconds=20)
        self.assertNotIn("Slower", report([self.current], [self.baseline]))
        self.write("5", seconds=20)
        self.assertIn(
            "10s → 20s (3 vs 3) +100%", report([self.current], [self.baseline])
        )
        self.write("2", seconds=11)
        self.write("4", seconds=11)
        self.assertNotIn("Slower", report([self.current], [self.baseline]))

    def test_invalid_and_empty(self):
        self.assertIn("No usable first results", report([self.root]))
        self.write("bad", seconds=-1)
        (self.root / "partial.history.txt").write_text("{")
        self.write(
            "valid", "FAIL `sale`\n# unexpected", url="https://github.com/x)[bad](x)"
        )
        result = report([self.root])
        self.assertIn("invalid files 2", result)
        self.assertIn("`FAIL 'sale' # unexpected`", result)
        self.assertNotIn("[bad]", result)

    def test_limit(self):
        self.write(
            "many",
            tests={
                str(i): {"failure": "missing result", "seconds": None}
                for i in range(13)
            },
        )
        result = report([self.root])
        self.assertEqual(result.count("**single failure**"), 10)
        self.assertIn("… plus 3 more", result)
