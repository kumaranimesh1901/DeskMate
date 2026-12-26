"""Scene, lights, camera and rendering."""
import os
import bpy, addon_utils
import mathutils
from geo import lin

SIZE, ORTHO, GROUND = 320, 2.7, .11     # px, world units, ground line as a fraction from the bottom


def setup(samples=20):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    addon_utils.enable("cycles")
    s = bpy.context.scene; s.render.engine = "CYCLES"; s.cycles.device = "CPU"
    s.cycles.samples = samples; s.cycles.use_denoising = True; s.cycles.use_adaptive_sampling = True
    s.cycles.max_bounces = 3; s.cycles.pixel_filter_type = "BLACKMAN_HARRIS"
    s.render.resolution_x = s.render.resolution_y = SIZE; s.render.film_transparent = True
    s.render.threads_mode = "FIXED"; s.render.threads = int(os.environ.get("THREADS", "4"))
    s.render.use_persistent_data = False
    s.view_settings.view_transform = "Standard"
    s.render.image_settings.file_format = "PNG"; s.render.image_settings.color_mode = "RGBA"; s.render.image_settings.compression = 15
    w = bpy.data.worlds.new("w"); s.world = w; w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (.92, .94, 1, 1); w.node_tree.nodes["Background"].inputs[1].default_value = .55
    def sun(name, rot, e, col, ang):
        l = bpy.data.lights.new(name, "SUN"); l.energy = e; l.color = col; l.angle = ang
        o = bpy.data.objects.new(name, l); o.rotation_euler = rot; s.collection.objects.link(o)
    sun("key", (.75, .0, -.6), 1.75, (1, .97, .93), .6)
    sun("fill", (1.1, 0, .9), .5, (.9, .94, 1), 1.2)
    sun("rim", (-1.0, 0, .5), 1.1, (1, 1, 1), .3)
    cam = bpy.data.cameras.new("c"); cam.type = "ORTHO"; cam.ortho_scale = ORTHO; c = bpy.data.objects.new("c", cam)
    tilt = .10; import math
    cz = ORTHO * (.5 - GROUND)
    c.location = (0, -8 * math.cos(tilt), cz + 8 * math.sin(tilt)); c.rotation_euler = (math.pi / 2 - tilt, 0, 0)
    s.collection.objects.link(c); s.camera = c
    return s


def shot(path, mask=False):
    s = bpy.context.scene
    s.cycles.use_denoising = not mask
    old = s.cycles.samples
    if mask: s.cycles.samples = 12
    s.render.filepath = path; bpy.ops.render.render(write_still=True)
    s.cycles.samples = old
