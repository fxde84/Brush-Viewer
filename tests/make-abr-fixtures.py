"""Generate tiny ABR 6.2 examples with explicit preset and mask ordering."""
import struct
from pathlib import Path


def integer(n):
    return struct.pack(">I", n)


def key(s):
    return integer(0 if len(s) == 4 else len(s)) + s.encode("ascii")


def text(s):
    return b"TEXT" + integer(len(s) + 1) + (s + "\0").encode("utf-16be")


def measure(value, unit=b"#Prc"):
    return b"UntF" + unit + struct.pack(">d", value)


def obj(kind, **fields):
    body = b"".join(key(k) + v for k, v in fields.items())
    return b"Objc" + integer(0) + key(kind) + integer(len(fields)) + body


def preset(name, kind="sampledBrush", **fields):
    return obj("brushPreset", **{"Nm  ": text(name)}, Brsh=obj(kind, **fields))


def desc(*presets):
    array = b"VlLs" + integer(len(presets)) + b"".join(presets)
    return integer(16) + obj("null", Brsh=array)[4:]


def block(data):
    return integer(len(data)) + data + bytes(-len(data) % 4)


def mask(uid, pixels):
    header = struct.pack(">iiiiHB", 0, 0, 2, 2, 8, 0)
    return block(bytes([len(uid)]) + uid + bytes(264) + header + pixels)


def save(name, descriptors, samples, reverse=False):
    sections = [b"8BIMdesc" + block(descriptors), b"8BIMsamp" + block(samples)]
    if reverse:
        sections.reverse()
    Path(__file__).with_name(name + ".abr").write_bytes(struct.pack(">HH", 6, 2) + b"".join(sections))


shared = mask(b"shared", bytes([0, 1, 150, 255]))
first = preset("Lasur breit", Spcn=measure(10), sampledData=text("shared"))
second = preset("Sprenkel fein", Spcn=measure(85), Angl=measure(35, b"#Ang"), sampledData=text("shared"))
save("shared", desc(first, second), shared)
save("reordered", desc(second, first), shared, reverse=True)
save("unique", desc(second), shared)
save("damaged", desc(first, second)[:-3], shared)
save("ambiguous", desc(first), shared + mask(b"shared", bytes(4)))
round_tip = preset("Rund", "computedBrush", Dmtr=measure(35, b"#Pxl"), Hrdn=measure(60),
                   Angl=measure(-20, b"#Ang"), Rndn=measure(70))
missing = preset("Missing", Spcn=measure(100, b"#Pxl"), sampledData=text("unknown"))
save("procedural", desc(round_tip, missing), b"")
save("twins", desc(first, first), shared)

enabled = b"bool\x01"
variation = obj("brVr", jitter=measure(20), bVTy=b"long" + integer(2))
dual = obj("dualBrush", useDualBrush=enabled,
           Brsh=obj("sampledBrush", sampledData=text("other"), Spcn=measure(41)))
dynamic = obj("brushPreset", **{"Nm  ": text("Wet ink")},
              Brsh=obj("sampledBrush", sampledData=text("shared"), Spcn=measure(25)),
              useTipDynamics=enabled, szVr=variation, usePaintDynamics=enabled, opVr=variation,
              useScatter=enabled, scatterDynamics=variation, dualBrush=dual, useTexture=enabled,
              Txtr=obj("Ptrn", Idnt=text("pattern-reference")))
save("dynamics", desc(dynamic), mask(b"other", bytes([11, 12, 13, 14])) + shared)

# A narrow asymmetric stamp exposes accidental use of the default round brush.
stamp = bytes(255 if 8 <= x <= 14 and 5 <= y <= 57 or 14 <= x <= 26 and 49 <= y <= 57 else 0
              for y in range(64) for x in range(64))
sample = block(b"\x05stamp" + bytes(264) + struct.pack(">iiiiHB", 0, 0, 64, 64, 8, 0) + stamp)


def conversion(name, spacing, size=64, angle=0, **options):
    shape = obj("sampledBrush", sampledData=text("stamp"), Spcn=measure(spacing),
                Dmtr=measure(size, b"#Pxl"), Angl=measure(angle, b"#Ang"))
    return obj("brushPreset", **{"Nm  ": text(name)}, Brsh=shape, **options)


pressure = obj("brVr", bVTy=b"long" + integer(2))
save("conversion", desc(
    conversion("FXSpace1", 1),
    conversion("FXSpace50", 50),
    conversion("FXSpace60", 60),
    conversion("FXSize", 100, useTipDynamics=enabled, szVr=pressure),
    conversion("FXOpacity", 100, usePaintDynamics=enabled, opVr=pressure),
    conversion("FXAngle", 100, size=32, angle=90),
    conversion("FXDuo", 50, dualBrush=dual, useTexture=enabled, Txtr=obj("Ptrn", Idnt=text("pattern"))),
    conversion("FXÖl & Ink", 80),
    preset("FXFallback", sampledData=text("stamp")),
    missing), sample + mask(b"other", bytes([11, 12, 13, 14])))


def computed(name, diameter=64, ratio=100, hardness=100, angle=0, spacing=150):
    return preset(name, "computedBrush", Dmtr=measure(diameter, b"#Pxl"), Rndn=measure(ratio),
                  Hrdn=measure(hardness), Angl=measure(angle, b"#Ang"), Spcn=measure(spacing))


save("computed", desc(
    computed("FXHard"),
    computed("FXSoft", hardness=0),
    computed("FXMiddle", hardness=40),
    computed("FXFlat", ratio=50),
    computed("FXTurn", ratio=50, angle=30),
    computed("FXBack", ratio=50, angle=-30),
    computed("FXSmall", diameter=32, spacing=50),
    computed("FXZero", ratio=0),
    computed("FXLarge", diameter=10001),
    computed("FXRange", hardness=101),
    preset("FXIncomplete", "computedBrush", Dmtr=measure(64, b"#Pxl")),
    preset("FXMissing", Dmtr=measure(64, b"#Pxl"), Hrdn=measure(50), Angl=measure(0, b"#Ang"),
           Rndn=measure(100), sampledData=text("absent"))), b"")
