import json
import tempfile
import unittest
from contextlib import redirect_stdout
from io import BytesIO, StringIO
from pathlib import Path
from unittest.mock import patch
from zipfile import ZipFile

from tools import ci_history, test_history


class HistoryInputs(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.folder = Path(tmp.name)

    def test_inputs_and_replay(self):
        with patch.dict(
            "os.environ", {"SIM_JITTER": "321", "HOT_CARGO_TEST_SPEED": "2"}, clear=True
        ):
            test_history.capture(self.folder, "500", ["core", "mp:coop-core"])
        data = json.loads((self.folder / "inputs.txt").read_text())
        data.update(revision="abc", runner="pc", tests=dict.fromkeys(data["order"]), suite="sample")
        self.assertIn("tests/autotest-mp/client.txt", data["inputs"])
        with (
            patch("subprocess.check_output", side_effect=["abc", b"", "abc", b""]),
            patch("subprocess.call") as run,
        ):
            out = StringIO()
            with redirect_stdout(out):
                test_history.replay(data, False)
            run.assert_not_called()
            self.assertIn("SIM_JITTER=321", out.getvalue())
            self.assertIn(
                "scripts/autotest-all.sh 500 core mp:coop-core", out.getvalue()
            )
            run.return_value = 0
            with redirect_stdout(out), self.assertRaises(SystemExit) as result:
                test_history.replay(data, True)
            self.assertEqual(result.exception.code, 0)
            self.assertEqual(run.call_args.args[0], ["scripts/autotest-all.sh", "500", "core", "mp:coop-core"])
            self.assertEqual(run.call_args.kwargs["env"]["HOT_CARGO_REPLAY"], "sample")
            run.reset_mock()
            with (
                patch("subprocess.check_output", side_effect=["abc", b"?? new.txt"]),
                self.assertRaisesRegex(SystemExit, "clean revision"),
            ):
                test_history.replay(data, True)
            run.assert_not_called()
        data["inputs"]["tests/autotest/core.txt"] = "changed"
        with self.assertRaisesRegex(SystemExit, "matching tracked scripts"):
            test_history.replay(data, True)

    def test_evidence(self):
        self.assertEqual(
            test_history.failure(["FAIL collect", "   desync in game 1"]), "desync"
        )
        self.assertEqual(
            test_history.failure([" ERROR invariant mission_marker: id=xyz"]),
            "invariant mission_marker",
        )
        self.assertIsNone(test_history.inputs(["../external"]))
        self.assertIsNone(test_history.inputs(["mp:elsewhere/custom.txt"]))

    def test_artifacts(self):
        item = {
            "id": 7,
            "expired": False,
            "name": "test-history-1-2",
            "size_in_bytes": 500,
            "workflow_run": {"id": 17},
        }
        listing = json.dumps(
            {
                "artifacts": [
                    dict(item, expired=True),
                    dict(item, name="test-history-2-1"),
                    item,
                ]
            }
        )
        for run in (17, 28):
            stream = BytesIO()
            with ZipFile(stream, "w") as archive:
                archive.writestr(
                    "../example.history.txt", json.dumps({"suite": f"{run}-1-sample"})
                )
            with patch.object(
                ci_history, "fetch", side_effect=[listing, stream.getvalue()]
            ) as fetch:
                if run == 17:
                    ci_history.collect(self.folder)
                    self.assertEqual(
                        [f.name for f in self.folder.iterdir()], ["7.history.txt"]
                    )
                else:
                    with self.assertRaises(ValueError):
                        ci_history.collect(self.folder)
                self.assertEqual(fetch.call_count, 2)
