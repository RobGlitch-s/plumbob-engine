import re
from struct import unpack
from zlib import crc32


def check_walk(output):
    samples = re.findall(r"actions: Sim at (-?[\d.]+),(-?[\d.]+), idle ", output)
    if len(samples) < 5:
        raise ValueError("Missing selected Sim positions for the walk.")
    positions = [(float(x), float(y)) for x, y in samples]
    moving = set(positions[1:-1]) - {positions[0], positions[-1]}
    if len(moving) < 3:
        raise ValueError("Too few distinct positions between departure and arrival to review the walk.")


def dimensions(path, previous=None):
    if not path.is_file() or path.stat().st_mtime_ns == previous:
        raise ValueError(f"Missing or stale screenshot {path}")
    with path.open("rb") as image:
        if image.read(8) != b"\x89PNG\r\n\x1a\n":
            raise ValueError(f"Invalid PNG signature in {path}")
        size = None
        pixels = False
        while header := image.read(8):
            if len(header) != 8:
                break
            length, kind = unpack(">I4s", header)
            if length > path.stat().st_size:
                break
            body = image.read(length)
            check = image.read(4)
            if len(body) != length or len(check) != 4 or crc32(body, crc32(kind)) != unpack(">I", check)[0]:
                raise ValueError(f"Damaged PNG chunk in {path}")
            if size is None:
                if kind != b"IHDR" or length != 13:
                    break
                size = unpack(">II", body[:8])
                if not all(size):
                    break
            if kind == b"IDAT" and length:
                pixels = True
            if kind == b"IEND":
                if pixels and not length and not image.read(1):
                    return size
                break
    raise ValueError(f"Incomplete screenshot {path}")
