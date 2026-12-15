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

# Use a hard ellipse for independent size, rotation and centroid measurements.
def dynamics_case(name, size=0, angle=0, scatter=0, pressure=False, opacity=False,
                  diameter=0, alpha=0, axes=False, active=True, control=0):
    def var(variation, mode=0, minimum=0):
        return obj("brVr", jitter=measure(variation), bVTy=b"long" + integer(mode),
                   **{"Mnm ": measure(minimum)})

    def flag(on):
        return b"bool" + bytes([int(on)])

    tip = obj("computedBrush", Dmtr=measure(64, b"#Pxl"), Rndn=measure(40),
              Hrdn=measure(100), Angl=measure(0, b"#Ang"), Spcn=measure(150))
    return obj("brushPreset", **{"Nm  ": text(name)}, Brsh=tip,
               useTipDynamics=flag(active), minimumDiameter=measure(diameter),
               szVr=var(size, 2 if pressure else 0), angleDynamics=var(angle, control),
               useScatter=flag(active), bothAxes=flag(axes), scatterDynamics=var(scatter),
               usePaintDynamics=flag(active), opVr=var(0, 2 if opacity else 0, alpha))


save("motion", desc(
    dynamics_case("FXOff", 80, 45, 70, True, True, 40, 30, True, active=False),
    dynamics_case("FXZero"),
    dynamics_case("FXSizeLow", size=20),
    dynamics_case("FXSizeHigh", size=75),
    dynamics_case("FXAngleLow", angle=5),
    dynamics_case("FXAngleHigh", angle=35),
    dynamics_case("FXScatterLow", scatter=15),
    dynamics_case("FXScatterHigh", scatter=90),
    dynamics_case("FXBoth", scatter=90, axes=True),
    dynamics_case("FXMinSize", pressure=True, diameter=40),
    dynamics_case("FXMinOpacity", opacity=True, alpha=30),
    dynamics_case("FXCombined", 50, 20, 40, True, True, 25, 30, True),
    dynamics_case("FXClamp", scatter=950),
    dynamics_case("FXInvalid", size=110, angle=-1, scatter=1100, diameter=-5, alpha=200),
    dynamics_case("FXDirection", angle=10, control=6)), b"")

# Paper textures. An asymmetric repeat makes inversion and scale measurable.
def pattern(uid, planes, packed=False, width=16, height=16):
    mode = 1 if len(planes) <= 2 else 3
    rect = struct.pack(">iiii", 0, 0, height, width)
    data = rect + integer(24)
    for i in range(26):
        index = mode if i == 25 else i
        if (i >= mode and i != 25) or index >= len(planes):
            data += integer(0)
            continue
        pixels = planes[index]
        if packed:
            pixels = struct.pack(">H", width + 1) * height + b"".join(
                bytes([width - 1]) + pixels[y:y+width] for y in range(0, len(pixels), width))
        channel = integer(8) + rect + struct.pack(">HB", 8, packed) + pixels
        data += integer(1) + integer(len(channel)) + channel
    return block(struct.pack(">IIHH", 1, mode, height, width) + text("Paper")[4:] +
                 bytes([len(uid)]) + uid.encode("ascii") + integer(3) + integer(len(data)) + data)


def textured(name, uid="paper", scale=100, depth=100, mode="Mltp",
             invert=False, active=True, sampled=False):
    fields = dict(sampledData=text("shared")) if sampled else dict(Rndn=measure(100), Hrdn=measure(100))
    shape = obj("sampledBrush" if sampled else "computedBrush", Dmtr=measure(64, b"#Pxl"),
                Angl=measure(0, b"#Ang"), Spcn=measure(150), **fields)
    return obj("brushPreset", **{"Nm  ": text(name)}, Brsh=shape, useTexture=b"bool"+bytes([active]),
               Txtr=obj("Ptrn", **{"Nm  ": text("Paper")}, Idnt=text(uid)),
               textureScale=measure(scale), textureDepth=measure(depth), InvT=b"bool"+bytes([invert]),
               textureBlendMode=b"enum"+key("BlnM")+key(mode))


def paper_file(name, items, records, samples=shared):
    save(name, desc(*items), samples)
    with Path(__file__).with_name(name + ".abr").open("ab") as output:
        output.write(b"8BIMpatt" + block(records))


stripes = bytes([32]*4 + [128]*4 + [224]*8) * 16
paper = pattern("paper", [stripes])
rgb = pattern("rgb", [bytes(range(256)), stripes, bytes([77])*256, bytes([192])*256], True)
paper_file("paper", [
    textured("FXPlain", active=False), textured("FXPaper"), textured("FXDouble", scale=200),
    textured("FXWeak", depth=25), textured("FXReverse", invert=True), textured("FXZero", depth=0),
    textured("FXColor", uid="rgb", sampled=True),
    *[textured("FX"+mode, mode=mode) for mode in ("Hght", "linearHeight", "CBrn", "CDdg", "Drkn", "Sbtr", "hardMix")]
], paper + rgb)
paper_file("paper-other", [textured("FXOther")], pattern("paper", [stripes[::-1]]))
paper_file("paper-errors", [textured("FX"+uid, uid=uid) for uid in
           ("missing", "paper", "broken", "huge", "valid")],
           paper + paper + pattern("broken", [stripes[:-1]], True) +
           pattern("huge", [b""], width=65535) + pattern("valid", [stripes]))


def dual_case(name, mode="Mltp", second="shades", main=None, size=48, angle=0, spacing=30,
              scatter=0, axes=False, count=1, jitter=0, flip=False, active=True, texture=False, pen=False):
    def shape(uid, diameter, rotation, interval, ratio):
        values = dict(sampledData=text(uid)) if uid else dict(Rndn=measure(ratio), Hrdn=measure(40))
        return obj("sampledBrush" if uid else "computedBrush", Dmtr=measure(diameter, b"#Pxl"),
                   Angl=measure(rotation, b"#Ang"), Spcn=measure(interval), Intr=enabled, **values)

    mask_fields = obj("dualBrush", useDualBrush=b"bool"+bytes([active]), Flip=b"bool"+bytes([flip]),
                      Brsh=shape(second, size, angle, spacing, 50), BlnM=b"enum"+key("BlnM")+key(mode),
                      useScatter=enabled, bothAxes=b"bool"+bytes([axes]),
                      scatterDynamics=obj("brVr", jitter=measure(scatter), bVTy=b"long"+integer(0)),
                      countDynamics=obj("brVr", jitter=measure(jitter), bVTy=b"long"+integer(0)),
                      **{"Cnt ": b"doub"+struct.pack(">d", count)})
    return obj("brushPreset", **{"Nm  ": text(name)}, Brsh=shape(main, 64, 0, 20, 100),
               dualBrush=mask_fields, usePaintDynamics=b"bool"+bytes([pen]), opVr=pressure,
               useTexture=b"bool"+bytes([texture]), Txtr=obj("Ptrn", Idnt=text("paper")),
               textureScale=measure(100), textureDepth=measure(100), textureBlendMode=b"enum"+key("BlnM")+key("Mltp"))


shades = block(b"\x06shades" + bytes(264) + struct.pack(">iiiiHB", 0, 0, 64, 64, 8, 0) +
               bytes([32]*16 + [96]*16 + [160]*16 + [224]*16)*64)
paper_file("dual", [
    *[dual_case("FX"+mode, mode) for mode in ("Mltp", "Drkn", "Ovrl", "CBrn", "linearBurn", "hardMix", "linearHeight")],
    dual_case("FXBase", active=False), dual_case("FXPaperOnly", active=False, texture=True),
    dual_case("FXDualPaper", texture=True), dual_case("FXPen", pen=True),
    dual_case("FXAuto", second=None, angle=30), dual_case("FXPair", main="stamp", texture=True),
    dual_case("FXSame", main="shades"), dual_case("FXSmall", size=24), dual_case("FXTurn", angle=90),
    dual_case("FXFlip", flip=True), dual_case("FXAcross", scatter=35),
    dual_case("FXBoth", scatter=35, axes=True), dual_case("FXCount", count=3),
    dual_case("FXJitter", count=3, jitter=100), dual_case("FXClamp", scatter=516, spacing=1, count=7),
    dual_case("FXUnknown", mode="unknown"), dual_case("FXMissing", second="missing"),
    dual_case("FXInvalid", second=None, size=0)
], paper, shades + sample)
