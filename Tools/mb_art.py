"""Generates every texture Medbay ships.

Run:  python Tools/mb_art.py

Two rules this file exists to obey:

1. ONE DRAW FUNCTION PER BUILDING. An earlier version parameterised a single chassis, and
   every building came out looking like the same box with a different number of tubes. A
   dialysis unit and a detox chamber do completely different jobs and should not be
   distinguishable only by counting windows.

2. THE CANVAS MATCHES THE FOOTPRINT. 128 px per cell, so a 3x2 building is 384x256 and a
   1x2 is 128x256. Drawing everything square made RimWorld stretch the non-square ones.

A shared palette keeps them recognisable as one mod; a per-building accent colour and a
genuinely different silhouette keep them apart.

Note on PIL: ImageDraw.Draw(img, "RGBA") blends colour but leaves the DESTINATION alpha
alone, so drawing onto a transparent canvas yields near-transparent pixels. Everything
structural here uses the plain overwriting Draw, and translucent effects are built on their
own layer and composited.
"""

import os
import math
from PIL import Image, ImageDraw, ImageFont, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BUILDING_DIR = os.path.join(ROOT, "Textures", "Things", "Building", "Medbay")
GIZMO_DIR = os.path.join(ROOT, "Textures", "UI", "Gizmos", "Medbay")
ABOUT_DIR = os.path.join(ROOT, "About")

CELL = 128

# ---------------------------------------------------------------- palette
OUTLINE = (22, 26, 30, 255)
STEEL_DK = (62, 70, 76, 255)
STEEL = (98, 110, 118, 255)
STEEL_LT = (146, 160, 168, 255)
STEEL_HI = (198, 210, 216, 255)
PANEL = (222, 230, 232, 255)
PANEL_SH = (186, 196, 200, 255)
GLASS = (44, 62, 66, 255)
SCREEN = (20, 30, 34, 255)

TEAL = (58, 158, 142, 255)
TEAL_LT = (118, 214, 196, 255)
CRIMSON = (168, 56, 62, 255)
CRIMSON_LT = (214, 96, 100, 255)
AMBER = (196, 146, 44, 255)
AMBER_LT = (238, 196, 92, 255)
VIOLET = (126, 96, 190, 255)
VIOLET_LT = (176, 148, 235, 255)
MINT = (150, 220, 205, 255)
BODY = (46, 66, 66, 255)


def ensure_dirs():
    for d in (BUILDING_DIR, GIZMO_DIR, ABOUT_DIR):
        if not os.path.isdir(d):
            os.makedirs(d)


def canvas(cells_x, cells_y):
    img = Image.new("RGBA", (cells_x * CELL, cells_y * CELL), (0, 0, 0, 0))
    return img, ImageDraw.Draw(img)


def rr(d, box, radius, fill, outline=OUTLINE, width=3):
    d.rounded_rectangle(box, radius=radius, fill=fill, outline=outline, width=width)


def bolts(d, x0, x1, y, step=30, r=3, colour=STEEL_HI):
    x = x0
    while x <= x1:
        d.ellipse([x - r, y - r, x + r, y + r], fill=colour)
        x += step


def glow(img, shapes, colour, blur=12):
    """Translucent bloom on its own layer, composited over the finished art."""
    layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
    ld = ImageDraw.Draw(layer)
    for box, radius in shapes:
        ld.rounded_rectangle(box, radius=radius, fill=colour)
    return Image.alpha_composite(img, layer.filter(ImageFilter.GaussianBlur(blur)))


def person(d, cx, cy, h, colour=BODY):
    """A small lying figure, seen from above."""
    hr = max(3, int(h * 0.13))
    d.ellipse([cx - hr, cy - h // 2, cx + hr, cy - h // 2 + hr * 2], fill=colour)
    tw = max(4, int(hr * 1.9))
    d.rounded_rectangle([cx - tw, cy - h // 2 + hr * 2 - 2, cx + tw, cy + int(h * 0.16)],
                        radius=max(2, tw // 2), fill=colour)
    d.line([cx - tw, cy - h // 4, cx - int(tw * 1.9), cy + int(h * 0.10)], fill=colour, width=5)
    d.line([cx + tw, cy - h // 4, cx + int(tw * 1.9), cy + int(h * 0.10)], fill=colour, width=5)
    d.line([cx - 4, cy + int(h * 0.14), cx - 8, cy + h // 2 - 4], fill=colour, width=6)
    d.line([cx + 4, cy + int(h * 0.14), cx + 9, cy + h // 2 - 4], fill=colour, width=6)


def screen(d, box, colour, lines=4):
    rr(d, box, 4, SCREEN, OUTLINE, 2)
    x0, y0, x1, y1 = box
    step = (y1 - y0 - 10) / max(1, lines - 1)
    widths = [0.8, 0.5, 0.65, 0.35, 0.55]
    for i in range(lines):
        y = y0 + 6 + int(step * i)
        d.line([x0 + 7, y, x0 + 7 + int((x1 - x0 - 16) * widths[i % len(widths)]), y],
               fill=colour, width=3)


def gauge(d, cx, cy, r, needle_deg, colour):
    d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=SCREEN, outline=STEEL_HI, width=3)
    a = math.radians(needle_deg)
    d.line([cx, cy, cx + int(math.cos(a) * r * 0.68), cy - int(math.sin(a) * r * 0.68)],
           fill=colour, width=3)


def medical_cross(d, cx, cy, size, colour):
    t = max(4, size // 3)
    d.rectangle([cx - t // 2, cy - size // 2, cx + t // 2, cy + size // 2], fill=colour)
    d.rectangle([cx - size // 2, cy - t // 2, cx + size // 2, cy + t // 2], fill=colour)


# ================================================================= TRIAGE BAY 3x3
def triage_bay():
    """Open bank of three treatment pods. Patients visible, a monitor above each."""
    img, d = canvas(3, 3)

    rr(d, [14, 26, 370, 366], 16, STEEL_DK, OUTLINE, 4)
    rr(d, [24, 36, 360, 356], 12, PANEL, OUTLINE, 3)

    rr(d, [20, 14, 364, 74], 10, STEEL_LT, OUTLINE, 3)
    for cx in (86, 192, 298):
        screen(d, [cx - 40, 24, cx + 40, 64], TEAL_LT, 3)
    bolts(d, 34, 350, 20, step=34, r=3)

    pods = []
    for cx in (86, 192, 298):
        x0, x1, y0, y1 = cx - 46, cx + 46, 92, 300
        rr(d, [x0, y0, x1, y1], 12, PANEL_SH, OUTLINE, 3)
        rr(d, [x0 + 8, y0 + 10, x1 - 8, y1 - 10], 9, GLASS, OUTLINE, 2)
        d.rounded_rectangle([x0 + 12, y0 + 14, x1 - 12, y1 - 14], radius=7, fill=TEAL)
        person(d, cx, (y0 + y1) // 2, 150)
        for sy in (y0 + 52, y1 - 52):
            d.line([x0 - 6, sy, x0 + 20, sy], fill=STEEL_HI, width=6)
            d.line([x1 + 6, sy, x1 - 20, sy], fill=STEEL_HI, width=6)
        pods.append(([x0 - 6, y0 - 4, x1 + 6, y1 + 4], 12))

    rr(d, [30, 306, 354, 352], 8, STEEL_LT, OUTLINE, 3)
    medical_cross(d, 62, 329, 32, CRIMSON)
    screen(d, [92, 314, 214, 346], TEAL_LT, 3)
    for i, cx in enumerate((248, 278, 308)):
        gauge(d, cx, 329, 13, [215, 300, 250][i], TEAL_LT)
    for i, cx in enumerate((334, 346)):
        d.ellipse([cx - 5, 316, cx + 5, 326], fill=TEAL_LT if i == 0 else STEEL_HI,
                  outline=OUTLINE, width=1)

    return glow(img, pods, (110, 220, 200, 46))


# ================================================================= DETOX CHAMBER 3x3
def detox_chamber():
    """A SEALED box, not a pod bank: heavy door, round viewport, scrubber stacks."""
    img, d = canvas(3, 3)

    rr(d, [16, 22, 368, 368], 14, STEEL_DK, OUTLINE, 4)
    rr(d, [28, 34, 356, 356], 10, STEEL, OUTLINE, 3)

    for cx in (72, 132, 192, 252, 312):
        rr(d, [cx - 20, 16, cx + 20, 66], 8, STEEL_LT, OUTLINE, 3)
        d.ellipse([cx - 9, 30, cx + 9, 48], fill=SCREEN, outline=STEEL_HI, width=2)

    rr(d, [56, 84, 328, 300], 10, PANEL_SH, OUTLINE, 4)
    rr(d, [66, 94, 318, 290], 8, STEEL_LT, OUTLINE, 3)
    for y in (110, 274):
        d.line([70, y, 314, y], fill=STEEL_DK, width=5)
    for y in (128, 192, 256):
        rr(d, [48, y - 14, 70, y + 14], 5, STEEL_HI, OUTLINE, 2)

    d.ellipse([264, 158, 320, 214], fill=STEEL_DK, outline=OUTLINE, width=3)
    for a in range(0, 360, 60):
        r = math.radians(a)
        d.line([292 + int(math.cos(r) * 8), 186 - int(math.sin(r) * 8),
                292 + int(math.cos(r) * 24), 186 - int(math.sin(r) * 24)],
               fill=STEEL_HI, width=5)

    vx, vy, vr = 160, 186, 54
    d.ellipse([vx - vr, vy - vr, vx + vr, vy + vr], fill=STEEL_DK, outline=OUTLINE, width=4)
    d.ellipse([vx - vr + 10, vy - vr + 10, vx + vr - 10, vy + vr - 10], fill=GLASS)
    d.ellipse([vx - 26, vy - 30, vx + 26, vy + 34], fill=AMBER)
    person(d, vx, vy + 2, 74)
    bolts(d, vx - vr + 6, vx + vr - 6, vy - vr + 4, step=22, r=3)

    rr(d, [34, 306, 350, 350], 7, STEEL_LT, OUTLINE, 3)
    for i in range(9):
        x = 44 + i * 34
        d.polygon([(x, 344), (x + 16, 314), (x + 28, 314), (x + 12, 344)], fill=AMBER)
    screen(d, [252, 312, 344, 346], AMBER_LT, 2)

    return glow(img, [([vx - vr, vy - vr, vx + vr, vy + vr], vr)], (240, 190, 90, 44))


# ================================================================= DIALYSIS 3x2
def dialysis_unit():
    """Filter columns and looping tubing. Reads as plumbing, not as a bed."""
    img, d = canvas(3, 2)

    rr(d, [12, 20, 372, 236], 12, STEEL_DK, OUTLINE, 4)
    rr(d, [22, 30, 362, 226], 9, PANEL, OUTLINE, 3)

    cols = []
    for cx in (78, 168, 258):
        x0, x1, y0, y1 = cx - 26, cx + 26, 44, 190
        rr(d, [x0, y0, x1, y1], 24, GLASS, OUTLINE, 3)
        d.rounded_rectangle([x0 + 5, y0 + 62, x1 - 5, y1 - 5], radius=20, fill=CRIMSON)
        d.rounded_rectangle([x0 + 5, y0 + 62, x1 - 5, y0 + 76], radius=6, fill=CRIMSON_LT)
        for yy in range(y0 + 16, y1 - 10, 22):
            d.line([x0 + 4, yy, x1 - 4, yy], fill=STEEL_HI, width=2)
        rr(d, [x0 - 6, y0 - 8, x1 + 6, y0 + 12], 5, STEEL_LT, OUTLINE, 2)
        rr(d, [x0 - 6, y1 - 12, x1 + 6, y1 + 8], 5, STEEL_LT, OUTLINE, 2)
        cols.append(([x0 - 4, y0, x1 + 4, y1], 24))

    for a, b in ((78, 168), (168, 258)):
        d.arc([a, 6, b, 76], start=180, end=360, fill=CRIMSON_LT, width=7)
        d.arc([a, 160, b, 226], start=0, end=180, fill=CRIMSON_LT, width=7)

    rr(d, [292, 44, 356, 190], 9, STEEL_LT, OUTLINE, 3)
    d.ellipse([304, 60, 344, 100], fill=STEEL_DK, outline=OUTLINE, width=3)
    for a in range(0, 360, 90):
        r = math.radians(a + 20)
        d.line([324, 80, 324 + int(math.cos(r) * 15), 80 - int(math.sin(r) * 15)],
               fill=CRIMSON_LT, width=4)
    screen(d, [300, 110, 348, 150], CRIMSON_LT, 3)
    gauge(d, 324, 170, 14, 240, CRIMSON_LT)

    rr(d, [150, 200, 226, 244], 6, STEEL_LT, OUTLINE, 3)
    rr(d, [164, 214, 212, 244], 4, SCREEN, OUTLINE, 2)
    d.ellipse([178, 232, 198, 250], fill=CRIMSON, outline=OUTLINE, width=2)

    return glow(img, cols, (214, 96, 100, 40))


# ================================================================= REHAB FRAME 3x2
def rehab_frame():
    """One open table under an articulated gantry. Skeletal, surgical, single patient."""
    img, d = canvas(3, 2)

    for y in (46, 214):
        rr(d, [18, y - 10, 366, y + 10], 8, STEEL_DK, OUTLINE, 3)
        bolts(d, 30, 354, y, step=40, r=3)

    rr(d, [58, 84, 326, 178], 14, PANEL_SH, OUTLINE, 4)
    rr(d, [70, 94, 314, 168], 10, PANEL, OUTLINE, 2)
    person(d, 192, 131, 84)

    for x in (46, 338):
        rr(d, [x - 14, 40, x + 14, 220], 7, STEEL_LT, OUTLINE, 3)
    rr(d, [40, 30, 344, 62], 9, STEEL, OUTLINE, 3)

    for jx, jy in ((120, 62), (192, 62), (264, 62)):
        d.ellipse([jx - 10, jy - 10, jx + 10, jy + 10], fill=STEEL_HI, outline=OUTLINE, width=2)
        d.line([jx, jy, jx - 16, jy + 34], fill=STEEL_LT, width=8)
        d.line([jx - 16, jy + 34, jx + 6, jy + 62], fill=STEEL_LT, width=7)
        d.ellipse([jx + 1, jy + 57, jx + 13, jy + 69], fill=VIOLET_LT, outline=OUTLINE, width=2)

    d.ellipse([172, 18, 212, 58], fill=VIOLET, outline=OUTLINE, width=3)
    d.ellipse([184, 30, 200, 46], fill=VIOLET_LT)

    screen(d, [22, 96, 52, 166], VIOLET_LT, 4)
    rr(d, [332, 96, 366, 166], 5, STEEL_LT, OUTLINE, 2)
    gauge(d, 349, 118, 12, 210, VIOLET_LT)
    gauge(d, 349, 148, 12, 300, VIOLET_LT)

    return glow(img, [([160, 10, 224, 70], 30), ([70, 94, 314, 168], 12)], (176, 148, 235, 40))


# ================================================================= VACCINATION POD 2x2
def vaccination_pod():
    """One small upright pod with a visible injector head. Compact, obviously single-use."""
    img, d = canvas(2, 2)

    rr(d, [22, 40, 234, 240], 14, STEEL_DK, OUTLINE, 4)
    rr(d, [32, 50, 224, 230], 10, PANEL, OUTLINE, 3)

    rr(d, [74, 74, 182, 214], 40, GLASS, OUTLINE, 3)
    d.rounded_rectangle([82, 82, 174, 206], radius=34, fill=TEAL)
    person(d, 128, 146, 104)
    rr(d, [66, 66, 190, 92], 8, STEEL_LT, OUTLINE, 3)
    rr(d, [66, 198, 190, 222], 8, STEEL_LT, OUTLINE, 3)

    rr(d, [110, 12, 146, 70], 7, STEEL_LT, OUTLINE, 3)
    d.rectangle([120, 24, 136, 56], fill=SCREEN)
    d.rectangle([123, 30, 133, 52], fill=MINT)
    d.polygon([(128, 72), (121, 60), (135, 60)], fill=STEEL_HI)

    screen(d, [38, 96, 62, 160], TEAL_LT, 3)
    medical_cross(d, 206, 116, 26, TEAL_LT)
    for i, cy in enumerate((176, 194)):
        d.ellipse([199, cy - 6, 213, cy + 8], fill=TEAL_LT if i == 0 else STEEL_HI,
                  outline=OUTLINE, width=1)

    return glow(img, [([74, 74, 182, 214], 40)], (118, 214, 196, 48))


# ================================================================= VAPOR DIFFUSER 2x2
def vapor_diffuser():
    """A squat hopper with a wide flared vent cowl. Nothing pod-like about it."""
    img, d = canvas(2, 2)

    rr(d, [34, 122, 222, 238], 16, STEEL_DK, OUTLINE, 4)
    rr(d, [44, 132, 212, 228], 12, STEEL, OUTLINE, 3)
    bolts(d, 56, 200, 142, step=26, r=3)

    rr(d, [92, 158, 164, 214], 8, PANEL_SH, OUTLINE, 3)
    rr(d, [102, 168, 154, 204], 5, SCREEN, OUTLINE, 2)
    for i in range(3):
        d.line([110, 178 + i * 10, 146, 178 + i * 10], fill=MINT, width=3)
    d.ellipse([120, 216, 136, 230], fill=STEEL_HI, outline=OUTLINE, width=2)

    d.polygon([(60, 122), (196, 122), (172, 62), (84, 62)], fill=STEEL_LT, outline=OUTLINE, width=3)
    rr(d, [78, 46, 178, 70], 8, STEEL_HI, OUTLINE, 3)
    for x in range(92, 172, 16):
        d.line([x, 50, x, 66], fill=STEEL_DK, width=4)

    puffs = []
    for cx, cy, r in ((104, 30, 18), (132, 16, 22), (162, 32, 16), (128, 44, 14)):
        d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=MINT)
        puffs.append(([cx - r - 6, cy - r - 6, cx + r + 6, cy + r + 6], r))

    gauge(d, 196, 150, 13, 250, MINT)
    return glow(img, puffs, (150, 220, 205, 60), blur=14)


# ================================================================= HYPERBARIC 1x2
def hyperbaric_module():
    """Tall narrow pressure vessel: hoop bands, round hatch, gauge, hose."""
    img, d = canvas(1, 2)

    rr(d, [18, 26, 110, 226], 40, STEEL_LT, OUTLINE, 4)
    rr(d, [26, 34, 102, 218], 34, STEEL, OUTLINE, 2)

    for y in (66, 108, 150, 192):
        rr(d, [14, y - 8, 114, y + 8], 5, STEEL_DK, OUTLINE, 2)
        bolts(d, 22, 106, y, step=20, r=2)

    d.ellipse([38, 92, 90, 144], fill=STEEL_DK, outline=OUTLINE, width=3)
    d.ellipse([48, 102, 80, 134], fill=GLASS, outline=STEEL_HI, width=2)
    d.ellipse([56, 110, 72, 126], fill=TEAL_LT)
    for a in range(0, 360, 90):
        r = math.radians(a + 45)
        d.line([64 + int(math.cos(r) * 20), 118 - int(math.sin(r) * 20),
                64 + int(math.cos(r) * 27), 118 - int(math.sin(r) * 27)],
               fill=STEEL_HI, width=4)

    gauge(d, 64, 52, 15, 300, TEAL_LT)
    rr(d, [46, 220, 82, 246], 5, STEEL_DK, OUTLINE, 3)
    d.arc([28, 226, 100, 260], start=0, end=180, fill=STEEL_LT, width=8)

    return glow(img, [([38, 92, 90, 144], 26)], (118, 214, 196, 50))


# ================================================================= STERILIZER 1x1
def sterilization_emitter():
    """Small pedestal with a nozzle head and four mist jets."""
    img, d = canvas(1, 1)

    rr(d, [40, 78, 88, 116], 7, STEEL_DK, OUTLINE, 3)
    rr(d, [34, 110, 94, 122], 5, STEEL_LT, OUTLINE, 2)
    rr(d, [46, 46, 82, 84], 9, STEEL_LT, OUTLINE, 3)
    d.ellipse([52, 34, 76, 58], fill=STEEL_HI, outline=OUTLINE, width=2)
    d.ellipse([58, 40, 70, 52], fill=MINT)

    jets = []
    for a in (35, 145, 215, 325):
        r = math.radians(a)
        ex = 64 + int(math.cos(r) * 38)
        ey = 46 - int(math.sin(r) * 24)
        d.line([64, 46, ex, ey], fill=MINT, width=5)
        d.ellipse([ex - 7, ey - 7, ex + 7, ey + 7], fill=MINT)
        jets.append(([ex - 11, ey - 11, ex + 11, ey + 11], 11))

    medical_cross(d, 64, 97, 16, MINT)
    return glow(img, jets, (150, 220, 205, 70), blur=9)


# ================================================================= gizmos
def gizmo(size=128):
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    return img, ImageDraw.Draw(img)


def gizmo_load():
    img, d = gizmo()
    d.polygon([(64, 8), (86, 40), (72, 40), (72, 58), (56, 58), (56, 40), (42, 40)], fill=PANEL)
    rr(d, [26, 66, 102, 118], 10, GLASS, OUTLINE, 4)
    d.rounded_rectangle([34, 74, 94, 110], radius=7, fill=TEAL)
    person(d, 64, 92, 30)
    return img


def gizmo_occupants():
    img, d = gizmo()
    for i, cx in enumerate((32, 64, 96)):
        rr(d, [cx - 14, 26, cx + 14, 102], 7, GLASS, OUTLINE, 3)
        d.rounded_rectangle([cx - 9, 32, cx + 9, 96], radius=5,
                            fill=TEAL_LT if i == 1 else TEAL)
        person(d, cx, 64, 42)
    return img


def gizmo_toggle():
    img, d = gizmo()
    medical_cross(d, 64, 64, 84, PANEL)
    medical_cross(d, 64, 64, 54, TEAL_LT)
    return img


# ================================================================= preview
def build_preview():
    w, h = 640, 360
    img = Image.new("RGBA", (w, h), (18, 24, 26, 255))
    d = ImageDraw.Draw(img)
    for y in range(h):
        t = y / float(h)
        d.line([0, y, w, y], fill=(int(18 + 16 * t), int(26 + 22 * t), int(28 + 24 * t), 255))

    img.alpha_composite(triage_bay().resize((200, 200), Image.LANCZOS), (16, 18))
    img.alpha_composite(dialysis_unit().resize((186, 124), Image.LANCZOS), (16, 226))
    img.alpha_composite(hyperbaric_module().resize((60, 120), Image.LANCZOS), (212, 230))
    img.alpha_composite(vapor_diffuser().resize((108, 108), Image.LANCZOS), (226, 40))

    try:
        big = ImageFont.truetype("C:/Windows/Fonts/arialbd.ttf", 46)
        small = ImageFont.truetype("C:/Windows/Fonts/arial.ttf", 21)
        tiny = ImageFont.truetype("C:/Windows/Fonts/arial.ttf", 18)
    except OSError:
        big = small = tiny = ImageFont.load_default()

    d.text((356, 44), "MEDBAY", font=big, fill=(118, 214, 196, 255))
    d.line([356, 100, 620, 100], fill=(48, 108, 98, 255), width=3)
    d.text((356, 114), "Treatment without a doctor", font=small, fill=(226, 234, 234, 255))
    for i, line in enumerate([
        "Seven buildings, one ward",
        "Heals, cures, detoxes, rebuilds",
        "Nobody bleeds out waiting",
        "Vitals monitors and IV drips link on",
    ]):
        d.text((356, 152 + i * 26), "- " + line, font=tiny, fill=(168, 182, 182, 255))
    return img.convert("RGB")


def main():
    ensure_dirs()
    builds = [
        ("TriageBay", triage_bay),
        ("DetoxChamber", detox_chamber),
        ("DialysisUnit", dialysis_unit),
        ("RehabFrame", rehab_frame),
        ("VaccinationPod", vaccination_pod),
        ("VaporDiffuser", vapor_diffuser),
        ("HyperbaricModule", hyperbaric_module),
        ("SterilizationEmitter", sterilization_emitter),
    ]
    for name, fn in builds:
        art = fn()
        art.save(os.path.join(BUILDING_DIR, name + ".png"))
        print("  %-24s %s" % (name, art.size))

    gizmo_load().save(os.path.join(GIZMO_DIR, "LoadPatients.png"))
    gizmo_occupants().save(os.path.join(GIZMO_DIR, "Occupants.png"))
    gizmo_toggle().save(os.path.join(GIZMO_DIR, "Toggle.png"))
    build_preview().save(os.path.join(ABOUT_DIR, "Preview.png"))
    print("wrote textures under", ROOT)


if __name__ == "__main__":
    main()
