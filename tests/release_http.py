"""Local transport fixtures. Compile a console-only test host, never the USB executable."""
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import threading

root = Path(sys.argv[1]).resolve()
base = Path("windows/setup")
pin = (base / "manifest.pub").read_text().strip()
version = json.loads((root / "manifest.json").read_bytes())["version"]
objects = {file.name: file.read_bytes() for file in root.iterdir()}
assert set(objects) == {"manifest.json", "manifest.sig", "PID-2350-Setup.exe"}
seen = []
mode = ""


class Handler(BaseHTTPRequestHandler):
    def log_message(self, *args):
        pass

    def do_GET(self):
        seen.append(self.path)
        tag = "0.0.99999" if mode == "wrong-version" else version
        prefix = f"/releases/download/v{tag}/"
        if self.path == "/releases/latest/download/manifest.json":
            dest = f"http://127.0.0.1:{port}{prefix}manifest.json"
            if mode == "redirect":
                dest = "/login"
            if mode == "other-project":
                dest = dest.replace("/releases/", "/other/releases/")
            self.send_response(302)
            self.send_header("Location", dest)
            self.end_headers()
            return
        if mode == "asset-redirect":
            self.send_response(302)
            self.send_header("Location", f"http://127.0.0.1:{port}/login")
            self.end_headers()
            return
        data = objects.get(self.path.removeprefix(prefix))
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
                        f'"http://127.0.0.1:{port}/releases/", Pin="{pin}"; }}', encoding="ascii")
    exe = settings.with_name("ReleaseHttpTest.exe")
    csc = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
    subprocess.run([csc, "/nologo", "/target:exe", "/platform:x64", "/optimize+",
                    "/define:GITHUB_RELEASE", "/main:ReleaseTest", "/codepage:65001",
                    "/r:System.Windows.Forms.dll", "/r:System.Drawing.dll", "/out:" + str(exe),
                    settings, base / "Bootstrap.cs", base / "GitHubRelease.cs", Path("tests/ReleaseTest.cs")], check=True)
    threading.Thread(target=server.serve_forever, daemon=True).start()
    try:
        for mode, expected, requests in [
            ("normal", 0, 4), ("stream", 0, 4), ("redirect", 1, 1), ("limit", 1, 2),
            ("other-project", 1, 1), ("asset-redirect", 1, 2), ("wrong-version", 1, 3),
            ("html", 1, 3), ("bad-signature", 1, 3), ("short", 1, 4), ("corrupt", 1, 4)
        ]:
            seen.clear()
            result = subprocess.run([exe, "--fetch-test"], timeout=45)
            if result.returncode != expected or len(seen) != requests or "/login" in seen:
                raise RuntimeError((mode, result.returncode, seen))
            print("PASS", mode)
    finally:
        server.shutdown()
