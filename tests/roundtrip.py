"""Windows RAW spooler test. Run via tests/roundtrip.ps1 after device checks."""
import ctypes as c
import hashlib
from pathlib import Path
import random
import subprocess
import sys
import tempfile
import time

class Doc(c.Structure):
    _fields_ = [(k, c.c_wchar_p) for k in ("name", "output", "datatype")]

spool = c.WinDLL("winspool.drv", use_last_error=True)
handle = c.c_void_p()
receiver, port, folder = sys.argv[1:4]
def ok(result):
    if not result:
        raise c.WinError(c.get_last_error())
    return result

def send(payload):
    job = ok(spool.StartDocPrinterW(handle, 1, c.byref(Doc("PID raw check", None, "RAW"))))
    try:
        ok(spool.StartPagePrinter(handle))
        written = c.c_ulong()
        pos = 0
        while pos < len(payload):
            chunk = payload[pos:pos+65536]
            ok(spool.WritePrinter(handle, chunk, len(chunk), c.byref(written)))
            pos += ok(written.value)
        ok(spool.EndPagePrinter(handle))
        ok(spool.EndDocPrinter(handle))
        return job
    except BaseException:
        spool.AbortPrinter(handle)
        raise

def check(root, size, repeat):
    data = random.Random(size * 10 + repeat).randbytes(size)
    ref, dest = root / "source", root / "received"
    ref.write_bytes(data)
    p = subprocess.Popen([receiver,"capture",port,dest,str(size)],stdout=subprocess.PIPE,text=True)
    try:
        if p.stdout.readline().strip() != "READY":
            raise RuntimeError("receiver not ready")
        start = time.monotonic()
        job = send(data)
        summary, _ = p.communicate(timeout=120)
        if p.returncode or dest.stat().st_size != size or hashlib.sha256(data).hexdigest() not in summary:
            raise RuntimeError("capture failed")
        subprocess.run([receiver,"verify",dest,ref],stdout=subprocess.DEVNULL,check=True)
        print(f"PASS job={job} repeat={repeat} seconds={time.monotonic()-start:.2f} {summary.strip()}",flush=True)
    finally:
        if p.poll() is None:
            p.kill()
            p.wait()

if not port.startswith("COM") or not port[3:].isdigit():
    raise ValueError("expected COM port")
ok(spool.OpenPrinterW("PID-2350", c.byref(handle), None))
try:
    for n in ([64] if "--probe" in sys.argv else [64,65,1024**2,10*1024**2]):
        for i in range(1, 2 if "--probe" in sys.argv else 4):
            with tempfile.TemporaryDirectory(dir=folder) as d:
                check(Path(d), n, i)
finally:
    spool.ClosePrinter(handle)
