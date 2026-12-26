"""Geometry and material helpers for the DeskMate character studio (Blender / bpy)."""
import math
import numpy as np
import bpy


# ---------- transforms (4x4 numpy, column vectors) ----------
def T(x=0, y=0, z=0):
    m = np.eye(4); m[:3, 3] = (x, y, z); return m


def _r(i, j, deg):
    a = math.radians(deg); m = np.eye(4)
    m[i, i] = m[j, j] = math.cos(a); m[i, j] = -math.sin(a); m[j, i] = math.sin(a)
    return m


def Rx(d): return _r(1, 2, d)      # + leans forward (characters face -Y)
def Ry(d): return _r(2, 0, d)      # + rolls towards +X
def Rz(d): return _r(0, 1, d)      # + turns to face +X
def S(x, y=None, z=None):
    y = x if y is None else y; z = x if z is None else z
    return np.diag([x, y, z, 1.0])


def ap(m, p):
    p = np.asarray(p, float)
    return p @ m[:3, :3].T + m[:3, 3]


# ---------- materials ----------
RECOLOUR = {"skin", "hair", "top", "bottom", "shoes", "accent"}


class Materials:
    """Named materials that belong to a recolourable region (skin, hair, top...)."""
    def __init__(self):
        self.items = {}

    def get(self, name, hexcol, region="fixed", rough=0.55, emit=0.0, spec=0.35, metal=0.0, sss=0.0):
        if name in self.items:
            return self.items[name]["mat"]
        m = bpy.data.materials.new(name); m.use_nodes = True
        self.items[name] = dict(mat=m, col=lin(hexcol), region=region, rough=rough, emit=emit,
                                spec=spec, metal=metal, sss=sss)
        self._beauty(name, self.items[name]["col"])
        return m

    def _beauty(self, name, col):
        it = self.items[name]; nt = it["mat"].node_tree; nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        if it["emit"]:
            e = nt.nodes.new("ShaderNodeEmission")
            e.inputs[0].default_value = (*col, 1); e.inputs[1].default_value = it["emit"]
            nt.links.new(e.outputs[0], out.inputs[0]); return
        b = nt.nodes.new("ShaderNodeBsdfPrincipled")
        b.inputs["Base Color"].default_value = (*col, 1)
        b.inputs["Roughness"].default_value = it["rough"]
        b.inputs["Metallic"].default_value = it["metal"]
        b.inputs["Specular IOR Level"].default_value = it["spec"]
        # A touch of self light keeps the shaded side soft, like a vinyl figure.
        b.inputs["Emission Color"].default_value = (*col, 1)
        b.inputs["Emission Strength"].default_value = 0.10 + it["sss"]
        nt.links.new(b.outputs[0], out.inputs[0])

    def mode(self, mode, regions=()):
        """beauty: final colours. neutral: recolourable materials become #cccccc.
        mask: flat colour, R/G/B = coverage of regions[0..2]."""
        for name, it in self.items.items():
            if mode == "beauty":
                self._beauty(name, it["col"])
            elif mode == "neutral":
                self._beauty(name, lin("#cccccc") if it["region"] in RECOLOUR else it["col"])
            else:
                nt = it["mat"].node_tree; nt.nodes.clear()
                out = nt.nodes.new("ShaderNodeOutputMaterial")
                e = nt.nodes.new("ShaderNodeEmission")
                c = [1.0 if i < len(regions) and it["region"] == regions[i] else 0.0 for i in range(3)]
                e.inputs[0].default_value = (*c, 1)
                nt.links.new(e.outputs[0], out.inputs[0])


def lin(h):
    h = h.lstrip("#"); v = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple(c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4 for c in v)


# ---------- meshes ----------
def mesh(name, verts, faces, mat, smooth=True):
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(map(float, v)) for v in verts], [], [tuple(f) for f in faces])
    me.materials.append(mat)
    if smooth:
        me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    me.update()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def set_verts(ob, verts):
    ob.data.vertices.foreach_set("co", np.asarray(verts, np.float32).ravel())
    ob.data.update()


def place(ob, m):
    import mathutils
    ob.matrix_world = mathutils.Matrix(m.tolist())


def grid_faces(rows, cols, wrap=True, base=0):
    f = []
    for r in range(rows - 1):
        for c in range(cols if wrap else cols - 1):
            d = (c + 1) % cols
            f.append((base + r * cols + c, base + r * cols + d, base + (r + 1) * cols + d, base + (r + 1) * cols + c))
    return f


def ellipsoid(rx, ry, rz, rows=24, cols=36, shape=None, c=(0, 0, 0)):
    v = []
    for i in range(rows):
        th = math.pi * (i + 0.0) / (rows - 1)
        for j in range(cols):
            ph = 2 * math.pi * j / cols
            d = np.array([math.sin(th) * math.cos(ph), math.sin(th) * math.sin(ph), math.cos(th)])
            p = d * (rx, ry, rz)
            if shape: p = shape(p, d)
            v.append(p + np.array(c))
    return np.array(v), grid_faces(rows, cols)


def lathe(profile, cols=40, ell=0.8, closed=True):
    """profile: list of (radius_x, z). Cross-section is an ellipse with depth ratio ell."""
    prof = [(1e-4, profile[0][1])] + list(profile) + [(1e-4, profile[-1][1])] if closed else profile
    v = [(r * math.cos(2 * math.pi * j / cols), r * ell * math.sin(2 * math.pi * j / cols), z)
         for r, z in prof for j in range(cols)]
    return np.array(v), grid_faces(len(prof), cols)


def smooth_profile(keys, n=26):
    """Monotone-ish interpolation of (r, z) keys, for rounded cloth silhouettes."""
    k = np.array(keys, float); t = np.linspace(0, 1, len(k)); u = np.linspace(0, 1, n)
    out = np.stack([np.interp(u, t, k[:, 0]), np.interp(u, t, k[:, 1])], 1)
    for _ in range(2):
        out[1:-1] = (out[:-2] + 2 * out[1:-1] + out[2:]) / 4
    return [tuple(p) for p in out]


def rounded_box(sx, sy, sz, r=0.25, rows=16, cols=24):
    e = 0.45
    def sh(p, d):
        q = np.sign(d) * np.abs(d) ** e
        return q * (sx, sy, sz)
    return ellipsoid(1, 1, 1, rows, cols, shape=sh)


# ---------- swept tubes: limbs, hair locks, tails ----------
def bend_path(pts, n=15, smooth=3):
    pts = np.asarray(pts, float)
    seg = np.linalg.norm(np.diff(pts, axis=0), axis=1); s = np.concatenate([[0], np.cumsum(seg)])
    if s[-1] < 1e-6: s[-1] = 1e-6
    u = np.linspace(0, s[-1], n)
    p = np.stack([np.interp(u, s, pts[:, k]) for k in range(3)], 1)
    for _ in range(smooth):
        p[1:-1] = (p[:-2] + 2 * p[1:-1] + p[2:]) / 4
    return p


def tube_verts(path, radii, cols=18, flat=1.0, ref=(0, 1, 0)):
    """Sweeps an ellipse along path. radii per ring; flat scales the ref-normal axis."""
    p = np.asarray(path, float); n = len(p)
    t = np.gradient(p, axis=0); t /= np.linalg.norm(t, axis=1, keepdims=True) + 1e-9
    ref = np.asarray(ref, float); a = np.zeros((n, 3))
    r0 = ref - t[0] * ref.dot(t[0])
    if np.linalg.norm(r0) < 1e-3: r0 = np.array([1.0, 0, 0]) - t[0] * t[0][0]
    a[0] = r0 / np.linalg.norm(r0)
    for i in range(1, n):
        v = a[i - 1] - t[i] * a[i - 1].dot(t[i]); a[i] = v / (np.linalg.norm(v) + 1e-9)
    b = np.cross(t, a)
    ang = np.linspace(0, 2 * np.pi, cols, endpoint=False)
    r = np.asarray(radii, float)[:, None, None]
    v = p[:, None] + r * (np.cos(ang)[None, :, None] * a[:, None] * flat + np.sin(ang)[None, :, None] * b[:, None])
    return v.reshape(-1, 3)


def interp_r(keys, n):
    k = np.array(keys, float)
    return np.interp(np.linspace(0, 1, n), k[:, 0], k[:, 1])


def ik(a, target, l1, l2, pole):
    """Two bone IK. Returns the middle joint and the reachable end."""
    a = np.asarray(a, float); d = np.asarray(target, float) - a
    L = np.linalg.norm(d) + 1e-9; u = d / L; L = min(max(L, abs(l1 - l2) + .02), (l1 + l2) * .999)
    x = (l1 * l1 - l2 * l2 + L * L) / (2 * L); h = math.sqrt(max(l1 * l1 - x * x, 0))
    pole = np.asarray(pole, float); q = pole - u * pole.dot(u); q /= np.linalg.norm(q) + 1e-9
    return a + u * x + q * h, a + u * L


def join(parts):
    """Combines (verts, faces) pairs into one."""
    V, F, b = [], [], 0
    for v, f in parts:
        V.append(np.asarray(v, float)); F += [tuple(i + b for i in q) for q in f]; b += len(v)
    return np.concatenate(V), F
