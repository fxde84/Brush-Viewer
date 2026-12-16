"""Run in Krita's Scripter with the two synthetic resources in a clean profile."""
import csv
import hashlib
from pathlib import Path
from tempfile import mkdtemp

from krita import Krita
from PyQt5.QtCore import QPoint
from PyQt5.QtGui import QPainterPath
from PyQt5.QtWidgets import QApplication


def measure(document, mode):
    layer = document.createNode(mode, "paintlayer")
    document.rootNode().addChildNode(layer, None)
    document.setActiveNode(layer)
    document.waitForDone()
    if mode == "curve":
        path = QPainterPath()
        path.moveTo(256, 256)
        path.quadTo(384, 96, 512, 256)
        layer.paintPath(path)
        document.waitForDone()
    else:
        end = 257 if mode == "dab" else 512
        for _ in range(2 if mode == "twice" else 1):
            layer.paintLine(QPoint(256, 256), QPoint(end, 256),
                            0.1 if mode == "ramp" else 1.0, 1.0)
            document.waitForDone()
    alpha = bytes(layer.pixelData(0, 0, 768, 512))[3::4]
    document.rootNode().removeChildNode(layer)
    return alpha


def run():
    app = Krita.instance()
    prefixes = tuple("FX" + group + "-FX" for group in
                     ("conversion", "computed", "motion", "paper", "paper-errors", "dual"))
    presets = {name: preset for name, preset in app.resources("preset").items()
               if name == "FXDualPaper" or name.startswith(prefixes)}
    if len(presets) != 75 or "FXDualPaper" not in presets:
        raise RuntimeError("Import fxSingle.kpp and Controls.bundle, then restart Krita.")
    folder = Path(mkdtemp(prefix="krita-strokes-"))
    print(str(folder))
    doc = app.createDocument(768, 512, "Krita controls", "RGBA", "U8", "", 72)
    try:
        view = app.activeWindow().addView(doc)
        QApplication.processEvents()
        with (folder / "results.csv").open("w", encoding="utf-8", newline="") as stream:
            writer = csv.writer(stream)
            writer.writerow(("preset", "test", "alpha_sum", "coverage_px", "sha256"))
            for name, preset in sorted(presets.items()):
                view.setCurrentBrushPreset(preset)
                QApplication.processEvents()
                if view.currentBrushPreset().filename() != preset.filename():
                    raise RuntimeError(name)
                view.setBrushSize(64)
                for mode in ("dab", "straight", "curve", "ramp", "twice"):
                    alpha = measure(doc, mode)
                    writer.writerow((name, mode, sum(alpha), len(alpha) - alpha.count(0),
                                     hashlib.sha256(alpha).hexdigest()))
    finally:
        doc.setModified(False)
        doc.close()
    return folder


run()
