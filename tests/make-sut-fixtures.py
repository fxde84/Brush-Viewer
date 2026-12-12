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


def layer(value, planes, parameter):
    # One partial 256x256 tile. The first six alpha samples span two rows.
    tile = bytearray(65536 * planes)
    tile[:3] = bytes([value, 127, 255])
    tile[256:259] = bytes([3, 0, 9])
    if planes == 2:
        tile[65536:65539] = bytes([100, 160, 200])
    elif planes == 5:
        tile[65536:65548] = bytes([7, 42, 171, 0, 81, 49, 255, 17, 200, 202, 205, 0])
        tile[66564:66568] = bytes([30, 60, 90, 255])  # nonzero RGB under zero opacity
    payload = zlib.compress(tile)
    block = (be(112 + len(payload), 19) + "BlockDataBeginChunk".encode("utf-16be")
             + be(0, planes << 16, 256, 256, 1, len(payload) + 4)
             + struct.pack("<I", len(payload)) + payload + be(17) + "BlockDataEndChunk".encode("utf-16be"))
    attr = (be(16, parameter, 42, 38, 9) + "Parameter".encode("utf-16be")
            + be(3, 2, 1, 1, {1: 1, 2: 17, 5: 33}[planes], 1, planes - 1, planes) + bytes(parameter + 22) + be(len(block)))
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


def material(value, planes=2, parameter=102, stem="material_0", role=None):
    buffer = io.BytesIO()
    with tarfile.open(fileobj=buffer, mode="w", format=tarfile.USTAR_FORMAT) as tar:
        entries = [("thumbnail/thumbnail.png", pixel_png()), ("data/" + stem + ".layer", layer(value, planes, parameter))]
        if role:
            xml = f'<infolist><info><datalist key="systemtag"><data>{role}</data></datalist></info></infolist>'
            entries.append(("icedata/layerData.xml", xml.encode()))
        for name, data in entries:
            if value == 0 and name.endswith(".layer"):
                data = data[:-15]
            info = tarfile.TarInfo(name)
            info.size = len(data)
            tar.addfile(info, io.BytesIO(data))
    return buffer.getvalue()


def reference(key):
    return ".:" + key + ":data:material_0.layer"


def record(key, stem="material_0"):
    path = reference(key).replace("material_0", stem).encode("utf-16le")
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


def dual_fixture(mode):
    # The role and layer name must both match. Archive order differs from the preset.
    db = sqlite3.connect(":memory:")
    db.execute("CREATE TABLE Node(NodeName, NodeVariantID)")
    db.execute("INSERT INTO Node VALUES ('Dual',1)")
    db.execute("CREATE TABLE Variant(VariantID, BrushPatternImageArray, TextureImage, "
               "UseDualBrush, DualPatternImageArray, DualTextureImage)")
    db.execute("CREATE TABLE MaterialFile(OriginalPath, FileData)")
    refs = []
    for i, key in enumerate(("first", "paper", "second", "grain")):
        name = "material" if i < 2 else "material_0"
        if mode == "conflict" and i == 2:
            name = "material"
        refs.append(be(8, 1) + record("Install:Paint001:" + key, name))
    db.execute("INSERT INTO Variant VALUES (1,?,?,1,?,?)", refs)
    for i in [3, 0, 1, 2]:
        name = "material" if i < 2 else "material_0"
        role = "PaperTexture" if i % 2 else "BrushPattern"
        if mode == "duplicate" and i == 2:
            role = "PaperTexture"
        archive = material(40 + i, [5, 1, 2, 1][i], [102, 94, 98, 102][i], name, role)
        db.execute("INSERT INTO MaterialFile VALUES ('',?)", (archive,))
    Path(__file__).with_name(mode + ".sut.gz").write_bytes(gzip.compress(db.serialize(), mtime=0))
    db.close()


if __name__ == "__main__":
    fixture(True)
    fixture(False)
    for case in ("dual", "conflict", "duplicate"):
        dual_fixture(case)
