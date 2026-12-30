"""Convert a single completed PID-2350 Windows PostScript spool capture."""
import os
from pathlib import Path
import re
import subprocess
import sys
import tempfile


def prepare(data):
    if not data.startswith(b"%!PS-Adobe-3.0\r\n"):
        raise ValueError("not a supported PostScript job")
    if (not data.endswith(b"%%EOF\r\n\x04") or data.count(b"%%EOF\r\n\x04") != 1
            or data.count(b"%!PS-Adobe-3.0\r\n") != 1):
        raise ValueError("incomplete or multiple jobs")
    header, separator, body = data.partition(b"%%EndComments")
    if not separator or len(header) > 65536:
        raise ValueError("invalid PostScript header")
    counts = re.findall(rb"(?m)^%%Pages: (\d+)\r?$", data)
    pages = len(re.findall(rb"(?m)^%%Page: ", data))
    if not pages or not counts or any(int(n) != pages for n in counts):
        raise ValueError("missing or mismatched page count")
    # Strip only DSC metadata in the header, never transform page payloads.
    header = re.sub(rb"(?m)^%%(?:For|Title|Creator):[^\n]*\n", b"", header)
    return header + separator + body[:-1], pages


def convert(source, dest):
    if dest.exists():
        raise FileExistsError("destination exists")
    data, pages = prepare(source.read_bytes())
    with tempfile.TemporaryDirectory(dir=dest.parent) as work:
        tmp = Path(work) / "document.pdf"
        subprocess.run(["gswin64c", "-q", "-dSAFER", "-dBATCH", "-dNOPAUSE",
                        "-sDEVICE=pdfwrite", "-sOutputFile=" + str(tmp), "-f", "-"],
                       input=data, cwd=work, stdout=subprocess.DEVNULL,
                       stderr=subprocess.DEVNULL, timeout=120, check=True)
        subprocess.run(["qpdf", "--check", tmp], check=True, timeout=30,
                       stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        if int(subprocess.check_output(["qpdf", "--show-npages", tmp], timeout=30)) != pages:
            raise ValueError("PDF page count differs from spool job")
        # Same filesystem, atomic no-clobber publication.
        os.link(tmp, dest)
    return pages


if __name__ == "__main__":
    try:
        print("PDF pages:", convert(Path(sys.argv[1]).resolve(), Path(sys.argv[2]).resolve()))
    except (ValueError, OSError, subprocess.SubprocessError) as exc:
        sys.exit("PDF conversion failed: " + (str(exc) if isinstance(exc, ValueError) else type(exc).__name__))
