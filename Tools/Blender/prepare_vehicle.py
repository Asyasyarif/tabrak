"""Run headless on a disposable Blender session. Never saves the input blend."""
import argparse
import json
import math
import re
import sys
from pathlib import Path

import bpy
from mathutils import Vector

WHEELS = ["Wheel_" + corner for corner in ("FL", "FR", "RL", "RR")]
SLOTS = {"CarPaint", "Chrome", "DarkMetal", "Rubber", "Glass", "RearLights", "Stripe"}
SOCKETS = {"Socket_Weapon_MG", "Socket_CameraTarget", "Socket_VFX_Exhaust"}


def require(ok, message):
    if not ok:
        raise ValueError(message)


def unity(v):
    return dict(x=v.x, y=v.z, z=-v.y)


def export(args):
    scene = bpy.context.scene
    require(abs(scene.unit_settings.scale_length - 1) < 1e-5, "Use metre scale")
    objects = {o.name: o for o in scene.objects if o.type not in {"LIGHT", "CAMERA"}}
    required = {"Body", *WHEELS} | SOCKETS
    require(required <= objects.keys(), f"Missing {required - objects.keys()}")
    require(re.fullmatch(r"[A-Za-z][A-Za-z0-9_]*", args.out.name), "Invalid vehicle id")
    slots, sockets = set(), []
    triangles = 0
    bpy.ops.object.select_all(action="DESELECT")
    for name, obj in objects.items():
        require(not obj.parent and obj.matrix_world.to_quaternion().angle < 0.0001
                and (obj.scale - Vector((1, 1, 1))).length < 0.0001, f"{name}: apply transforms")
        require(all(math.isfinite(x) for x in obj.location), "Nonfinite position")
        if name.startswith("Socket_"):
            require(obj.type == "EMPTY", name + " must be an Empty")
            sockets.append(dict(name=name, position=unity(obj.location)))
            continue
        require(name in ["Body", *WHEELS] and obj.type == "MESH", "Unexpected " + name)
        obj.hide_set(False)
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        for mod in list(obj.modifiers):
            if mod.type == "SUBSURF":
                obj.modifiers.remove(mod)
            else:
                require(mod.type == "MIRROR", f"Apply {mod.name} before export")
                bpy.ops.object.modifier_apply(modifier=mod.name)
        require(len(obj.material_slots) > 0, name + ": no material")
        for slot in obj.material_slots:
            require(slot.material and slot.material.name in SLOTS, name + ": invalid material")
            slots.add(slot.material.name)
        obj.data.calc_loop_triangles()
        require(len(obj.data.loop_triangles), "Empty mesh " + name)
        triangles += len(obj.data.loop_triangles)
    require(triangles <= 25000, f"{triangles} triangles exceeds 25000")
    body = objects["Body"]
    require(body.location.length < 0.001, "Body origin must be at ground centre")
    wheels = [objects[n] for n in WHEELS]
    radius = wheels[0].dimensions.z / 2
    require(radius > 0.05, "Wheel radius")
    for i, wheel in enumerate(wheels):
        require(abs(wheel.dimensions.z / 2 - radius) < 0.005 and
                abs(wheel.dimensions.y / 2 - radius) < 0.005 and
                abs(wheel.location.z - radius) < 0.01 and
                sum((Vector(v) for v in wheel.bound_box), Vector()).length / 8 < 0.005,
                wheel.name + ": check wheel radius, origin and ground")
        require(wheel.location.x * (-1 if i % 2 == 0 else 1) > 0 and
                wheel.location.y * (-1 if i < 2 else 1) > 0, "Check wheel order")
    centres = [w.location for w in wheels]
    require(sum(centres, Vector()).xy.length < 0.02, "Centre axles around origin")
    require(abs(centres[0].y - centres[1].y) < 0.01 and abs(centres[2].y - centres[3].y) < 0.01,
            "Axles must be parallel")
    arch = body.get("arch_height", 0)
    require(2 * radius <= arch <= max(v[2] for v in body.bound_box), "Set Body arch_height in metres")
    data = dict(version=1, wheels=[unity(c) for c in centres], radius=radius,
                wheelbase=centres[2].y - centres[0].y, track=centres[1].x - centres[0].x,
                archHeight=arch, size=unity(body.dimensions),
                center=unity(sum((Vector(v) for v in body.bound_box), Vector()) / 8),
                sockets=sockets, triangles=triangles, materials=sorted(slots))
    data["size"]["z"] *= -1
    args.out.mkdir(parents=True, exist_ok=True)
    path = args.out / args.out.name
    result = bpy.ops.export_scene.fbx(filepath=str(path.with_suffix(".fbx")), use_selection=True,
        object_types={"MESH"}, axis_forward="-Z", axis_up="Y", bake_space_transform=True,
        apply_unit_scale=True, bake_anim=False, use_triangles=True, path_mode="STRIP")
    require("FINISHED" in result, "FBX export failed")
    path.with_suffix(".vehicle.json").write_text(json.dumps(data, indent=2, allow_nan=False))
    if args.preview:
        scene.render.engine = "CYCLES"
        scene.cycles.device = "CPU"
        scene.cycles.samples = 4
        scene.cycles.use_denoising = False
        scene.render.resolution_x = 768
        scene.render.resolution_y = 512
        scene.render.resolution_percentage = 100
        scene.render.film_transparent = True
        scene.render.image_settings.file_format = "PNG"
        for obj in scene.objects:
            if obj.type == "LIGHT":
                obj.hide_render = True
        span = max(body.dimensions)
        bpy.ops.object.camera_add(location=(span, -span * 1.4, span * 0.8))
        scene.camera = bpy.context.object
        scene.camera.rotation_euler = (Vector((0, 0, data["center"]["y"])) -
                                       scene.camera.location).to_track_quat("-Z", "Y").to_euler()
        scene.camera.data.type = "ORTHO"
        scene.camera.data.ortho_scale = span * 1.45
        bpy.ops.object.light_add(type="SUN", rotation=(0.6, 0.5, 0.1))
        bpy.context.object.data.energy = 3
        scene.render.filepath = str(path.with_suffix(".png"))
        bpy.ops.render.render(write_still=True)
    print("Exported", path, triangles, "tris")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--preview", action="store_true")
    parser.add_argument("--out", required=True, type=Path)
    export(parser.parse_args(sys.argv[sys.argv.index("--") + 1:]))
