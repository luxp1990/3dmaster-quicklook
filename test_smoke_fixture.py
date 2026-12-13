"""Portable tests for the native smoke harness's fixture and reply reader."""

from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

from smoke_test import PipeLines, TEST_MODEL, verify_test_model


class TestSmokeFixture(unittest.TestCase):
    def test_checked_in_model(self):
        self.assertTrue(verify_test_model(TEST_MODEL))

    def test_missing_or_truncated_model(self):
        with TemporaryDirectory() as tmp:
            model = Path(tmp) / "sample.stl"
            self.assertFalse(verify_test_model(model))
            model.write_bytes(TEST_MODEL.read_bytes()[:-1])
            self.assertFalse(verify_test_model(model))

    def test_split_and_coalesced_pipe_replies(self):
        chunks = iter([b"PON", b"G\nCLEARED\n"])
        replies = PipeLines(lambda: next(chunks))
        self.assertEqual(replies.read_line(1), "PONG")
        self.assertEqual(replies.read_line(1), "CLEARED")

    def test_no_reply_times_out(self):
        with self.assertRaises(TimeoutError):
            PipeLines(lambda: b"").read_line(0)


if __name__ == "__main__":
    unittest.main()
