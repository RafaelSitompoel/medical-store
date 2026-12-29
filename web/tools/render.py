"""Render gambar produk 3D (latar transparan). Jalankan: python tools/render.py [nama ...]
Butuh: pip install bpy pillow"""
import math, os, sys, tempfile
import bpy
from mathutils import Vector
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "public", "images")
TMP = tempfile.mkdtemp()
FONT = "/usr/share/fonts/truetype/dejavu/DejaVuSans%s.ttf"

def lin(h):
    h = h.lstrip("#")
    f = lambda c: c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4
    return tuple(f(int(h[i:i+2], 16) / 255) for i in (0, 2, 4)) + (1,)

def mat(color, rough=0.35, metal=0.0, trans=0.0, coat=0.0, ior=1.45):
    m = bpy.data.materials.new("m"); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = lin(color)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    b.inputs["Transmission Weight"].default_value = trans
    b.inputs["Coat Weight"].default_value = coat
    b.inputs["IOR"].default_value = ior
    return m

def texmat(path, rough=0.4):
    m = mat("#ffffff", rough)
    nt = m.node_tree
    t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(path)
    t.extension = "EXTEND"
    nt.links.new(t.outputs["Color"], nt.nodes["Principled BSDF"].inputs["Base Color"])
    return m

def label(title, sub, color, w=1024, h=640, foot="SehatKita", mw=0.5, cx=0.5):
    im = Image.new("RGB", (w, h), "white"); d = ImageDraw.Draw(im)
    d.rectangle([0, 0, w, h*0.16], fill=color)
    d.rectangle([0, h*0.84, w, h], fill=color)
    def text(y, s, size, fill, bold=True):
        while True:
            f = ImageFont.truetype(FONT % ("-Bold" if bold else ""), size)
            if d.textlength(s, font=f) <= w*mw or size < 20: break
            size -= 4
        d.text((w*cx, y), s, font=f, fill=fill, anchor="mm")
    text(h*0.08, "✚ " + foot, int(h*0.085), "white")
    lines = title.split("|")
    for i, s in enumerate(lines):
        text(h*(0.37 if len(lines) > 1 else 0.44) + i*h*0.17, s, int(h*0.16), "#0b2a4a")
    text(h*0.73, sub, int(h*0.08), color)
    p = os.path.join(TMP, f"l{len(os.listdir(TMP))}.png"); im.save(p); return p

def link(o, m=None, smooth=True, bevel=0.0):
    if o.name not in bpy.context.scene.collection.objects:
        bpy.context.scene.collection.objects.link(o)
    if m: o.data.materials.clear(); o.data.materials.append(m)
    if bevel:
        md = o.modifiers.new("b", "BEVEL"); md.width = bevel; md.segments = 6
        md.limit_method = "ANGLE"
    if smooth and o.type == "MESH":
        o.data.shade_smooth()
        o.data.set_sharp_from_angle(angle=math.radians(45))
    return o

def mesh(name, verts, faces, uvs=None):
    me = bpy.data.meshes.new(name); me.from_pydata(verts, [], faces); me.update()
    if uvs:
        layer = me.uv_layers.new()
        i = 0
        for f in uvs:
            for uv in f: layer.data[i].uv = uv; i += 1
    return bpy.data.objects.new(name, me)

def lathe(profile, m, seg=96, loc=(0, 0, 0)):
    """profile = [(radius, z), ...] dari bawah ke atas"""
    V, F = [], []
    for r, z in profile:
        for i in range(seg):
            a = 2*math.pi*i/seg
            V.append((r*math.cos(a), r*math.sin(a), z))
    for k in range(len(profile)-1):
        for i in range(seg):
            j = (i+1) % seg
            F.append((k*seg+i, k*seg+j, (k+1)*seg+j, (k+1)*seg+i))
    F.append(tuple(reversed(range(seg))))
    F.append(tuple(range((len(profile)-1)*seg, len(profile)*seg)))
    o = link(mesh("lathe", V, F), m); o.location = loc
    return o

def wrap(r, z0, z1, path, arc=250, loc=(0, 0, 0)):
    """label melengkung yang menghadap kamera (-Y)"""
    n = 64; V, F, U = [], [], []
    for i in range(n+1):
        a = math.radians(-90 - arc/2 + arc*i/n)
        V += [(r*math.cos(a), r*math.sin(a), z0), (r*math.cos(a), r*math.sin(a), z1)]
    for i in range(n):
        F.append((2*i, 2*i+2, 2*i+3, 2*i+1))
        u0, u1 = i/n, (i+1)/n
        U.append([(u0, 0), (u1, 0), (u1, 1), (u0, 1)])
    o = link(mesh("label", V, F, U), texmat(path)); o.location = loc
    return o

def rbox(size, m, loc=(0, 0, 0), bevel=0.08, rot=(0, 0, 0)):
    x, y, z = (s/2 for s in size)
    V = [(i*x, j*y, k*z) for i in (-1, 1) for j in (-1, 1) for k in (-1, 1)]
    F = [(0,1,3,2), (4,6,7,5), (0,4,5,1), (2,3,7,6), (0,2,6,4), (1,5,7,3)]
    o = link(mesh("box", V, F), m, bevel=bevel); o.location = loc; o.rotation_euler = rot
    return o

def decal(w, h, path, loc, rot=(0, 0, 0)):
    V = [(-w/2, 0, -h/2), (w/2, 0, -h/2), (w/2, 0, h/2), (-w/2, 0, h/2)]
    o = link(mesh("decal", V, [(0,1,2,3)], [[(0,0),(1,0),(1,1),(0,1)]]), texmat(path), smooth=False)
    o.location = loc; o.rotation_euler = rot
    return o

def tube(points, radius, m):
    c = bpy.data.curves.new("c", "CURVE"); c.dimensions = "3D"; c.bevel_depth = radius
    c.bevel_resolution = 8; c.use_fill_caps = True
    s = c.splines.new("BEZIER"); s.bezier_points.add(len(points)-1)
    for p, co in zip(s.bezier_points, points):
        p.co = co; p.handle_left_type = p.handle_right_type = "AUTO"
    o = bpy.data.objects.new("t", c); link(o, m); return o

def capsule(loc, rot, c1="#0ea5b7", c2="#f8fafc", r=0.17, l=0.34):
    root = bpy.data.objects.new("cap", None); link(root)
    for sign, col in ((-1, c1), (1, c2)):
        prof = [(0.001, 0.0), (r, 0.0), (r, l)]
        prof += [(r*math.cos(t), l + r*math.sin(t)) for t in [math.pi/2*i/12 for i in range(1, 12)]]
        prof += [(0.004, l+r)]
        o = lathe(prof, mat(col, 0.18, coat=0.5), 48)
        if sign < 0: o.rotation_euler = (math.pi, 0, 0)
        o.parent = root
    root.location = loc; root.rotation_euler = rot
    return root

def tablet(loc, rot=(0,0,0), color="#f4f6f8", r=0.24):
    o = lathe([(r*0.7, -0.07), (r, -0.04), (r, 0.04), (r*0.7, 0.07)], mat(color, 0.55), 56)
    o.location = loc; o.rotation_euler = rot
    rbox((r*1.5, 0.018, 0.008), mat("#c3ccd6", 0.7), (0, 0, 0.071), 0.003).parent = o
    return o

def softgel(loc, rot, r=0.16):
    o = lathe([(0.01,-0.3),(r*0.7,-0.26),(r,-0.14),(r,0.14),(r*0.7,0.26),(0.01,0.3)],
              mat("#f2a812", 0.08, trans=0.75, coat=0.6), 48)
    o.location = loc; o.rotation_euler = rot
    s = o.modifiers.new("s", "SUBSURF"); s.levels = 2; s.render_levels = 2
    return o

def bottle(body, cap, title, sub, color, loc=(0,0,0), r=0.8, h=2.0, glass=False):
    x, y, z = loc
    bm = mat(body, 0.06, trans=0.85, coat=0.4) if glass else mat(body, 0.25, coat=0.3)
    lathe([(r*0.9, 0), (r, 0.1), (r, h*0.78), (r*0.95, h*0.85), (r*0.66, h*0.93),
           (r*0.6, h*0.96), (r*0.6, h*1.03)], bm, loc=loc)
    wrap(r*1.006, h*0.17, h*0.70, label(title, sub, color), loc=loc)
    cm = mat(cap, 0.3, coat=0.2)
    lathe([(r*0.68, h*1.0), (r*0.7, h*1.02), (r*0.7, h*1.2), (r*0.64, h*1.23)], cm, loc=loc)
    for i in range(48):
        a = 2*math.pi*i/48
        rbox((0.028, 0.045, h*0.15), cm, (x+r*0.7*math.cos(a), y+r*0.7*math.sin(a), z+h*1.105),
             0.008, (0, 0, a))

def syrup(title, sub, color, loc=(0,0,0), s=1.0):
    lathe([(0.66*s,0),(0.74*s,0.12*s),(0.74*s,1.7*s),(0.68*s,1.9*s),(0.34*s,2.15*s),(0.3*s,2.25*s),(0.3*s,2.55*s)],
          mat("#7a3208", 0.05, trans=0.8, coat=0.5), loc=loc)
    wrap(0.747*s, 0.35*s, 1.55*s, label(title, sub, color), loc=loc)
    lathe([(0.35*s,2.45*s),(0.36*s,2.47*s),(0.36*s,2.8*s),(0.32*s,2.84*s)], mat("#f8fafc", 0.3), loc=loc)

def pump(body, title, sub, color, clear=False):
    lathe([(0.7,0),(0.8,0.12),(0.8,1.9),(0.7,2.15),(0.3,2.3),(0.28,2.45)],
          mat(body, 0.08, trans=0.9) if clear else mat(body, 0.3, coat=0.4))
    wrap(0.806, 0.35, 1.65, label(title, sub, color))
    w = mat("#f8fafc", 0.28)
    lathe([(0.33,2.4),(0.33,2.62),(0.3,2.65)], w)
    lathe([(0.1,2.6),(0.1,2.95)], w)
    rbox((0.62, 0.3, 0.2), w, (-0.14, 0, 3.02), 0.08)
    rbox((0.34, 0.14, 0.12), w, (-0.55, 0, 3.0), 0.05)

def blister(title, sub, color, pill="cap"):
    decal(2.3, 1.45, label(title, sub, color, 1024, 645, mw=0.52, cx=0.3), (-0.7, 0.55, 1.45), (0,0,math.radians(8)))
    rbox((2.34, 0.14, 1.49), mat("#eef2f6", 0.4), (-0.69, 0.63, 1.45), 0.03, (0,0,math.radians(8)))
    root = bpy.data.objects.new("bl", None); link(root)
    rbox((1.7, 0.07, 2.5), mat("#c9d2dc", 0.28, 0.9), (0,0,0), 0.03).parent = root
    for ix in (-0.4, 0.4):
        for k in range(4):
            z = 0.87 - k*0.58
            d = lathe([(0.29,0),(0.27,0.07),(0.2,0.12),(0.01,0.14)], mat("#dbe4ee", 0.25, 0.7), 48)
            d.rotation_euler = (math.pi/2, 0, 0); d.location = (ix, -0.03, z); d.parent = root
            if pill == "cap":
                c = capsule((ix, -0.17, z), (0, math.pi/2, 0), color, "#f8fafc", 0.1, 0.16); c.parent = root
            else:
                t = tablet((ix, -0.17, z), (math.pi/2, 0, 0), pill, 0.2); t.parent = root
    root.location = (0.8, -0.45, 1.25); root.rotation_euler = (0, math.radians(14), math.radians(-14))

def sachets():
    for i, (x, y, rz, ry) in enumerate([(-0.7, 0.4, 14, -10), (0.0, 0.0, 0, 3), (0.7, -0.4, -14, 14)]):
        rot = (0, math.radians(ry), math.radians(rz))
        rbox((1.45, 0.1, 2.1), mat("#dbe5ee", 0.25, 0.8), (x, y, 1.15), 0.045, rot)
        o = decal(1.34, 1.8, label("Oralit", "Garam rehidrasi oral", "#0891b2", 800, 1074, mw=0.8), (x, y-0.056, 1.15), rot)

def jar():
    lathe([(0.95,0),(1.02,0.12),(1.02,1.35),(0.92,1.5),(0.82,1.55),(0.82,1.66)], mat("#f8fafc", 0.22, coat=0.4))
    wrap(1.027, 0.22, 1.25, label("Probiotik", "30 kapsul", "#0d9488"))
    lathe([(0.9,1.62),(0.92,1.65),(0.92,1.98),(0.86,2.02)], mat("#0d9488", 0.3))
    for i, x in enumerate((-0.8, 0.15, 0.95)):
        capsule((x, -1.35, 0.14), (0, math.pi/2, math.radians(30*i-20)), "#0d9488", "#fef3c7", 0.14, 0.2)

def tensimeter():
    w = mat("#f1f5f9", 0.28, coat=0.3)
    rbox((2.2, 0.9, 1.9), w, (-0.45, 0, 0.98), 0.28)
    decal(1.45, 1.15, screen("120\n  78", "mmHg   ♥ 72"), (-0.62, -0.458, 1.17))
    for z, c in ((0.33, "#1266d6"),):
        b = lathe([(0.19,0),(0.19,0.07),(0.15,0.1)], mat(c, 0.3)); b.rotation_euler=(math.pi/2,0,0); b.location=(-0.62,-0.45,z)
    for z in (1.45, 0.95):
        b = lathe([(0.12,0),(0.12,0.05),(0.09,0.08)], mat("#94a3b8", 0.3)); b.rotation_euler=(math.pi/2,0,0); b.location=(0.37,-0.45,z)
    cuff = mat("#1e3a5f", 0.85)
    lathe([(0.62,0),(0.68,0.08),(0.68,1.12),(0.62,1.2)], cuff, loc=(1.35, -0.35, 0))
    wrap(0.686, 0.3, 0.9, label("Manset", "22–32 cm", "#1266d6"), 120, (1.35, -0.35, 0))
    tube([(0.6,0,0.4),(0.95,-0.9,0.12),(1.5,-1.2,0.12),(1.65,-0.8,0.6)], 0.055, mat("#64748b", 0.5))

def screen(big, small, fg="#0b2a4a", bg="#cfe9e4"):
    im = Image.new("RGB", (512, 406), bg); d = ImageDraw.Draw(im)
    lines = big.split("\n")
    size = 130 if len(lines) > 1 else 170
    for i, s in enumerate(lines):
        d.text((440, 90 + i*140 if len(lines) > 1 else 170), s.strip(), font=ImageFont.truetype(FONT % "-Bold", size), fill=fg, anchor="rm")
    d.text((256, 365), small, font=ImageFont.truetype(FONT % "", 40), fill=fg, anchor="mm")
    p = os.path.join(TMP, f"s{len(os.listdir(TMP))}.png"); im.save(p); return p

def thermometer():
    root = bpy.data.objects.new("th", None); link(root)
    parts = [rbox((0.62, 0.36, 2.3), mat("#f8fafc", 0.22, coat=0.4), (0,0,0.45), 0.17),
             rbox((0.64, 0.38, 0.42), mat("#1266d6", 0.3), (0,0,1.5), 0.17),
             decal(0.48, 0.6, screen("36.5", "°C"), (0,-0.185,0.65)),
             lathe([(0.19,-1.35),(0.2,-0.7)], mat("#f8fafc", 0.25)),
             lathe([(0.01,-1.85),(0.08,-1.8),(0.11,-1.35),(0.12,-1.3)], mat("#cbd5e1", 0.15, 1.0))]
    b = lathe([(0.13,0),(0.13,0.05),(0.1,0.08)], mat("#14b8a6", 0.3)); b.rotation_euler=(math.pi/2,0,0); b.location=(0,-0.175,0.05)
    for p in parts + [b]: p.parent = root
    root.rotation_euler = (0, math.radians(35), 0); root.location = (0, 0, 1.8)

def oximeter():
    w = mat("#f8fafc", 0.25, coat=0.4); blue = mat("#1266d6", 0.3, coat=0.3)
    rbox((2.5, 1.25, 0.5), w, (0,0,1.02), 0.24)
    rbox((2.5, 1.25, 0.5), blue, (0,0,0.4), 0.24)
    decal(1.6, 0.9, screen("98", "SpO2 %   ♥ 74", "#67e8f9", "#06121f"), (-0.15, 0, 1.273), (-math.pi/2, 0, 0))
    rbox((0.2, 1.0, 0.75), mat("#334155", 0.7), (1.2, 0, 0.7), 0.08)

def stethoscope():
    black = mat("#14315c", 0.4, coat=0.3); steel = mat("#d5dde6", 0.16, 1.0)
    tube([(-1.0,0.2,3.0),(-0.85,0,2.2),(-0.3,0,1.55),(0,0,1.0),(0.15,-0.1,0.35),(0.9,-0.3,0.25),(1.3,-0.4,0.8)], 0.1, black)
    tube([(1.0,0.2,3.0),(0.85,0,2.2),(0.3,0,1.55),(0,0,1.0)], 0.1, black)
    for s in (-1, 1):
        tube([(s*1.0,0.2,3.0),(s*0.95,0.15,3.35),(s*0.6,0,3.6)], 0.055, steel)
        rbox((0.24,0.2,0.2), black, (s*0.55, 0, 3.62), 0.09)
    head = lathe([(0.5,0),(0.55,0.08),(0.55,0.2),(0.3,0.34),(0.12,0.4)], steel); head.rotation_euler=(math.pi/2,0,0); head.location=(1.32,-0.3,1.1)
    d = lathe([(0.42,0),(0.42,0.015)], mat("#e2e8f0", 0.5)); d.rotation_euler=(math.pi/2,0,0); d.location=(1.32,-0.3,1.1)

def sunscreen():
    n=64; prof=[(0.0,0.62,0.5),(0.3,0.66,0.52),(1.6,0.78,0.36),(2.5,0.86,0.12),(2.8,0.9,0.025)]
    V,F=[],[]
    for z,a,b in prof:
        for i in range(n):
            t=2*math.pi*i/n; V.append((a*math.cos(t), b*math.sin(t), z+0.45))
    for k in range(len(prof)-1):
        for i in range(n):
            j=(i+1)%n; F.append((k*n+i,k*n+j,(k+1)*n+j,(k+1)*n+i))
    F += [tuple(reversed(range(n))), tuple(range((len(prof)-1)*n, len(prof)*n))]
    link(mesh("tube",V,F), mat("#fdba4d", 0.3, coat=0.4))
    lathe([(0.46,0),(0.5,0.04),(0.5,0.46)], mat("#f8fafc", 0.3))
    decal(1.0, 1.25, label("Sunscreen|SPF 30", "50 ml", "#ea580c", 800, 1000, mw=0.85), (0, -0.6, 1.35), (math.radians(-8),0,0))

def maskbox():
    rbox((2.7, 1.3, 1.45), mat("#e0f2fe", 0.45), (-0.1, 0.3, 0.73), 0.07)
    decal(2.45, 1.3, label("Masker Medis", "3 lapis • 50 lembar", "#0284c7", 1200, 637, mw=0.85), (-0.1, -0.357, 0.73))
    blue = mat("#7cc4ee", 0.8)
    for i in range(7):
        rbox((1.4, 0.09, 0.09), blue, (0.95, -1.15, 0.1 + i*0.075), 0.04, (math.radians(18), 0, math.radians(-12)))
    for s in (-1, 1):
        x = 0.95 + s*0.69
        tube([(x,-1.08-s*0.16,0.55),(x+s*0.32,-1.2,0.35),(x,-1.08-s*0.16,0.12)], 0.022, mat("#f8fafc", 0.6))

def p3k():
    rbox((2.8, 1.0, 1.9), mat("#d9343f", 0.3, coat=0.4), (0,0,0.96), 0.25)
    rbox((2.84, 1.04, 0.07), mat("#9f1f29", 0.4), (0,0,1.45), 0.03)
    w = mat("#ffffff", 0.3)
    rbox((0.9, 0.08, 0.3), w, (0,-0.51,0.78), 0.03); rbox((0.3, 0.09, 0.9), w, (0,-0.512,0.78), 0.03)
    tube([(-0.55,0,1.9),(-0.45,0,2.35),(0.45,0,2.35),(0.55,0,1.9)], 0.11, mat("#334155", 0.45))

def gauze():
    w = mat("#f6f3ec", 0.95)
    def roll(loc, r, h, rot):
        root = bpy.data.objects.new("g", None); link(root)
        prof=[(r*0.3,0),(r*0.96,0),(r,0.04),(r,h-0.04),(r*0.96,h),(r*0.3,h)]
        o = lathe(prof, w); o.parent = root
        lathe([(r*0.27,h),(r*0.29,h+0.012)], mat("#94a3b8", 0.8)).parent = root
        for k in (0.45, 0.62, 0.79):
            tube([(r*k*math.cos(a), r*k*math.sin(a), h+0.004) for a in [i*math.pi/6 for i in range(13)]], 0.008, mat("#d6d0c2", 0.9)).parent = root
        root.location = loc; root.rotation_euler = rot
    roll((-0.55, 0.3, 0.9), 0.9, 1.0, (math.radians(72), 0, math.radians(-25)))
    roll((0.85, -0.5, 0), 0.7, 0.85, (0,0,0))
    wrap(0.705, 0.2, 0.65, label("Kasa Gulung", "5 cm × 4 m", "#1266d6"), 170, (0.85,-0.5,0))

def cross():
    m = mat("#10b981", 0.15, coat=0.7)
    rbox((2.0, 0.55, 0.66), m, (0,0,1), 0.2); rbox((0.66, 0.57, 2.0), m, (0,0,1), 0.2)

def scatter():
    tablet((-0.7,0,0.5), (math.radians(65),math.radians(20),0), r=0.5)
    tablet((0.8,0.2,1.5), (math.radians(100),math.radians(-30),0), "#7dd3fc", 0.42)

def big_capsule():
    capsule((0,0,1), (math.radians(10), math.radians(50), 0), "#1266d6", "#f8fafc", 0.45, 0.8)

def softgels():
    softgel((-0.4,0,0.6), (math.radians(20),math.radians(60),0), 0.22)
    softgel((0.4,0.1,1.1), (math.radians(-20),math.radians(-40),0), 0.2)
    softgel((0.1,-0.3,0.2), (0,math.radians(90),math.radians(30)), 0.18)

def pills(items):
    for x, y, c in items: capsule((x, y, 0.16), (0, math.pi/2, x*1.3), c, "#f8fafc", 0.15, 0.2)

def vit(title, sub, color, body, cap, pill_color, glass=False):
    def build():
        bottle(body, cap, title, sub, color, glass=glass)
        pills([(-0.75, -1.15, pill_color), (0.65, -1.2, pill_color)])
        tablet((0.05, -1.35, 0.08), color="#fde68a" if color == "#ea580c" else "#f4f6f8", r=0.22)
    return build

def omega():
    bottle("#f8fafc", "#0b2a4a", "Omega-3", "60 softgel", "#1d4ed8")
    for i, x in enumerate((-0.9, -0.1, 0.8)):
        softgel((x, -1.25, 0.17), (0, math.pi/2, i*0.8-0.6))

MODELS = {
    "paracetamol": lambda: blister("Paracetamol|500 mg", "Tablet", "#1266d6", "#f8fafc"),
    "antasida": lambda: syrup("Antasida", "Suspensi 60 ml", "#0d9488"),
    "obat-batuk": lambda: syrup("Sirup Batuk", "100 ml", "#7c3aed"),
    "oralit": sachets,
    "vitamin-c": vit("Vitamin C|500 mg", "30 tablet", "#ea580c", "#f59e0b", "#f8fafc", "#f59e0b"),
    "vitamin-d3": vit("Vitamin D3|1000 IU", "60 kapsul", "#ca8a04", "#f8fafc", "#eab308", "#eab308"),
    "multivitamin": vit("Multi|vitamin", "30 kapsul", "#1266d6", "#1d4f91", "#f8fafc", "#1266d6"),
    "omega-3": omega,
    "probiotik": jar,
    "zinc": vit("Zinc|10 mg", "30 tablet", "#475569", "#7a3208", "#f8fafc", "#94a3b8", True),
    "tensimeter": tensimeter,
    "termometer": thermometer,
    "oximeter": oximeter,
    "stetoskop": stethoscope,
    "lotion": lambda: pump("#fce7f3", "Body Lotion", "Pelembap 250 ml", "#db2777"),
    "hand-sanitizer": lambda: pump("#c7f0f7", "Hand|Sanitizer", "250 ml", "#0891b2", True),
    "sunscreen": sunscreen,
    "masker": maskbox,
    "p3k": p3k,
    "kasa": gauze,
    "amoxicillin": lambda: blister("Amoxicillin|500 mg", "Obat keras • resep dokter", "#b91c1c", "cap"),
    "amlodipine": lambda: blister("Amlodipine|5 mg", "Obat keras • resep dokter", "#b91c1c", "#f8fafc"),
    "cross": cross, "tablets": scatter, "capsule": big_capsule, "softgels": softgels,
}

def render(name):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MODELS[name]()
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.samples = 48; sc.cycles.use_denoising = True
    sc.render.film_transparent = True
    sc.cycles.film_transparent_glass = False
    sc.render.resolution_x = sc.render.resolution_y = 720
    sc.render.image_settings.file_format = "WEBP"
    sc.render.image_settings.color_mode = "RGBA"
    sc.render.image_settings.quality = 90
    sc.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
    bg = w.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = (0.8, 0.86, 0.95, 1); bg.inputs["Strength"].default_value = 0.55
    for loc, power, size in (((-4,-5,7), 420, 3), ((6,-2,3), 160, 4), ((2,5,5), 300, 2)):
        l = bpy.data.lights.new("a", "AREA"); l.energy = power; l.size = size
        o = bpy.data.objects.new("a", l); link(o); o.location = loc
        o.rotation_euler = (Vector((0,0,1)) - Vector(loc)).to_track_quat("-Z","Y").to_euler()
    cam = bpy.data.cameras.new("c"); cam.lens = 90
    co = bpy.data.objects.new("c", cam); link(co); sc.camera = co
    bpy.context.view_layer.update()
    pts = [o.matrix_world @ Vector(c) for o in sc.objects if o.type in ("MESH","CURVE") for c in o.bound_box]
    centre = Vector([(min(p[i] for p in pts) + max(p[i] for p in pts))/2 for i in range(3)])
    el = math.radians(52 if name == "oximeter" else 14)
    direction = Vector((0.12, -math.cos(el), math.sin(el))).normalized()
    q = direction.to_track_quat("Z", "Y"); co.rotation_euler = q.to_euler()
    right, up = q @ Vector((1,0,0)), q @ Vector((0,1,0))
    t = 18/90 * 0.9
    dist = max(max(abs((p-centre).dot(right)), abs((p-centre).dot(up)))/t + (p-centre).dot(direction) for p in pts)
    co.location = centre + direction*dist
    sc.render.filepath = os.path.join(OUT, name + ".webp")
    bpy.ops.render.render(write_still=True)
    print("OK", name, flush=True)

if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    for n in (sys.argv[1:] or MODELS): render(n)
