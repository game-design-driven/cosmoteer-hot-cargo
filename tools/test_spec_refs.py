"""Self-tests for tools/spec_refs.py."""
from __future__ import annotations

import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import spec_refs


class SpecRefsTests(unittest.TestCase):
    def _make_repo(self, files: dict[str, str]) -> tuple[tempfile.TemporaryDirectory[str], Path, list[Path]]:
        tmp = tempfile.TemporaryDirectory()
        root = Path(tmp.name)
        rels: list[Path] = []
        for rel_str, content in files.items():
            p = root / rel_str
            p.parent.mkdir(parents=True, exist_ok=True)
            p.write_text(content, encoding="utf-8")
            rels.append(Path(rel_str))
        return tmp, root, rels

    def test_valid_legacy_and_prefixed(self) -> None:
        tmp, root, rels = self._make_repo(
            {
                "spec/05-run.md": "## 5. Run\n\n1. Legacy one.\n2. Legacy two.\n- S5-1. Prefixed bullet.\nS5-2. Prefixed plain.\n",
                "spec/77-content.md": "## 77. Content\n\n2610. Legacy content.\n- S77-1. First new.\n- S77-2. Second new.\n",
                "src/Code.cs": "// spec 1, 2, 5, 2610, S5-1, S5-2, requirements S77-1 to S77-2, req. 1 to 2\n",
            }
        )
        self.addCleanup(tmp.cleanup)
        problems, n_leg, n_pref = spec_refs.collect_problems(root, rels, frozenset({1, 2, 2610}))
        self.assertEqual(problems, [])
        self.assertEqual(n_leg, 3)
        self.assertEqual(n_pref, 4)

    def test_rejects_duplicate_section_number(self) -> None:
        tmp, root, rels = self._make_repo(
            {
                "spec/05-a.md": "## 5. A\n",
                "spec/5-b.md": "## 5. B\n",
            }
        )
        self.addCleanup(tmp.cleanup)
        problems, _, _ = spec_refs.collect_problems(root, rels, frozenset())
        self.assertTrue(any("share section number 5" in p for p in problems), problems)

    def test_rejects_duplicate_legacy_and_prefixed(self) -> None:
        tmp, root, rels = self._make_repo(
            {
                "spec/05-a.md": "1. One.\n- S5-1. First.\n- S5-1. Dup.\n",
                "spec/06-b.md": "1. Dup across file.\n",
            }
        )
        self.addCleanup(tmp.cleanup)
        problems, _, _ = spec_refs.collect_problems(root, rels, frozenset({1}))
        self.assertTrue(any("requirement 1 is defined twice" in p for p in problems), problems)
        self.assertTrue(any("requirement S5-1 is defined twice" in p for p in problems), problems)

    def test_rejects_new_plain_numeric_id(self) -> None:
        tmp, root, rels = self._make_repo(
            {
                "spec/77-content.md": "2610. Existing.\n2611. New plain in gap.\n2710. New plain above max.\n- S77-1. Existing prefixed.\n",
            }
        )
        self.addCleanup(tmp.cleanup)
        problems, _, _ = spec_refs.collect_problems(root, rels, frozenset({2610}))
        self.assertEqual(len(problems), 2, problems)
        self.assertTrue(all("plain numbers are frozen" in p and "S77-2" in p for p in problems), problems)

    def test_rejects_wrong_file_prefix_and_bad_format(self) -> None:
        tmp, root, rels = self._make_repo(
            {
                "spec/05-run.md": "- S05-1. Leading zero sec.\n- S5-01. Leading zero num.\n- S5-0. Zero num.\n- s5-2. Lowercase.\n- S77-1. Wrong file.\n",
            }
        )
        self.addCleanup(tmp.cleanup)
        problems, _, _ = spec_refs.collect_problems(root, rels, frozenset())
        self.assertEqual(len(problems), 5, problems)
        self.assertTrue(any("S5-1" in p for p in problems), problems)
        self.assertTrue(any("must start at 1" in p for p in problems), problems)
        self.assertTrue(any("section 5" in p and "S5-" in p for p in problems), problems)

    def test_rejects_missing_and_renumbered_references(self) -> None:
        tmp, root, rels = self._make_repo(
            {
                "spec/77-content.md": "2610. One.\n- S77-1. Prefixed.\n",
                "spec/renumbered.txt": "1110 2610\n",
                "src/Code.cs": "// spec 9999\n// spec S77-9\n// spec 1110\n// spec s77-1\n",
            }
        )
        self.addCleanup(tmp.cleanup)
        problems, _, _ = spec_refs.collect_problems(root, rels, frozenset({2610}))
        self.assertEqual(len(problems), 4, problems)
        self.assertTrue(any("9999, which does not exist" in p for p in problems), problems)
        self.assertTrue(any("S77-9, which does not exist" in p for p in problems), problems)
        self.assertTrue(any("1110 was renumbered to 2610" in p for p in problems), problems)
        self.assertTrue(any("non-canonical requirement ID s77-1" in p for p in problems), problems)

    def test_ranges_valid_and_invalid(self) -> None:
        tmp, root, rels = self._make_repo(
            {
                "spec/51-pursuit.md": "900. A.\n905. B.\n- S51-1. P1.\n- S51-2. P2.\n",
                "spec/52-other.md": "950. C.\n- S52-1. Q1.\n",
                "src/Ok.cs": "// spec 900 to 905, spec 900 to 920, spec S51-1 to S51-2\n",
                "src/Bad.cs": (
                    "// spec 900 to 960\n"
                    "// spec 900 to 940\n"
                    "// spec 900 to S51-1\n"
                    "// spec S51-1 to S52-1\n"
                    "// spec S51-2 to S51-1\n"
                    "// spec S51-1 to S51-9\n"
                ),
            }
        )
        self.addCleanup(tmp.cleanup)
        problems, _, _ = spec_refs.collect_problems(root, rels, frozenset({900, 905, 950}))
        self.assertEqual(len(problems), 6, problems)
        self.assertTrue(all("src/Bad.cs" in p for p in problems), problems)

    def test_renumber_updates_definitions_and_references(self) -> None:
        tmp, root, rels = self._make_repo(
            {
                "spec/77-content.md": "2610. Old.\n- S77-1. Pref1.\n- S77-2. Pref2.\n",
                "src/Code.cs": "// spec 2610 and requirements S77-1 to S77-2\n",
                "map.txt": "2610 S77-10\nS77-1 S77-5\nS77-2 S77-6\n",
            }
        )
        self.addCleanup(tmp.cleanup)
        rc = spec_refs.renumber(str(root / "map.txt"), root, rels[:2])
        self.assertEqual(rc, 0)
        self.assertEqual(
            (root / "spec/77-content.md").read_text(encoding="utf-8"),
            "S77-10. Old.\n- S77-5. Pref1.\n- S77-6. Pref2.\n",
        )
        self.assertEqual(
            (root / "src/Code.cs").read_text(encoding="utf-8"),
            "// spec S77-10 and requirements S77-5 to S77-6\n",
        )
        problems, _, _ = spec_refs.collect_problems(root, rels[:2], frozenset())
        self.assertEqual(problems, [])


if __name__ == "__main__":
    unittest.main()
