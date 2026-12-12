"""Rebuild tiny, synthetic reader fixtures using Python 3.11+ (standard library)."""
import gzip
import io
from pathlib import Path
import sqlite3
import struct
import tarfile
import zlib


def be(*values):
    return struct.pack(">" + "I" * len(values), *values)


def chunk(tag, payload=b""):
    return (struct.pack("<I", len(payload)) + tag + payload
            + struct.pack("<I", zlib.crc32(tag + payload)))


def pixel_png():
    header = be(1, 1) + bytes([8, 6, 0, 0, 0])
    image = b"\x89PNG\r\n\x1a\n"
    for tag, data in [(b"IHDR", header), (b"IDAT", zlib.compress(b"\0\xff\0\0\xff")), (b"IEND", b"")]:
        image += be(len(data)) + tag + data + be(zlib.crc32(tag + data))
    return image


def layer(value):
    # One partial 256x256 tile. The first six alpha samples span two rows.
    tile = bytearray(131072)
    tile[:3] = bytes([value, 127, 255])
    tile[256:259] = bytes([3, 0, 9])
    tile[65536:65539] = bytes([100, 160, 200])
    payload = zlib.compress(tile)
    block = (be(112 + len(payload), 19) + "BlockDataBeginChunk".encode("utf-16be")
             + be(0, 0x20000, 256, 256, 1, len(payload) + 4)
             + struct.pack("<I", len(payload)) + payload + be(17) + "BlockDataEndChunk".encode("utf-16be"))
    attr = (be(16, 102, 42, 38, 9) + "Parameter".encode("utf-16be")
            + be(3, 2, 1, 1, 17, 1, 1, 2) + bytes(124) + be(len(block)))
    db = sqlite3.connect(":memory:")
    db.execute("PRAGMA page_size=1024")
    for n in range(4):
        db.execute(f"CREATE TABLE padding{n}(x)")
    db.execute("CREATE TABLE Offscreen(id INTEGER PRIMARY KEY, a, b, c, attributes, blocks)")
    db.execute("INSERT INTO Offscreen VALUES (1,9,0,3,?,?)", (attr, block))
    pages = db.serialize()[5120:]
    db.close()
    return (b"\x89C2F\r\n\x1a\n" + chunk(b"HEAD") + chunk(b"dATA", b"\1" + bytes(5129))
            + chunk(b"dATA", b"\0\0" + pages) + chunk(b"TAIL"))


def material(value):
    buffer = io.BytesIO()
    with tarfile.open(fileobj=buffer, mode="w", format=tarfile.USTAR_FORMAT) as tar:
        for name, data in [("thumbnail/thumbnail.png", pixel_png()), ("data/material_0.layer", layer(value))]:
            if value == 0 and name.endswith(".layer"):
                data = data[:-15]
            info = tarfile.TarInfo(name)
            info.size = len(data)
            tar.addfile(info, io.BytesIO(data))
    return buffer.getvalue()


def reference(key):
    return ".:" + key + ":data:material_0.layer"


def record(key):
    path = reference(key).encode("utf-16le")
    name = key.encode("utf-16le")
    return be(len(path) + len(name) + 16, len(path)) + path + be(2, len(name)) + name


def fixture(complete):
    db = sqlite3.connect(":memory:")
    db.execute("CREATE TABLE Node(NodeName, NodeUuid, NodeVariantID, NodeInitVariantID, NodeCustomIcon)")
    db.execute("CREATE TABLE Variant(VariantID, BrushPatternImageArray, TextureImage)")
    db.execute("CREATE TABLE MaterialFile(OriginalPath, FileData)")
    db.execute("INSERT INTO Node VALUES (?,?,7,8,?)", ("Test Ink" if complete else "Only icon",
               bytes([int(complete)]) * 16, None if complete else pixel_png()))
    tips = ["first", "second", "absent", "broken"] if complete else ["external"]
    db.execute("INSERT INTO Variant VALUES (8,?,NULL)", (be(8, 1) + record("unused"),))
    db.execute("INSERT INTO Variant VALUES (7,?,?)", (be(8, len(tips)) + b"".join(map(record, tips)),
               record("texture") if complete else None))
    if complete:
        for key, value in [("unused", 42), ("second", 22), ("texture", 33), ("first", 11), ("broken", 0)]:
            db.execute("INSERT INTO MaterialFile VALUES (?,?)", (reference(key), material(value)))
    path = Path(__file__).with_name("multi.sut.gz" if complete else "icon.sut.gz")
    path.write_bytes(gzip.compress(db.serialize(), mtime=0))
    db.close()


if __name__ == "__main__":
    fixture(True)
    fixture(False)
