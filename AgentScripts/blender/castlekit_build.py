# Castle kit generator for Traitor in the Castle (Blender 4.x/5.x).
# Run inside Blender: exec(open(r"E:\UnityProjects\Art\castlekit_build.py").read())
# Every piece is built procedurally from chunky bevelled blocks, UV-mapped onto one
# shared 4x4 palette texture (see Docs/ArtStyle.md in the Unity project).
import bpy, bmesh, math, random, os
from mathutils import Vector, Matrix, Euler

ART_DIR = r"E:\UnityProjects\Art"
PAL_PATH = os.path.join(ART_DIR, "CastlePalette.png")

NAMES = ["stone", "stone2", "trim", "wood", "wood2", "iron", "gold", "moss",
         "red", "blue", "fire", "fire2", "water", "rope", "stone3", "mortar"]
HEX = ["9c9289", "a99f94", "77716b", "8c5a34", "5e3b22", "3b3a3f", "e0ac38", "666b45",
       "bf3b3b", "3d63b8", "ff8a24", "ffd34d", "24506b", "b4824e", "8f877e", "57524d"]
S = {n: i for i, n in enumerate(NAMES)}


def uv_of(k):
    return ((k % 4 + 0.5) / 4.0, (k // 4 + 0.5) / 4.0)


# ------------------------------------------------------------------ palette + material
def make_palette():
    os.makedirs(ART_DIR, exist_ok=True)
    old = bpy.data.images.get("CastlePalette")
    if old:
        bpy.data.images.remove(old)
    N = 64
    img = bpy.data.images.new("CastlePalette", N, N, alpha=False)
    px = [0.0] * (N * N * 4)
    for y in range(N):
        for x in range(N):
            h = HEX[(y // 16) * 4 + x // 16]
            i = (y * N + x) * 4
            px[i:i + 4] = [int(h[0:2], 16) / 255, int(h[2:4], 16) / 255, int(h[4:6], 16) / 255, 1.0]
    img.pixels[:] = px
    img.filepath_raw = PAL_PATH
    img.file_format = 'PNG'
    img.save()
    return img


def sock(node, ident):
    return next(s for s in node.inputs if s.identifier == ident)


def make_mat(name, img, emission=0.0):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    out = nt.nodes.new('ShaderNodeOutputMaterial')
    bsdf = nt.nodes.new('ShaderNodeBsdfPrincipled')
    tex = nt.nodes.new('ShaderNodeTexImage')
    tex.image = img
    tex.interpolation = 'Closest'
    nt.links.new(tex.outputs[0], sock(bsdf, 'Base Color'))
    sock(bsdf, 'Roughness').default_value = 0.85
    if emission > 0:
        nt.links.new(tex.outputs[0], sock(bsdf, 'Emission Color'))
        sock(bsdf, 'Emission Strength').default_value = emission
    nt.links.new(bsdf.outputs[0], out.inputs[0])
    return m


# ------------------------------------------------------------------ geometry helpers
XF = Matrix.Identity(4)   # current placement transform (used for rotated sub-assemblies)


class Frame:
    """A 2D drawing plane (u, v) with normal n, placed with the current XF."""
    def __init__(s, o, u, v, n):
        R = XF.to_3x3()
        s.o, s.u, s.v, s.n = XF @ Vector(o), R @ Vector(u), R @ Vector(v), R @ Vector(n)

    def p(s, a, b, w=0.0):
        return s.o + s.u * a + s.v * b + s.n * w


def hull_bm(points):
    bm = bmesh.new()
    vs = [bm.verts.new(p) for p in points]
    r = bmesh.ops.convex_hull(bm, input=vs, use_existing_faces=False)
    junk = list({g for g in r['geom_interior'] + r['geom_unused'] if isinstance(g, bmesh.types.BMVert)})
    if junk:
        bmesh.ops.delete(bm, geom=junk, context='VERTS')
    bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(0.5), verts=list(bm.verts), edges=list(bm.edges))
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    return bm


def cbox(center, size, b, rot=(0, 0, 0), jit=0.0):
    """Chamfered (soft-bevelled) box, optionally with jittered corners for a hand-made look."""
    M = XF @ Matrix.Translation(Vector(center)) @ Euler(rot).to_matrix().to_4x4()
    hx, hy, hz = size[0] / 2, size[1] / 2, size[2] / 2
    pts = []
    for sx in (-1, 1):
        for sy in (-1, 1):
            for sz in (-1, 1):
                j = Vector([random.uniform(-jit, jit) for _ in range(3)]) if jit else Vector()
                pts += [Vector((sx * hx, sy * (hy - b), sz * (hz - b))) + j,
                        Vector((sx * (hx - b), sy * hy, sz * (hz - b))) + j,
                        Vector((sx * (hx - b), sy * (hy - b), sz * hz)) + j]
    return hull_bm([M @ p for p in pts])


def hull_pts(points):
    return hull_bm([XF @ Vector(p) for p in points])


def inset2d(pts, b):
    pts = [Vector(p) for p in pts]
    n = len(pts)
    c = sum(pts, Vector((0, 0))) / n
    lines = []
    for i in range(n):
        a, e = pts[i], pts[(i + 1) % n]
        d = (e - a).normalized()
        nn = Vector((-d.y, d.x))
        if nn.dot(c - a) < 0:
            nn = -nn
        lines.append((a + nn * b, d))
    out = []
    for i in range(n):
        p1, d1 = lines[i - 1]
        p2, d2 = lines[i]
        den = d1.x * d2.y - d1.y * d2.x
        if abs(den) < 1e-6:
            out.append(p2)
            continue
        t = ((p2.x - p1.x) * d2.y - (p2.y - p1.y) * d2.x) / den
        out.append(p1 + d1 * t)
    return out


def tile(fr, pts, depth, b, jit=0.0):
    """Open-backed bevelled stone/plank stuck onto a surface (back face is dropped on add)."""
    P = []
    for (a, c) in pts:
        P.append(fr.p(a, c, 0))
        P.append(fr.p(a, c, depth - b))
    for q in inset2d(pts, b):
        P.append(fr.p(q.x + random.uniform(-jit, jit), q.y + random.uniform(-jit, jit),
                      depth + random.uniform(-jit, jit)))
    return hull_bm(P)


def prism(fr, polys, w0, w1):
    """Extrude a set of convex 2D polygons (sharing vertices) into one closed solid."""
    bm = bmesh.new()
    cache = {}

    def key(p):
        return (round(p[0], 4), round(p[1], 4))

    def V(p, w):
        k = key(p) + (w,)
        if k not in cache:
            cache[k] = bm.verts.new(fr.p(p[0], p[1], w))
        return cache[k]

    edges = {}
    for poly in polys:
        bm.faces.new([V(p, w1) for p in poly])
        bm.faces.new([V(p, w0) for p in reversed(poly)])
        for i in range(len(poly)):
            a, e = poly[i], poly[(i + 1) % len(poly)]
            edges.setdefault(tuple(sorted([key(a), key(e)])), []).append((a, e))
    for lst in edges.values():
        if len(lst) == 1:
            a, e = lst[0]
            bm.faces.new([V(a, w0), V(e, w0), V(e, w1), V(a, w1)])
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    return bm


def lathe(center, prof, segs, closed=False, phase=0.0, rot=None, cap_ends=True):
    """Surface of revolution around local Z. prof = [(r, z)]. rot = extra rotation matrix."""
    M = XF @ Matrix.Translation(Vector(center)) @ (rot.to_4x4() if rot else Matrix.Identity(4))
    bm = bmesh.new()
    angs = [phase + 2 * math.pi * i / segs for i in range(segs)]
    rings = []
    for (r, z) in prof:
        if r < 1e-5:
            rings.append([bm.verts.new(M @ Vector((0, 0, z)))])
        else:
            rings.append([bm.verts.new(M @ Vector((r * math.cos(a), r * math.sin(a), z))) for a in angs])
    n = len(prof)
    for i in range(n if closed else n - 1):
        A, B = rings[i], rings[(i + 1) % n]
        for j in range(segs):
            k = (j + 1) % segs
            if len(A) == 1 and len(B) == 1:
                continue
            if len(A) == 1:
                bm.faces.new([A[0], B[k], B[j]])
            elif len(B) == 1:
                bm.faces.new([A[j], A[k], B[0]])
            else:
                bm.faces.new([A[j], A[k], B[k], B[j]])
    if not closed and cap_ends:
        for R in (rings[0], rings[-1]):
            if len(R) > 2:
                bm.faces.new(R)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    return bm


class Part:
    def __init__(s, name):
        s.name = name
        s.bm = bmesh.new()
        s.uv = s.bm.loops.layers.uv.new("UVMap")
        s.solids = []

    def solid(s, mn, mx):
        s.solids.append(('box', Vector(mn), Vector(mx)))

    def solid_fn(s, fn):
        s.solids.append(('fn', fn))

    def inside(s, c, eps=1e-3):
        for sd in s.solids:
            if sd[0] == 'box':
                if all(sd[1][i] - eps <= c[i] <= sd[2][i] + eps for i in range(3)):
                    return True
            elif sd[1](c):
                return True
        return False

    def add(s, bm, sw, drop=(), cull=True, tol=0.05):
        drops = set()
        for d in drop:
            d = Vector(d)
            mx = max(v.co.dot(d) for v in bm.verts)
            for f in bm.faces:
                if f.normal.dot(d) > 0.99 and f.calc_center_median().dot(d) > mx - tol:
                    drops.add(f)
        vmap = {}
        for f in bm.faces:
            if f in drops:
                continue
            c = f.calc_center_median()
            if cull and s.inside(c):
                continue
            vs = []
            for v in f.verts:
                if v not in vmap:
                    vmap[v] = s.bm.verts.new(v.co)
                vs.append(vmap[v])
            nf = s.bm.faces.new(vs)
            k = sw(f) if callable(sw) else sw
            uv = uv_of(S[k] if isinstance(k, str) else k)
            for l in nf.loops:
                l[s.uv].uv = uv
        bm.free()

    def build(s, mat, coll, loc=(0, 0, 0), parent=None):
        old = bpy.data.objects.get(s.name)
        if old:
            bpy.data.objects.remove(old, do_unlink=True)
        oldm = bpy.data.meshes.get(s.name)
        if oldm:
            bpy.data.meshes.remove(oldm)
        bmesh.ops.remove_doubles(s.bm, verts=list(s.bm.verts), dist=1e-5)
        me = bpy.data.meshes.new(s.name)
        s.bm.to_mesh(me)
        s.bm.free()
        ob = bpy.data.objects.new(s.name, me)
        coll.objects.link(ob)
        me.materials.append(mat)
        ob.location = loc
        if parent:
            ob.parent = parent
        return ob


def pick_stone():
    return random.choice(['stone', 'stone', 'stone2', 'stone3'])


def moss_patch(part, fr, cx, cy, sx, sy):
    """Small irregular muted-olive moss patch stuck onto a surface frame."""
    pts = []
    for i in range(6):
        a = 2 * math.pi * i / 6 + random.uniform(-0.25, 0.25)
        r = random.uniform(0.7, 1.0)
        pts.append((cx + math.cos(a) * sx * r, cy + math.sin(a) * sy * r))
    part.add(tile(fr, pts, 0.065, 0.016, 0.004), 'moss', drop=[-fr.n], tol=0.001, cull=False)


# ------------------------------------------------------------------ walls
TOP = 3.3          # top of the wall body; caps sit above it up to ~3.5
SLAB = 0.23        # half thickness of the mortar core
TD = 0.07          # stone tile depth (core 0.46 + 2 * 0.07 = 0.6 m wall)
ROWS = [(0.0, 0.62), (0.62, 1.28), (1.28, 1.96), (1.96, 2.64), (2.64, TOP)]
GAP = 0.06
MOSS = 0.22        # chance a bottom-row stone gets a moss patch


def courses(x0, x1, rows, wmin, wmax, gap, blocked=lambda z0, z1: []):
    rects = []
    for (z0, z1) in rows:
        ivs = [(x0, x1)]
        for (ba, bb) in blocked(z0, z1):
            new = []
            for (a, b) in ivs:
                if bb <= a or ba >= b:
                    new.append((a, b))
                    continue
                if ba > a:
                    new.append((a, ba))
                if bb < b:
                    new.append((bb, b))
            ivs = new
        for (a, b) in ivs:
            x = a
            while b - x > 0.22:
                w = random.uniform(wmin, wmax)
                if b - (x + w) < wmin * 0.6:
                    w = b - x
                rects.append((x + gap / 2, z0 + gap / 2, x + w - gap / 2, z1 - gap / 2))
                x += w
    return rects


def arch(cx, spring, rx, ry, n):
    return [(cx - rx * math.cos(math.pi * i / n), spring + ry * math.sin(math.pi * i / n)) for i in range(n + 1)]


def wall_into(part, L, x0=0.0, opening=None, caps=True, top=TOP, rows=ROWS, crenel=False, wmin=0.75, wmax=1.35):
    """Wall body along +X from x0..L, centred on y=0.
    opening: None | (kind 'door'|'window', cx, R or (rx, ry), spring, sill, nseg, ring)."""
    polys, blocked, vous = [], (lambda z0, z1: []), []
    if opening is None:
        polys = [[(x0, 0), (L, 0), (L, top), (x0, top)]]
    else:
        kind, cx, R, spring, sill, nseg, ring = opening
        rx, ry = R if isinstance(R, tuple) else (R, R)
        A = arch(cx, spring, rx, ry, nseg)
        lintel = [[A[i], A[i + 1], (A[i + 1][0], top), (A[i][0], top)] for i in range(nseg)]
        l, r = cx - rx, cx + rx
        if kind == 'door':
            polys = [[(x0, 0), (l, 0), (l, spring), (l, top), (x0, top)],
                     [(r, 0), (L, 0), (L, top), (r, top), (r, spring)]] + lintel
        else:
            polys = [[(x0, 0), (l, 0), (l, sill), (l, spring), (l, top), (x0, top)],
                     [(l, 0), (r, 0), (r, sill), (l, sill)],
                     [(r, 0), (L, 0), (L, top), (r, top), (r, spring), (r, sill)]] + lintel
        Rx, Ry = rx + ring, ry + ring

        def blocked(z0, z1):
            hw = 0.0
            lo = 0.0 if kind == 'door' else sill - 0.02
            if z1 > lo and z0 < spring:
                hw = rx + 0.02
            dz = max(z0 - spring, 0.0)
            if z1 > spring and dz < Ry:
                hw = max(hw, Rx * math.sqrt(1 - (dz / Ry) ** 2) + 0.03)
            return [(cx - hw, cx + hw)] if hw > 0 else []
        nv = nseg - 1 if kind == 'door' else 5
        pt = lambda k, t: (cx - (rx + k) * math.cos(t), spring + (ry + k) * math.sin(t))
        for i in range(nv):
            ta, tb = math.pi * i / nv, math.pi * (i + 1) / nv
            d = (GAP / 2) / max(rx, ry) * 1.6
            a0 = ta + (d if i else 0.0)
            b0 = tb - (d if i < nv - 1 else 0.0)
            vous.append([pt(0.03, a0), pt(ring, a0), pt(ring, b0), pt(0.03, b0)])
        if kind == 'window':
            part.solid((cx - rx - 0.1, -0.35, sill), (cx + rx + 0.1, 0.35, sill + 0.1))

    # mortar core
    fr = Frame((0, -SLAB, 0), (1, 0, 0), (0, 0, 1), (0, 1, 0))
    part.add(prism(fr, polys, 0, 2 * SLAB), 'mortar', drop=[(0, 0, -1)], tol=0.001)
    # stone faces, front and back
    for side in (-1, 1):
        fs = Frame((0, side * SLAB, 0), (1, 0, 0), (0, 0, 1), (0, side, 0))
        for (xa, za, xb, zb) in courses(x0 + 0.03, L - 0.03, rows, wmin, wmax, GAP, blocked):
            d = TD + random.uniform(-0.012, 0.012)
            part.add(tile(fs, [(xa, za), (xb, za), (xb, zb), (xa, zb)], d, 0.045, 0.015),
                     pick_stone(), drop=[-fs.n], tol=0.001)
            if za < 0.1 and random.random() < MOSS:
                fm = Frame((0, side * (SLAB + d - 0.035), 0), (1, 0, 0), (0, 0, 1), (0, side, 0))
                sx, sy = random.uniform(0.11, 0.2), random.uniform(0.07, 0.12)
                lo_x, hi_x = xa + sx + 0.05, xb - sx - 0.05
                moss_patch(part, fm, random.uniform(lo_x, max(lo_x, hi_x)), za + sy + 0.02, sx, sy)
        for q in vous:
            part.add(tile(fs, q, TD + 0.02, 0.035, 0.008), 'trim', drop=[-fs.n], tol=0.001)
    if opening is not None and opening[0] == 'window':
        _, cx, R, spring, sill, _, _ = opening
        part.add(cbox((cx, 0, sill + 0.05), (2 * R + 0.2, 0.7, 0.1), 0.03), 'trim', drop=[(0, 0, -1)], cull=False)
    # chunky, slightly crooked cap stones (or crenellations)
    if caps:
        x, k = x0 + 0.02, 0
        while L - 0.02 - x > 0.25:
            w = random.uniform(0.6, 1.0) if not crenel else 0.75
            if L - 0.02 - (x + w) < 0.45:
                w = L - 0.02 - x
            h = random.uniform(0.13, 0.26) if not crenel else (0.55 if k % 2 == 0 else 0.16) + random.uniform(-0.03, 0.03)
            part.add(cbox((x + w / 2, 0, top + h / 2), (w - 0.04, 0.68, h), 0.05,
                          rot=(0, random.uniform(-0.04, 0.04), 0), jit=0.012),
                     random.choice(['trim', 'stone3', 'trim']), drop=[(0, 0, -1)])
            x += w
            k += 1


def build_wall(name, L, opening=None, **kw):
    p = Part(name)
    wall_into(p, L, 0.0, opening, **kw)
    return p


def build_archway_wide():
    """6 m wide gate front with a 4 m wide x 3 m tall basket arch and a raised, crenellated top."""
    top = 4.2
    rows = ROWS[:-1] + [(2.64, 3.42), (3.42, top)]
    return build_wall("Wall_Archway_Wide", 6.0, ('door', 3.0, (2.0, 1.15), 1.85, 0.0, 12, 0.42),
                      top=top, rows=rows, crenel=True)


def build_portcullis():
    """Iron portcullis for Wall_Archway_Wide: ~4 m wide x 3 m tall, pivot bottom-centre, in the XZ plane."""
    p = Part("Gate_Portcullis")
    W, H, n = 3.9, 3.0, 9
    xs = [-W / 2 + 0.06 + i * (W - 0.12) / (n - 1) for i in range(n)]
    for x in xs:
        p.add(cbox((x, 0, 0.12 + (H - 0.12) / 2), (0.09, 0.09, H - 0.12), 0.015), 'iron', drop=[(0, 0, -1)], cull=False)
        p.add(hull_pts([(x + sx * 0.045, sy * 0.045, 0.12) for sx in (-1, 1) for sy in (-1, 1)] + [(x, 0, 0.0)]), 'iron', drop=[(0, 0, 1)], cull=False)
    for z in (0.55, 1.3, 2.05, 2.8):
        p.add(cbox((0, 0, z), (W, 0.07, 0.11), 0.015), 'iron', cull=False)
    for x in xs[1:-1:2]:
        p.add(cbox((x, 0, 2.8), (0.14, 0.14, 0.14), 0.03), 'gold', cull=False)
    return p


def build_corner():
    global XF
    p = Part("Wall_Corner")
    P = 0.37
    # corner post with a cap (quoin stones on the two outer faces)
    p.solid((-P - 0.07, -P - 0.07, 3.62), (P + 0.07, P + 0.07, 3.8))
    p.add(cbox((0, 0, 1.81), (2 * P, 2 * P, 3.62), 0.05), 'trim', drop=[(0, 0, -1)])
    p.add(cbox((0, 0, 3.71), (2 * P + 0.14, 2 * P + 0.14, 0.18), 0.05, jit=0.01), 'stone3', drop=[(0, 0, -1)], cull=False)
    p.solids.clear()
    rows = ROWS + [(TOP, 3.6)]
    for (o, u, n) in (((-P, -P, 0), (0, 1, 0), (-1, 0, 0)), ((P, -P, 0), (-1, 0, 0), (0, -1, 0))):
        fs = Frame(o, u, (0, 0, 1), n)
        for k, (za, zb) in enumerate(rows):
            a, b = (0.03, 2 * P - 0.03)
            p.add(tile(fs, [(a, za + 0.03), (b, za + 0.03), (b, zb - 0.03), (a, zb - 0.03)], TD + 0.01, 0.035, 0.01),
                  'stone2' if k % 2 else 'stone', drop=[-fs.n], tol=0.001)
    # two arms (along +X, and along +Y = the X arm rotated 90 degrees)
    wall_into(p, 4.0, P, wmin=0.95, wmax=1.5)
    XF = Matrix.Rotation(math.pi / 2, 4, 'Z')
    wall_into(p, 4.0, P, wmin=0.95, wmax=1.5)
    XF = Matrix.Identity(4)
    return p




def build_corner_post():
    """Square corner post for wall junctions where the 4 m Wall_Corner arms do not fit."""
    p = Part("Wall_CornerPost")
    P = 0.37
    p.solid((-P - 0.07, -P - 0.07, 3.62), (P + 0.07, P + 0.07, 3.8))
    p.add(cbox((0, 0, 1.81), (2 * P, 2 * P, 3.62), 0.05), 'trim', drop=[(0, 0, -1)])
    p.add(cbox((0, 0, 3.71), (2 * P + 0.14, 2 * P + 0.14, 0.18), 0.05, jit=0.01), 'stone3', drop=[(0, 0, -1)], cull=False)
    p.solids.clear()
    rows = ROWS + [(TOP, 3.6)]
    faces = (((-P, -P, 0), (0, 1, 0), (-1, 0, 0)), ((P, -P, 0), (-1, 0, 0), (0, -1, 0)),
             ((P, P, 0), (0, -1, 0), (1, 0, 0)), ((-P, P, 0), (1, 0, 0), (0, 1, 0)))
    for f, (o, u, n) in enumerate(faces):
        fs = Frame(o, u, (0, 0, 1), n)
        for k, (za, zb) in enumerate(rows):
            a, b = (0.03, 2 * P - 0.03)
            p.add(tile(fs, [(a, za + 0.03), (b, za + 0.03), (b, zb - 0.03), (a, zb - 0.03)], TD + 0.01, 0.035, 0.01),
                  'stone2' if (k + f) % 2 else 'stone', drop=[-fs.n], tol=0.001)
    return p

# ------------------------------------------------------------------ floors
def build_floor(name, wood=False):
    p = Part(name)
    bm = bmesh.new()
    vs = [bm.verts.new(v) for v in ((0, 0, -0.05), (4, 0, -0.05), (4, 4, -0.05), (0, 4, -0.05))]
    bm.faces.new(vs)
    p.add(bm, 'wood2' if wood else 'mortar', cull=False)
    fr = Frame((0, 0, -0.05), (1, 0, 0), (0, 1, 0), (0, 0, 1))
    if wood:
        rows = [(i * 0.5, (i + 1) * 0.5) for i in range(8)]
        rects = courses(0.0, 4.0, rows, 1.3, 2.9, 0.035)
        for (xa, ya, xb, yb) in rects:
            p.add(tile(fr, [(xa, ya), (xb, ya), (xb, yb), (xa, yb)], 0.05, 0.014, 0.004),
                  random.choice(["wood", "wood", "wood", "rope"]) if random.random() < 0.85 else "wood2", drop=[-fr.n], tol=0.001)
    else:
        y, rows = 0.0, []
        while 4.0 - y > 0.01:
            h = random.uniform(0.85, 1.3)
            if 4.0 - (y + h) < 0.7:
                h = 4.0 - y
            rows.append((y, y + h))
            y += h
        for (xa, ya, xb, yb) in courses(0.0, 4.0, rows, 0.8, 1.45, 0.07):
            p.add(tile(fr, [(xa, ya), (xb, ya), (xb, yb), (xa, yb)], 0.05, 0.022, 0.009),
                  pick_stone(), drop=[-fr.n], tol=0.001)
            if random.random() < 0.12:
                fm = Frame((0, 0, -0.035), (1, 0, 0), (0, 1, 0), (0, 0, 1))
                sx, sy = random.uniform(0.08, 0.16), random.uniform(0.06, 0.12)
                moss_patch(p, fm, random.choice([xa + sx + 0.04, xb - sx - 0.04]), random.choice([ya + sy + 0.04, yb - sy - 0.04]), sx, sy)
    return p


# ------------------------------------------------------------------ pillar
def build_pillar():
    p = Part("Pillar_Stone")
    p.add(cbox((0, 0, 0.16), (0.92, 0.92, 0.32), 0.07, jit=0.01), 'trim', drop=[(0, 0, -1)])
    p.add(cbox((0, 0, 3.35), (0.88, 0.88, 0.3), 0.07, jit=0.01), 'trim')
    prof = [(0.3, 0.32), (0.325, 0.9), (0.33, 1.55), (0.36, 1.6), (0.36, 1.72), (0.33, 1.77), (0.33, 2.5), (0.31, 3.0), (0.36, 3.12), (0.36, 3.2)]

    def sw(f):
        z = f.calc_center_median().z
        return 'trim' if 1.58 < z < 1.75 or z > 3.0 else ('stone' if z < 1.6 else 'stone2')
    p.add(lathe((0, 0, 0), prof, 12, cap_ends=False), sw)
    return p


# ------------------------------------------------------------------ torch sconce
def build_torch(coll, mat, flame_mat, loc):
    p = Part("Torch_Sconce")
    # back plate (against the wall at y=0, torch points out along -Y)
    p.add(cbox((0, -0.025, 0.22), (0.17, 0.05, 0.44), 0.015), 'iron', drop=[(0, 1, 0)])
    p.add(cbox((0, -0.055, 0.36), (0.05, 0.02, 0.05), 0.008), 'gold', drop=[(0, 1, 0)], cull=False)
    p.add(cbox((0, -0.055, 0.08), (0.05, 0.02, 0.05), 0.008), 'gold', drop=[(0, 1, 0)], cull=False)
    # angled arm
    a, b, t = Vector((0, -0.05, 0.14)), Vector((0, -0.29, 0.36)), 0.03
    p.add(hull_pts([a + Vector((sx * t, 0, sz * t)) for sx in (-1, 1) for sz in (-1, 1)] +
                   [b + Vector((sx * t, 0, sz * t)) for sx in (-1, 1) for sz in (-1, 1)]), 'iron', drop=[(0, 1, 0)])
    # cup
    p.add(lathe((0, -0.3, 0.32), [(0.0, 0.0), (0.05, 0.0), (0.1, 0.07), (0.12, 0.13), (0.0, 0.13)], 8, phase=math.pi / 8), 'iron')
    # wooden handle + wrapped head
    p.add(lathe((0, -0.3, 0.45), [(0.035, 0.0), (0.05, 0.3)], 6, cap_ends=False), 'wood')
    p.add(lathe((0, -0.3, 0.75), [(0.0, 0.0), (0.07, 0.0), (0.075, 0.12), (0.06, 0.15), (0.0, 0.15)], 6), 'wood2')
    ob = p.build(mat, coll, loc)
    # flame: separate mesh, origin at its base so it can stretch/sway from there
    f = Part("Torch_Flame")
    prof = [(0.0, 0.0), (0.08, 0.03), (0.11, 0.1), (0.1, 0.18), (0.07, 0.27), (0.03, 0.36), (0.0, 0.41)]
    f.add(lathe((0, 0, 0), prof, 8), lambda fc: 'fire2' if fc.calc_center_median().z < 0.14 else 'fire')
    fo = f.build(flame_mat, coll, (0, -0.3, 0.88), parent=ob)
    return ob, fo


# ------------------------------------------------------------------ courtyard well
def build_well():
    p = Part("Well_Courtyard")
    SEG = 16
    # core ring (closed), water disc
    p.add(lathe((0, 0, 0), [(1.5, 0.0), (1.5, 0.86), (1.18, 0.86), (1.18, 0.6)], SEG, closed=True, phase=math.pi / SEG), 'mortar', cull=False)
    bm = bmesh.new()
    vs = [bm.verts.new((1.18 * math.cos(math.pi / SEG + 2 * math.pi * i / SEG), 1.18 * math.sin(math.pi / SEG + 2 * math.pi * i / SEG), 0.68)) for i in range(SEG)]
    bm.faces.new(vs)
    p.add(bm, 'water', cull=False)
    # outer stone courses (backs culled inside the core)
    p.solid_fn(lambda c: math.hypot(c.x, c.y) < 1.468 and c.z < 0.87)
    patches = []
    for row, (z0, z1) in enumerate(((0.0, 0.42), (0.45, 0.84))):
        for i in range(SEG):
            a = 2 * math.pi * (i + 0.5 * row) / SEG
            p.add(cbox((1.53 * math.cos(a), 1.53 * math.sin(a), (z0 + z1) / 2), (0.17, 0.555, z1 - z0), 0.045,
                       rot=(0, 0, a), jit=0.008), pick_stone(), drop=[(0, 0, -1)] if row == 0 else ())
            if row == 0 and random.random() < 0.3:
                patches.append(a)
    p.solids.clear()
    for a in patches:
        r = 1.615 - 0.035
        fm = Frame((r * math.cos(a), r * math.sin(a), 0), (-math.sin(a), math.cos(a), 0), (0, 0, 1), (math.cos(a), math.sin(a), 0))
        sx, sy = random.uniform(0.07, 0.13), random.uniform(0.05, 0.08)
        moss_patch(p, fm, random.uniform(-0.12, 0.12), sy + 0.03, sx, sy)
    # rim cap stones
    n = 12
    for i in range(n):
        a0, a1 = 2 * math.pi * i / n + 0.018, 2 * math.pi * (i + 1) / n - 0.018
        h = random.uniform(0.14, 0.19)
        pts = []
        for a in (a0, a1):
            for r in (1.12, 1.66):
                for z in (0.86, 0.86 + h):
                    rr = r + (-0.03 if (z > 0.9 and r > 1.5) else 0) + (0.03 if (z > 0.9 and r < 1.2) else 0)
                    pts.append((rr * math.cos(a), rr * math.sin(a), z + random.uniform(-0.01, 0.01) * (z > 0.9)))
        p.add(hull_pts(pts), random.choice(['trim', 'stone3']), drop=[(0, 0, -1)])
    # small moss patches on the rim
    for i in range(3):
        a = random.uniform(0, 2 * math.pi)
        fm = Frame((1.42 * math.cos(a), 1.42 * math.sin(a), 0.99), (math.cos(a), math.sin(a), 0), (-math.sin(a), math.cos(a), 0), (0, 0, 1))
        moss_patch(p, fm, 0, 0, random.uniform(0.06, 0.1), random.uniform(0.08, 0.13))
    # thin posts, cross beam and a small, high roof (keeps the well mouth visible from above)
    for sx in (-1, 1):
        p.add(cbox((sx * 1.42, 0, 2.25), (0.11, 0.11, 2.6), 0.02, jit=0.004), 'wood', drop=[(0, 0, -1)])
    p.add(cbox((0, 0, 3.45), (3.06, 0.1, 0.1), 0.02), 'wood2')
    ridge, eave, half, hw = 3.85, 3.5, 1.05, 0.5
    for s in (-1, 1):
        d = Vector((0, s * hw, eave - ridge))
        L = d.length
        d.normalize()
        nrm = Vector((0, s * (ridge - eave), hw)).normalized()
        top = [Vector((x, 0, ridge)) for x in (-half, half)] + [Vector((x, s * hw, eave)) for x in (-half, half)]
        p.add(hull_pts(top + [q - nrm * 0.06 for q in top]), 'wood2')
        fr = Frame((-half, 0, ridge), (1, 0, 0), d, nrm)
        rows = [(0.07, 0.36), (0.36, L + 0.05)]
        for (xa, ya, xb, yb) in courses(0.04, 2 * half - 0.04, rows, 0.3, 0.5, 0.035):
            p.add(tile(fr, [(xa, ya), (xb, ya), (xb, yb), (xa, yb)], 0.05, 0.016, 0.006),
                  random.choice(['wood', 'wood', 'rope']), drop=[-fr.n], tol=0.001)
    p.add(cbox((0, 0, ridge + 0.02), (2 * half + 0.08, 0.14, 0.1), 0.03), 'wood2')
    p.add(lathe((0, 0, ridge + 0.07), [(0.0, 0.0), (0.05, 0.0), (0.08, 0.08), (0.05, 0.16), (0.015, 0.26), (0.0, 0.29)], 8), 'gold')
    # windlass: axle (split around the rope coil), crank handle, rope, bucket
    RY = Matrix.Rotation(math.pi / 2, 3, 'Y')
    zA = 1.85
    p.add(lathe((-1.365, 0, zA), [(0.07, 0.0), (0.07, 1.045)], 8, rot=RY, cap_ends=False), 'wood2')
    p.add(lathe((0.32, 0, zA), [(0.07, 0.0), (0.07, 1.045)], 8, rot=RY, cap_ends=False), 'wood2')
    p.add(lathe((-0.32, 0, zA), [(0.0, 0.0), (0.15, 0.0), (0.17, 0.08), (0.17, 0.56), (0.15, 0.64), (0.0, 0.64)], 8, rot=RY), 'rope')
    p.add(lathe((1.475, 0, zA), [(0.07, 0.0), (0.07, 0.165), (0.0, 0.165)], 8, rot=RY, cap_ends=False), 'iron')
    c0, c1 = Vector((1.68, 0, zA + 0.06)), Vector((1.68, 0, zA - 0.42))
    p.add(cbox((1.68, 0, zA - 0.18), (0.06, 0.08, 0.56), 0.015), 'iron')
    p.add(lathe((1.71, 0, zA - 0.4), [(0.045, 0.0), (0.045, 0.24), (0.0, 0.26)], 6, rot=RY, cap_ends=False), 'wood')
    p.add(lathe((0.0, 0, 1.38), [(0.025, 0.0), (0.025, zA - 0.17 - 1.38 + 0.02)], 5, cap_ends=False), 'rope')
    bprof = [(0.0, 0.0), (0.13, 0.0), (0.135, 0.04), (0.145, 0.07), (0.16, 0.19), (0.165, 0.22), (0.175, 0.3), (0.0, 0.3)]

    def bsw(f):
        z = f.calc_center_median().z - 1.02
        if z > 0.29:
            return 'water'
        return 'iron' if (0.035 < z < 0.075 or 0.185 < z < 0.225) else 'wood'
    p.add(lathe((0, 0, 1.02), bprof, 8), bsw)
    for sx in (-1, 1):
        p.add(hull_pts([(sx * 0.17, dy, 1.3 + dz) for dy in (-0.015, 0.015) for dz in (0, 0.03)] +
                       [(sx * 0.02, dy, 1.4 + dz) for dy in (-0.015, 0.015) for dz in (0, 0.03)]), 'iron')
    return p


# ------------------------------------------------------------------ main
def build_all(seed=7):
    random.seed(seed)
    for o in list(bpy.data.objects):
        if o.type == 'MESH' and o.name in ("Cube",):
            bpy.data.objects.remove(o, do_unlink=True)
    coll = bpy.data.collections.get("CastleKit")
    if not coll:
        coll = bpy.data.collections.new("CastleKit")
        bpy.context.scene.collection.children.link(coll)
    for o in list(coll.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    img = make_palette()
    mat = make_mat("CastleKit", img)
    fmat = make_mat("Torch_Flame", img, emission=4.0)

    x, y = 0.0, 0.0
    out = {}

    def place(part, width):
        nonlocal x
        ob = part.build(mat, coll, (x, y, 0))
        out[ob.name] = ob
        x += width + 1.2

    place(build_wall("Wall_Straight", 4.0), 4.0)
    place(build_wall("Wall_Short", 2.0), 2.0)
    x += 0.4
    place(build_corner(), 4.0)
    place(build_corner_post(), 0.8)
    place(build_wall("Wall_Doorway", 4.0, ('door', 2.0, 1.0, 1.6, 0.0, 9, 0.36)), 4.0)
    place(build_wall("Wall_Window", 4.0, ('window', 2.0, 0.4, 2.1, 1.4, 6, 0.26)), 4.0)
    x, y = 4.0, -6.0
    place(build_archway_wide(), 6.0)
    x += 0.8
    ob = build_portcullis().build(mat, coll, (x + 2.0, y, 0))
    out[ob.name] = ob
    x, y = 0.0, -12.5
    place(build_floor("Floor_Stone"), 4.0)
    place(build_floor("Floor_Wood", wood=True), 4.0)
    x += 0.5
    place(build_pillar(), 0.9)
    tob, fob = build_torch(coll, mat, fmat, (x, y, 1.0))
    out[tob.name] = tob
    out[fob.name] = fob
    x += 2.6
    place(build_well(), 3.3)
    # report
    dg = bpy.context.evaluated_depsgraph_get()
    rep = []
    for name, ob in out.items():
        me = ob.data
        tris = sum(len(p.vertices) - 2 for p in me.polygons)
        rep.append("%s: %d tris, dims %s" % (name, tris, tuple(round(d, 2) for d in ob.dimensions)))
    return rep
