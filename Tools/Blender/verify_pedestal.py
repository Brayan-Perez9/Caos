"""Verificación headless del FBX generado: objetos, materiales y bounds."""

import os

import bpy
from mathutils import Vector

PROJECT_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
FBX_PATH = os.path.join(PROJECT_ROOT, "Assets", "_Project", "Models", "Pedestal", "CaosPedestal.fbx")

bpy.ops.object.select_all(action="SELECT")
bpy.ops.object.delete(use_global=False)
bpy.ops.import_scene.fbx(filepath=FBX_PATH)

meshes = [obj for obj in bpy.data.objects if obj.type == "MESH"]
points = []
for obj in meshes:
    for corner in obj.bound_box:
        points.append(obj.matrix_world @ Vector(corner))

minimum = Vector((min(p.x for p in points), min(p.y for p in points), min(p.z for p in points)))
maximum = Vector((max(p.x for p in points), max(p.y for p in points), max(p.z for p in points)))
size = maximum - minimum
materials = sorted({slot.material.name for obj in meshes for slot in obj.material_slots if slot.material})

print("PEDFBX_OK meshes=%d materials=%d" % (len(meshes), len(materials)))
print("PEDFBX_MIN %.3f %.3f %.3f" % (minimum.x, minimum.y, minimum.z))
print("PEDFBX_MAX %.3f %.3f %.3f" % (maximum.x, maximum.y, maximum.z))
print("PEDFBX_SIZE %.3f %.3f %.3f" % (size.x, size.y, size.z))
print("PEDFBX_MATERIALS " + ", ".join(materials))
