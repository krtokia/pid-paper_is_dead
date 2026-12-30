"""Check the flashed payload without reading or writing any USB device."""
from pathlib import Path
from getpass import getuser
import re

base = Path("build/usb-printer/usb_printer")
binary = base.with_suffix(".bin").read_bytes()
uf2 = base.with_suffix(".uf2").read_bytes()
# Strip UF2 framing to catch strings crossing block boundaries.
payload = b"".join(
    uf2[i + 32:i + 32 + int.from_bytes(uf2[i + 16:i + 20], "little")]
    for i in range(0, len(uf2), 512)
)
header = Path("firmware/identity.h").read_bytes()
match = re.search(rb'^#define PRINTER_MODEL "(PID(?:-2350)?)"\s*$', header, re.M)
if not match:
    raise SystemExit("Expected PID or PID-2350 in identity.h")
model = match[1]
device_id = b"MFG:Paper Is Dead;MDL:" + model + b";CMD:PS;CLS:PRINTER;"
expected = [(len(device_id) + 2).to_bytes(2, "big") + device_id,
            b"Paper Is Dead\0", model + b"\0", model + b" CDC\0"]
for data in (binary, payload, base.with_suffix(".elf").read_bytes()):
    if not all(item in data for item in expected):
        raise SystemExit("Incorrect product name, interface name or IEEE 1284 ID")
    for term in ("TinyUSB Device", "TinyUSB Printer", "Printer to CDC", "Local USB Printer",
                 Path.cwd().name.removesuffix("Printer"), getuser(), "C:\\Users\\", "C:/Users/"):
        if len(term) >= 3 and any(term.lower().encode(enc) in data.lower()
                                  for enc in ("utf-8", "utf-16-le")):
            raise SystemExit("Unexpected identifier in firmware")
print(model.decode("ascii") + ": BIN, UF2 and ELF identity checks passed")
