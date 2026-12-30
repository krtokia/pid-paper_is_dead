"""Local transport fixtures. Compile a console-only test host, never the USB executable."""
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import threading

root = Path(sys.argv[1]).resolve()
base = Path("windows/setup")
pin = (base / "manifest.pub").read_text().strip()
objects = {"/pid-2350/" + file.relative_to(root).as_posix(): file.read_bytes()
           for file in root.rglob("*") if file.is_file()}
assert len(objects) == 3
seen = []
mode = ""


class Handler(BaseHTTPRequestHandler):
    def log_message(self, *args):
        pass

    def do_GET(self):
        seen.append(self.path)
        if mode == "redirect":
            self.send_response(302)
            self.send_header("Location", "/login")
            self.end_headers()
            return
        data = objects.get(self.path)
        if data is None:
            self.send_error(404)
            return
        declared = len(data)
        if mode == "html":
            data = b"<html>login required</html>"
            declared = len(data)
        elif mode == "limit":
            declared = 2049
        elif mode == "bad-signature" and self.path.endswith(".sig"):
            data = bytes(len(data))
        elif mode == "short" and self.path.endswith(".exe"):
            data = data[:10]
        elif mode == "corrupt" and self.path.endswith(".exe"):
            data = data[:-1] + bytes([data[-1] ^ 1])
        self.send_response(200)
        if mode != "stream":
            self.send_header("Content-Length", str(declared))
        self.end_headers()
        self.wfile.write(data)


with tempfile.TemporaryDirectory(dir="build") as temp, ThreadingHTTPServer(("127.0.0.1", 0), Handler) as server:
    port = server.server_port
    settings = Path(temp).resolve() / "Test.g.cs"
    settings.write_text('static class Release { public const string Url='
                        f'"http://127.0.0.1:{port}/pid-2350/", Pin="{pin}"; }}', encoding="ascii")
    exe = settings.with_name("R2HttpTest.exe")
    csc = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
    subprocess.run([csc, "/nologo", "/target:exe", "/platform:x64", "/optimize+", "/out:" + str(exe),
                    settings, base / "R2.cs", Path("tests/R2Test.cs")], check=True)
    threading.Thread(target=server.serve_forever, daemon=True).start()
    try:
        for mode, expected, requests in [
            ("normal", 0, 3), ("stream", 0, 3), ("redirect", 1, 1), ("limit", 1, 1),
            ("html", 1, 2), ("bad-signature", 1, 2), ("short", 1, 3), ("corrupt", 1, 3)
        ]:
            seen.clear()
            result = subprocess.run([exe, "--fetch-test"], timeout=45)
            if result.returncode != expected or len(seen) != requests or "/login" in seen:
                raise RuntimeError((mode, result.returncode, seen))
            print("PASS", mode)
    finally:
        server.shutdown()
