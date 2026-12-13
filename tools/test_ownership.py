"""Use temporary repositories and slot folders only."""

import os
import subprocess
import sys
import tempfile
import time
import unittest
from pathlib import Path


class OwnershipTest(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.folder = Path(temp.name).resolve()
        self.root = self.folder / "main"
        self.other = self.folder / "other tree"
        self.locks = self.folder / "locks"
        self.locks.mkdir()
        self.env = {
            "PATH": os.environ["PATH"],
            "GIT_CONFIG_GLOBAL": os.devnull,
            "GIT_CONFIG_NOSYSTEM": "1",
            "GIT_AUTHOR_NAME": "Fixture",
            "GIT_AUTHOR_EMAIL": "fixture@example.org",
            "GIT_COMMITTER_NAME": "Fixture",
            "GIT_COMMITTER_EMAIL": "fixture@example.org",
            "HOT_CARGO_LOCK_DIR": str(self.locks),
            "HOT_CARGO_SIM_JOBS": "2",
        }
        self.git(self.folder, "init", "-b", "main", "main")
        (self.root / "shared file").write_text("start")
        self.commit(self.root)
        self.git(self.root, "worktree", "add", "-b", "feature", str(self.other))

    def git(self, tree, *args):
        subprocess.run(
            ["git", *args], cwd=tree, env=self.env, check=True, capture_output=True
        )

    def commit(self, tree):
        self.git(tree, "add", ".")
        self.git(tree, "commit", "-m", "fixture")

    def report(self, tree, code=0, strict=True):
        cmd = [sys.executable, str(Path(__file__).with_name("ownership.py").resolve())]
        if strict:
            cmd.append("--fail-on-overlap")
        result = subprocess.run(
            cmd, check=False, cwd=tree, env=self.env, capture_output=True, text=True
        )
        self.assertEqual(result.returncode, code, result.stderr + result.stdout)
        return result.stdout.splitlines()

    def test_bare_container_and_rename(self):
        bare = self.folder / ".bare"
        left = self.folder / "left"
        right = self.folder / "right"
        self.git(self.folder, "clone", "--bare", str(self.root), str(bare))
        self.git(bare, "worktree", "add", str(left), "main")
        self.git(bare, "worktree", "add", str(right), "feature")
        self.git(right, "mv", "shared file", "renamed")
        (left / "shared file").write_text("local")
        (left / "renamed").write_text("local")
        self.assertEqual(
            self.report(left, 1)[:4],
            [
                "2 worktrees against main",
                "* 'renamed' left (local) | right (local)",
                "* 'shared file' left (local) | right (local)",
                "2 overlaps, 2 in this worktree (*)",
            ],
        )

    def test_overlap_and_current_exit(self):
        third = self.folder / "third"
        self.git(self.root, "worktree", "add", "--detach", str(third))
        (self.other / "shared file").write_text("feature")
        self.commit(self.other)
        (third / "shared file").unlink()
        for tree in (third, self.other):
            (tree / "new\nname").write_text("text")
        self.git(third, "add", ".")
        self.assertEqual(
            self.report(self.root)[3], "2 overlaps, 0 in this worktree (*)"
        )
        lines = self.report(self.other, 1)
        self.assertEqual(
            lines[1:4],
            [
                "* 'new\\nname' other tree (local) | third (local)",
                "* 'shared file' other tree (committed) | third (local)",
                "2 overlaps, 2 in this worktree (*)",
            ],
        )
        self.assertEqual(self.report(third, strict=False), lines)

    def test_remote_merge_then_later_edit(self):
        (self.other / "shared file").write_text("new")
        self.commit(self.other)
        self.git(self.root, "update-ref", "refs/remotes/origin/main", "feature")
        (self.root / "shared file").write_text("local")
        self.assertEqual(
            self.report(self.root)[1], "0 overlaps, 0 in this worktree (*)"
        )
        (self.other / "shared file").write_text("again")
        self.assertIn("other tree (local)", self.report(self.root, 1)[1])

    def test_identical_content_and_unrelated_upstream_change(self):
        for tree in (self.root, self.other):
            (tree / "shared file").write_text("same")
            (tree / tree.name).write_text("unique")
            self.commit(tree)
        (self.root / "shared file").unlink()
        (self.root / "main").write_text("edited")
        self.assertEqual(
            self.report(self.root)[1], "0 overlaps, 0 in this worktree (*)"
        )

    def test_slot_limits_and_liveness(self):
        state = self.folder / ".state"
        state.mkdir()
        (state / "slots.env").write_text(
            "HOT_CARGO_SIM_JOBS=0\nHOT_CARGO_SLOTS=8\nHOT_CARGO_SLOTS_WHILE_PLAYING=5\n"
            "HOT_CARGO_INTEGRATOR_RESERVE=1\nHOT_CARGO_SLOTS_PER_AGENT=2\n"
        )
        (state / "player-hold").touch()
        cache = self.locks / "hot_cargo_player_playing"
        cache.write_text("yes")
        now = int(time.time())
        for name in ("1", "2", "3", "4", "pair", "6"):
            lock = self.locks / f"hot_cargo_slot_{name}.lock"
            lock.mkdir()
            if name == "1":
                (lock / "owner").write_text(str(self.other))
                (lock / "pid").write_text(str(os.getpid()))
            elif name in ("2", "3"):
                (lock / "pid").write_text("2147483647")
                (lock / "suite").write_text("fixture")
                (lock / "until").write_text(str(now + (300 if name == "2" else -1)))
            elif name == "4":
                os.utime(lock, (1, 1))
            else:
                (lock / "pid").write_text(
                    "2147483647" if name == "6" else str(os.getpid())
                )
        sim = self.locks / "hot_cargo_sim_slot_1.lock"
        sim.mkdir()
        lines = self.report(self.other)
        self.assertTrue(
            lines[2].startswith("PC 2/8 held, free here 1, player yes, hold yes,"),
            lines,
        )
        self.assertEqual(
            lines[3:],
            [
                "Sim 1/0 held",
                f"  t1 other tree (pid {os.getpid()})",
                "  t2 ? (suite fixture)",
                "  sim1 ? (pending)",
            ],
        )
        os.utime(cache, (1, 1))
        self.assertIn(
            "free here 3 playing / 6 idle, player unknown", self.report(self.root)[2]
        )
        self.assertEqual(len(list(self.locks.glob("*.lock"))), 7)


if __name__ == "__main__":
    unittest.main()
