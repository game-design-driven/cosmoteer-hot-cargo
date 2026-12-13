"""Run with uv run tools/test_audit_checks.py."""

import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

if __package__:
    from . import test_audit
else:
    import test_audit


# The synthetic catalog below is separate from the repository's requirement numbers.
SPEC = "spec"


class AuditChecks(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name)
        self.spec = self.root / "spec/07-demo.md"
        self.single = self.root / "tests/autotest/demo.txt"
        self.host = self.root / "tests/autotest-mp/demo.txt"
        for path in (self.spec, self.single, self.host):
            path.parent.mkdir(parents=True)
        self.spec.write_text(
            "7. Old\n110. A\n112. B\n113. C\n- S7-1. New\nS7-3. Newer\n"
        )
        self.single.write_text("newgame\nexpectpage intro shown # Spec 7\nquit\n")
        self.host.write_text(
            f"# {SPEC} 110\nmpstart 2\nstep demo.one\n@2p on 1 expect tech == 4\nend\n"
        )
        self.host.with_name("client.txt").write_text(f"# {SPEC} 113\nfollow\n")

    def cli(self, status):
        result = subprocess.run(
            [sys.executable, str(Path(test_audit.__file__).resolve()), "--json"],
            cwd=self.root,
            check=False,
            capture_output=True,
            text=True,
        )
        self.assertEqual(result.returncode, status, result.stderr)
        return json.loads(result.stdout)

    def test_header_and_section_are_not_case_citations(self):
        data = self.cli(0)
        self.assertEqual(data["gaps"], ["7", "110", "112", "113", "S7-1", "S7-3"])
        self.assertEqual(data["scripts"], {"autotest": 1, "autotest-mp": 1})
        self.assertEqual(
            data["requirements"]["110"]["references"][0]["scope"], "session"
        )
        self.assertEqual(data["requirements"]["113"]["references"], [])
        self.assertEqual(
            data["cases"][-1]["checks"], [[4, "@2p on 1 expect tech == 4"]]
        )
        self.assertEqual(len(data["uncited_cases"]), 2)

    def test_lists_ranges_and_step_scope(self):
        self.single.write_text("# Requirements " "7, 110-112 and 113. Issue #99\n")
        self.host.write_text(
            f"step a.one\n# {SPEC} S7-1 to S7-3\nstep a.two\n# {SPEC} 112\n"
        )
        data = test_audit.audit(self.root)
        self.assertEqual(data["warnings"], [])
        self.assertEqual(data["gaps"], [])
        refs = data["requirements"]["S7-3"]["references"]
        self.assertEqual(
            refs,
            [
                {
                    "case": "tests/autotest-mp/demo.txt#a.one",
                    "site": "tests/autotest-mp/demo.txt:2",
                    "scope": "case",
                    "citation": f"{SPEC} S7-1 to S7-3",
                }
            ],
        )
        self.assertEqual(len(data["requirements"]["112"]["references"]), 2)
        self.assertNotIn("111", data["requirements"])

    def test_reset_clears_fields_but_keeps_save(self):
        self.host.write_text(
            "step a.one\nsave slot\nexpect tech == 4\nstep a.two\nmprestart\n"
            "load slot\nexpect tech == 4\nend\n"
        )
        risks = test_audit.audit(self.root)["risks"]
        self.assertEqual([r["reason"] for r in risks], ["loads an earlier step's save"])
        self.assertEqual(
            (risks[0]["before"]["line"], risks[0]["after"]["line"]), (2, 6)
        )

    def test_review_only_with_evidence(self):
        self.host.write_text(
            "step a.one\non 1 waitfor tech == 4 30\nstep a.two\nmp_sync\n"
            f"@3p mp tech drop 3\nexpect tech == 0 # {SPEC} 110–115\nend\n"
        )
        data = self.cli(0)
        boundary, field = data["risks"]
        self.assertEqual(boundary["after"]["line"], 5)
        self.assertEqual(field["before"]["command"], "on 1 waitfor tech == 4 30")
        self.assertEqual(field["after"]["line"], 6)
        self.assertEqual(len(data["warnings"]), 1)

    def test_duplicate_ids_and_empty_inputs_fail(self):
        self.host.write_text("step a.one\nstep a.one\n")
        self.spec.write_text("S7-1. One\n- S7-1. Two\n")
        self.assertEqual(len(self.cli(1)["errors"]), 2)
        self.single.unlink()
        self.host.unlink()
        self.spec.unlink()
        self.assertEqual(len(self.cli(1)["errors"]), 3)


if __name__ == "__main__":
    unittest.main()
