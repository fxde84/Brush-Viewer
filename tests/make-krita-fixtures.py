"""Build the small synthetic Krita samples with Python 3 (standard library)."""
import base64
import hashlib
from pathlib import Path
import struct
import zipfile
import zlib


def chunk(kind, payload):
    return struct.pack(">I", len(payload)) + kind + payload + struct.pack(">I", zlib.crc32(kind + payload))


def png(pixels, annotation=b""):
    header = struct.pack(">2I5B", len(pixels) // 4, 1, 8, 6, 0, 0, 0)
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", header) + annotation
            + chunk(b"IDAT", zlib.compress(b"\0" + pixels)) + chunk(b"IEND", b""))


def preset(name, filename, kind=b"zTXt", extra="", embedded=b""):
    brush = f'<Brush type="png_brush" filename="{filename}"/>'
    if embedded:
        extra += (f'<resources><resource filename="{filename}" type="brushes" '
                  f'md5sum="{hashof(embedded)}"><![CDATA[{base64.b64encode(embedded).decode()}]]>'
                  '</resource></resources>')
    xml = (f'<Preset name="{name}" paintopid="paintbrush">'
           f'<param name="brush_definition"><![CDATA[{brush}]]></param>{extra}</Preset>').encode()
    if kind == b"zTXt":
        xml = b"\0" + zlib.compress(xml)
    if kind == b"iTXt":
        xml = b"\1\0\0\0" + zlib.compress(xml)
    return png(b"\xff\0\0\xff", chunk(b"tEXt", b"version\x005.0") + chunk(kind, b"preset\0" + xml))


def hashof(data):
    return hashlib.md5(data).hexdigest()


def generate():
    tip = png(bytes([1, 40, 90, 127, 9, 8, 7, 0]))
    texture = png(bytes([4, 18, 55, 255] * 3))
    params = ('<param name="Texture/Pattern/Enabled">true</param>'
              '<param name="Texture/Pattern/PatternFileName">paper.png</param>')
    Path(__file__).with_name("single.kpp").write_bytes(preset("Solo", "ink.png", b"iTXt", embedded=tip))
    entries = {
        "paintoppresets/one.kpp": preset("First", "ink.png", extra=params),
        "paintoppresets/two.kpp": preset("Second", "ink.png", b"tEXt"),
        "paintoppresets/external.kpp": preset("External", "missing.png"),
        "paintoppresets/ambiguous.kpp": preset("Ambiguous", "same.png"),
        "paintoppresets/corrupt.kpp": preset("Broken", "ink.png")[:-9],
        "paintoppresets/invalid.kpp": preset("Invalid", "invalid.png"),
        "paintoppresets/path.kpp": preset("Explicit", "b/same.png"),
        "paintoppresets/unsafe.kpp": preset("Unsafe", "../ink.png"),
        "paintoppresets/preview.kpp": preset("Preview", "preview.png"),
        "brushes/preview.png": preset("Nested", "ink.png"),
        "brushes/same.png": tip,
        "brushes/ink.png": tip,
        "brushes/a/same.png": tip,
        "brushes/b/same.png": texture,
        "brushes/invalid.png": tip,
        "patterns/paper.png": texture,
    }
    manifest = ['<m:manifest xmlns:m="urn:oasis:names:tc:opendocument:xmlns:manifest:1.0">']
    for path, data in entries.items():
        checksum = "0" * 32 if path == "brushes/invalid.png" else hashof(data)
        manifest.append(f'<m:file-entry m:full-path="{path}" m:md5sum="{checksum}"/>')
    manifest.append('<m:file-entry m:full-path="paintoppresets/gone.kpp"/></m:manifest>')
    entries["META-INF/manifest.xml"] = "".join(manifest).encode()
    entries["preview.png"] = texture
    entries["brushes/missing.png"] = tip  # deliberately not listed
    entries["brushes/../missing.png"] = tip
    with zipfile.ZipFile(Path(__file__).with_name("sample.bundle"), "w") as archive:
        for path, data in reversed(list(entries.items())):
            archive.writestr(zipfile.ZipInfo(path), data, zipfile.ZIP_DEFLATED)


if __name__ == "__main__":
    generate()
