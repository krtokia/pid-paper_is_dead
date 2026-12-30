"""Run with mise exec -- python tests/msc_check.py BUILD_DIR SETUP_DIR."""
import hashlib
import runpy
import struct
import subprocess
import sys
import tempfile
from pathlib import Path

if not __debug__:
    raise RuntimeError("Assertions must be enabled")
out, source = map(Path, sys.argv[1:])
build = runpy.run_path("firmware/setup_drive.py")["build"]


def check_disk(disk, folder):
    assert len(disk) == 2880 * 512 and disk[510:512] == b"\x55\xaa"
    assert struct.unpack_from("<HBHBHHBH", disk, 11) == (512, 1, 1, 2, 224, 2880, 240, 9)
    fat = disk[512:5120]
    assert fat == disk[5120:9728] and fat[:3] == b"\xf0\xff\xff"
    root = disk[9728:33 * 512]
    assert root[:12] == b"PID2350    \x08" and root[:11] == disk[43:54]
    assert not any(root[96:])
    used = set()
    for i, (name, short) in enumerate([("Windows.exe", b"WINDOWS EXE"),
                                       ("README.txt", b"README  TXT")], 1):
        entry = root[i * 32:(i + 1) * 32]
        assert entry[:11] == short and entry[11] == 0x21
        n, size = struct.unpack_from("<HI", entry, 26)
        contents = bytearray()
        while n < 0xff8:
            assert 2 <= n < 2849 and n not in used
            used.add(n)
            contents.extend(disk[(31 + n) * 512:(32 + n) * 512])
            pair = struct.unpack_from("<H", fat, n * 3 // 2)[0]
            n = pair >> 4 if n & 1 else pair & 4095
        assert size <= len(contents) < size + 512
        assert contents[:size] == (folder / name).read_bytes()
        assert not any(contents[size:])


with tempfile.TemporaryDirectory(dir=out) as tmp:
    folder = Path(tmp)
    exe, txt = folder / "Windows.exe", folder / "README.txt"
    for a, b in [(None, 1), (1, None), (1048577, 1), (1048576, 799 * 512 + 1), (1, 0)]:
        for path, size in [(exe, a), (txt, b)]:
            if size is None:
                path.unlink(missing_ok=True)
            else:
                path.write_bytes(bytes(size))
        try:
            build(folder)
        except (FileNotFoundError, ValueError):
            continue
        raise AssertionError((a, b))
    exe.write_bytes(bytes(range(256)) * 4096)
    txt.write_bytes(b"x" * (799 * 512))
    (folder / "autorun.inf").write_bytes(b"excluded")
    disk = build(folder)
    check_disk(disk, folder)
    assert b"excluded" not in disk

image = (out / "setup.img").read_bytes()
check_disk(image, source)
assert image == build(source)
elf = out / "usb_printer.elf"
binary = (out / "usb_printer.bin").read_bytes()
assert image in elf.read_bytes() and b"PID-2350\0" in binary
symbols = subprocess.check_output(["arm-none-eabi-nm", "-S", elf], text=True)
base = 0x10000000


def symbol(name):
    line = next(line for line in symbols.splitlines() if line.endswith(" " + name))
    addr, size, *_ = line.split()
    pos = int(addr, 16) - base
    return binary[pos:pos + int(size, 16)]


assert symbol("setup_image") == image
for name in ("tud_printer_n_read", "tud_cdc_n_write", "tud_msc_is_writable_cb"):
    assert symbol(name)
desc = symbol("desc_fs_configuration")
assert int.from_bytes(desc[2:4], "little") == len(desc) and desc[4] == 4
interfaces, endpoints = [], []
while desc:
    assert 2 <= desc[0] <= len(desc)
    if desc[1] == 4:
        interfaces.append((desc[2], desc[5]))
        if desc[2] == 3:
            assert desc[6:8] == b"\x06\x50"
    if desc[1] == 5:
        endpoints.append(desc[2])
    desc = desc[desc[0]:]
assert interfaces == [(0, 2), (1, 10), (2, 7), (3, 8)]
assert endpoints == [129, 2, 130, 3, 131, 4, 132], endpoints

uf2 = (out / "usb_printer.uf2").read_bytes()
payload = bytearray()
for pos in range(0, len(uf2), 512):
    block = uf2[pos:pos + 512]
    assert len(block) == 512 and block[:8] == b"UF2\nWQ]\x9e"
    addr, length, _, _, family = struct.unpack_from("<5I", block, 12)
    if family == 0xe48bff57 and addr == 0x10ffff00:  # RP2350 errata block
        continue
    assert addr == base + len(payload) and length == 256
    payload.extend(block[32:32 + length])
assert len(binary) <= len(payload) < 2**21 and payload.startswith(binary)
print("MSC checks passed", len(payload), "flash bytes", hashlib.sha256(image).hexdigest())
