"""Build a deterministic, unpartitioned 1.44 MB FAT12 setup volume."""
import struct
import sys
import zlib
from pathlib import Path

SECTOR = 512
TOTAL = 2880
FAT = 9
ROOT = 1 + 2 * FAT
DATA = ROOT + 14
LABEL = b"PID2350    "


def build(folder):
    image = bytearray(TOTAL * SECTOR)
    image[:11] = b"\xeb\x3c\x90MSDOS5.0"
    struct.pack_into("<HBHBHHBHHHII", image, 11, SECTOR, 1, 1, 2, 224,
                     TOTAL, 0xf0, FAT, 18, 2, 0, 0)
    image[38] = 0x29
    image[43:62] = LABEL + b"FAT12   "
    image[62:64] = b"\xeb\xfe"
    image[510:512] = b"\x55\xaa"
    fat = bytearray(FAT * SECTOR)
    fat[:3] = b"\xf0\xff\xff"
    root = ROOT * SECTOR
    image[root:root + 12] = LABEL + b"\x08"
    cluster = 2
    for name, short in (("Windows.exe", b"WINDOWS EXE"), ("README.txt", b"README  TXT")):
        limit = (TOTAL - DATA - cluster + 2) * SECTOR
        if name == "Windows.exe":
            limit = min(limit, 1024 * 1024)
        with (folder / name).open("rb") as src:
            data = src.read(limit + 1)
        if not 0 < len(data) <= limit:
            raise ValueError(f"{name} must contain 1 to {limit} bytes")
        root += 32
        # Read-only, archived, fixed modification date 2026-01-01.
        struct.pack_into("<11sB10xHHHI", image, root, short, 0x21, 0,
                         (46 << 9) | 33, cluster, len(data))
        start = (DATA + cluster - 2) * SECTOR
        image[start:start + len(data)] = data
        end = cluster + (len(data) + SECTOR - 1) // SECTOR
        while cluster < end:
            link = cluster + 1 if cluster + 1 < end else 0xfff
            pos = cluster * 3 // 2
            # Consecutive 12-bit entries share a byte.
            value = link << (4 if cluster & 1 else 0)
            fat[pos] |= value & 255
            fat[pos + 1] |= value >> 8
            cluster += 1
    image[SECTOR:ROOT * SECTOR] = fat * 2
    struct.pack_into("<I", image, 39, zlib.crc32(image))
    return image


if __name__ == "__main__":
    Path(sys.argv[2]).write_bytes(build(Path(sys.argv[1])))
