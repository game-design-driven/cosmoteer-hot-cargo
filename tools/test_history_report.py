import io
import json
import shutil
import tempfile
import unittest
from contextlib import redirect_stdout
from pathlib import Path

from tools import test_history


class HistoryTest(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        (self.root / "revision.txt").write_text("abc-dirty\n")

    def record(self, runner, suite, summary, *tests):
        (self.root / "summary.txt").write_text(summary)
        path = self.root / (suite + ".history.txt")
        test_history.record(self.root, runner, tests, path)
        return json.loads(path.read_text())

    def report(self):
        out = io.StringIO()
        with redirect_stdout(out):
            test_history.report([self.root])
        return out.getvalue().splitlines()

    def test_pc(self):
        (self.root / "ended").write_text("dead\n")
        (self.root / "a.out").write_bytes(b"== timing a wait=80 total=90\n\xff ERROR late\n== AUTOTEST FAILED a: script-timeout\n")
        data = self.record("pc", "suite", "FAIL a\nPASS b\nPASS b\n", "a", "b", "c")
        self.assertEqual(data["revision"], "abc-dirty")
        self.assertEqual(data["tests"], {
            "a": {"seconds": 10, "failure": "script-timeout"},
            "b": {"seconds": None, "failure": "duplicate results"},
            "c": {"seconds": None, "failure": "missing result"},
        })
        self.assertIn("suite.history.txt ended as dead", self.report())
        self.assertIn("pc a 1/1 - - 1x script-timeout", self.report())

    def test_incomplete_results_exclude_every_timing(self):
        (self.root / "a.out").write_text("== timing a total=99\n")
        self.record("sim-Linux", "suite", "PASS a\n", "a", "b")
        self.assertEqual(self.report()[1:], [
            "sim-Linux a 0/1 - - ",
            "sim-Linux b 1/1 - - 1x missing result",
        ])

    def test_zero_attempt_worker_invalidates_suite_timings(self):
        (self.root / "ended").write_text("done\n")
        (self.root / "a.out").write_text("== timing a total=99\n")
        (self.root / "b.out").write_text("== AUTOTEST FAILED b: it did not run (worker-crashed; slots t1)\n")
        self.record("pc", "suite", "PASS a\nFAIL b\n", "a", "b")
        self.assertEqual(self.report()[1:], ["pc a 0/1 - - ", "pc b 1/1 - - 1x worker-crashed"])

    def test_shell_error_preserves_path_and_excludes_timings(self):
        (self.root / "a.out").write_text("== timing a total=99\n")
        (self.root / "mp:x.out").write_text(
            "/runner/scripts/worker.sh: line 98: /tmp/lock: missing\n== result: FAIL\n"
        )
        self.record("sim-Linux", "suite", "PASS a\nFAIL mp:x\n", "a", "mp:x")
        self.assertEqual(self.report()[1:], [
            "sim-Linux a 0/1 - - ",
            "sim-Linux mp:x 1/1 - - 1x runner error: worker.sh: line 98: /tmp/lock: missing",
        ])

    def test_worker_without_verdict(self):
        self.assertEqual(
            test_history.failure(["launcher stopped", "== runner error: no verdict"]),
            "runner error: no verdict",
        )

    def test_sim_artifacts(self):
        for i in range(1, 4):
            (self.root / "mp:x.out").write_text(f"== timing mp-x (sim) total={i}\nFAIL sale: tick {i}\n")
            self.record("sim-Linux", str(i), ("PASS" if i == 1 else "FAIL") + " mp:x\n", "mp:x")
        shutil.copy(self.root / "2.history.txt", self.root / "copy.history.txt")
        self.assertEqual(self.report()[1:], ["sim-Linux mp:x 2/3 2 3 2x FAIL sale"])

    def test_first_results(self):
        self.record("sim-Linux", "22-1-shard", "FAIL a\n", "a")
        self.record("sim-Linux", "22-2-shard", "PASS a\n", "a")
        (self.root / "inputs.txt").write_text(json.dumps({"replay_of": "22-1-shard"}))
        self.record("sim-Linux", "manual", "PASS a\n", "a")
        self.assertEqual(self.report()[1:], ["sim-Linux a 1/1 - - 1x no failure detail"])

    def test_worker_failures(self):
        prefix = "== AUTOTEST FAILED mp:name: "
        self.assertEqual(test_history.failure([prefix + "it did not run (worker-crashed; slots t1)"]), "worker-crashed")
        self.assertEqual(test_history.failure([prefix + "invalid result (2 attempts, t1 for 2 players)"]), "invalid result")
        self.assertEqual(test_history.failure([prefix + "no result on the PC (suite dead)"]), "missing result")

    def test_timeouts(self):
        self.assertEqual(test_history.failure(["== timeout after 120 s"]), "== timeout after 120 s")
        self.assertEqual(test_history.failure(["STOPPED trade", "== result: FAIL: startup-timeout"]), "startup-timeout")
        self.assertEqual(test_history.failure(["timed out waiting for cargo; actual 0"]), "wait for cargo")
