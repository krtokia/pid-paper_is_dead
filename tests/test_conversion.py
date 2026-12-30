"""Offline boundary and no-clobber checks on a synthetic PS stream."""
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from receiver.convert import prepare, convert

SAMPLE = (b"%!PS-Adobe-3.0\r\n%%Title: Private\r\n%%For: tester\r\n"
          b"%%Creator: Example\r\n%%EndComments\r\n%%Page: 1 1\r\n"
          b"showpage\r\n%%Pages: 1\r\n%%EOF\r\n\x04")


class PrintTests(unittest.TestCase):
    def test_header(self):
        data, count = prepare(SAMPLE)
        self.assertEqual(count, 1)
        for word in (b"Private", b"tester", b"Example"):
            self.assertNotIn(word, data)

    def test_reject_broken_jobs(self):
        for data in (b"unknown", SAMPLE[:-1], SAMPLE + SAMPLE,
                     SAMPLE.replace(b"%%Pages: 1", b"%%Pages: 2"),
                     SAMPLE.replace(b"%%Page: 1", b"%%NotPage: 1")):
            with self.assertRaises(ValueError):
                prepare(data)

    def test_no_replace(self):
        with TemporaryDirectory() as folder:
            src = Path(folder) / "sample.ps"
            out = Path(folder) / "output.pdf"
            src.write_bytes(SAMPLE)
            self.assertEqual(convert(src, out), 1)
            self.assertTrue(out.read_bytes().startswith(b"%PDF"))
            with self.assertRaises(FileExistsError):
                convert(src, out)
