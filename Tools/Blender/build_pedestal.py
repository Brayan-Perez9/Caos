"""Genera la malla base del pedestal de Arena Caos con Blender en modo headless.

Salida:
  Assets/_Project/Models/Pedestal/CaosPedestal.fbx
  Tools/Blender/CaosPedestal.blend

Convención: frente = -Y en Blender; al exportar con -Z forward / Y up queda alineado con Unity.
"""

import math
import os
import random

import bpy

PROJECT_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT_DIR = os.path.join(PROJECT_ROOT, "Assets", "_Project", "Models", "Pedestal")
FBX_PATH = os.path.join(OUT_DIR, "CaosPedestal.fbx")
BLEND_PATH = os.path.abspath(os.path.join(os.path.dirname(__file__), "CaosPedestal.blend"))

STONE = (0.29, 0.34, 0.42, 1.0)
STONE_DARK = (0.16, 0.20, 0.27, 1.0)
STONE_LIGHT = (0.39, 0.44, 0.51, 1.0)
GOLD = (0.86, 0.66, 0.24, 1.0)
PURPLE = (0.38, 0.17, 0.57, 1.0)
BONE = (0.86, 0.82, 0.70, 1.0)
SLOT = (0.04, 0.09, 0.15, 1.0)
METAL = (0.20, 0.19, 0.24, 1.0)
EYE = (0.025, 0.025, 0.04, 1.0)


def clear_scene():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    for block in (bpy.data.meshes, bpy.data.materials):
        for item in list(block):
            if item.users == 0:
                block.remove(item)


def make_material(name, color, metallic=0.0, roughness=0.8):
    material = bpy.data.materials.new(name)
    material.diffuse_color = color
    material.use_nodes = True
    shader = material.node_tree.nodes.get("Principled BSDF")
    if shader is not None:
        shader.inputs["Base Color"].default_value = color
        shader.inputs["Metallic"].default_value = metallic
        shader.inputs["Roughness"].default_value = roughness
    return material


def assign_material(obj, material):
    if obj is not None and obj.type == "MESH":
        obj.data.materials.append(material)


def apply_scale(obj):
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    obj.select_set(False)


def add_cylinder(name, radius, depth, z, material, segments=64, bevel=0.0):
    bpy.ops.mesh.primitive_cylinder_add(vertices=segments, radius=radius, depth=depth, location=(0.0, 0.0, z))
    obj = bpy.context.object
    obj.name = name
    if bevel > 0.0:
        modifier = obj.modifiers.new("Bevel", "BEVEL")
        modifier.width = bevel
        modifier.segments = 1
        modifier.limit_method = "ANGLE"
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=modifier.name)
    assign_material(obj, material)
    return obj


def add_offset_cylinder(name, radius, depth, location, material, segments=24, bevel=0.0):
    bpy.ops.mesh.primitive_cylinder_add(vertices=segments, radius=radius, depth=depth, location=location)
    obj = bpy.context.object
    obj.name = name
    if bevel > 0.0:
        modifier = obj.modifiers.new("Bevel", "BEVEL")
        modifier.width = bevel
        modifier.segments = 1
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=modifier.name)
    assign_material(obj, material)
    return obj


def add_torus(name, major_radius, minor_radius, z, material, location_xy=(0.0, 0.0)):
    bpy.ops.mesh.primitive_torus_add(
        major_radius=major_radius,
        minor_radius=minor_radius,
        major_segments=64,
        minor_segments=8,
        location=(location_xy[0], location_xy[1], z),
    )
    obj = bpy.context.object
    obj.name = name
    assign_material(obj, material)
    return obj


def add_box(name, location, half_extents, material, rotation=(0.0, 0.0, 0.0)):
    bpy.ops.mesh.primitive_cube_add(location=location)
    obj = bpy.context.object
    obj.name = name
    obj.scale = half_extents
    obj.rotation_euler = rotation
    apply_scale(obj)
    assign_material(obj, material)
    return obj


def add_rock(name, location, scale, material, seed):
    random.seed(seed)
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=1.0, location=location)
    obj = bpy.context.object
    obj.name = name
    for vertex in obj.data.vertices:
        jitter = 0.78 + random.random() * 0.44
        vertex.co.x *= scale[0] * jitter
        vertex.co.y *= scale[1] * (0.86 + random.random() * 0.28)
        vertex.co.z *= scale[2] * jitter
    obj.rotation_euler = (
        random.uniform(-0.24, 0.24),
        random.uniform(-0.24, 0.24),
        random.uniform(0.0, math.tau),
    )
    assign_material(obj, material)
    return obj


def add_ring_segment(name, r_inner, r_outer, angle_start, angle_end, z, depth, material, segments=8):
    verts = []
    for radius in (r_inner, r_outer):
        for index in range(segments + 1):
            angle = angle_start + (angle_end - angle_start) * index / segments
            verts.append((radius * math.cos(angle), radius * math.sin(angle), z + depth * 0.5))
    for radius in (r_inner, r_outer):
        for index in range(segments + 1):
            angle = angle_start + (angle_end - angle_start) * index / segments
            verts.append((radius * math.cos(angle), radius * math.sin(angle), z - depth * 0.5))

    count = segments + 1
    inner_top = 0
    outer_top = count
    inner_bottom = count * 2
    outer_bottom = count * 3
    faces = []
    for index in range(segments):
        faces.append((inner_top + index, outer_top + index, outer_top + index + 1, inner_top + index + 1))
        faces.append((inner_bottom + index + 1, outer_bottom + index + 1, outer_bottom + index, inner_bottom + index))
        faces.append((outer_top + index, outer_bottom + index, outer_bottom + index + 1, outer_top + index + 1))
        faces.append((inner_bottom + index, inner_top + index, inner_top + index + 1, inner_bottom + index + 1))
    faces.append((inner_top, inner_bottom, outer_bottom, outer_top))
    faces.append((outer_top + segments, outer_bottom + segments, inner_bottom + segments, inner_top + segments))

    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    assign_material(obj, material)
    return obj


def add_banner(name, center_x, y, bottom, width, height, cloth_material, trim_material, bone_material, eye_material):
    columns = 4
    rows = 6
    verts = []
    for row in range(rows):
        t = row / (rows - 1)
        z = bottom + height * t
        for column in range(columns):
            s = column / (columns - 1)
            x = center_x + (s - 0.5) * width
            wave = 0.012 * math.sin(s * math.tau + t * 1.4)
            verts.append((x, y + wave, z))

    faces = []
    for row in range(rows - 1):
        for column in range(columns - 1):
            index = row * columns + column
            faces.append((index, index + 1, index + columns + 1, index + columns))

    mesh = bpy.data.meshes.new(name + "_Cloth")
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    cloth = bpy.data.objects.new(name + "_Cloth", mesh)
    bpy.context.collection.objects.link(cloth)
    assign_material(cloth, cloth_material)

    trim_y = y - 0.012
    mid_z = bottom + height * 0.5
    add_box(name + "_TrimLeft", (center_x - width * 0.5, trim_y, mid_z), (0.009, 0.008, height * 0.5), trim_material)
    add_box(name + "_TrimRight", (center_x + width * 0.5, trim_y, mid_z), (0.009, 0.008, height * 0.5), trim_material)
    add_box(name + "_TrimTop", (center_x, trim_y, bottom + height), (width * 0.5 + 0.009, 0.008, 0.009), trim_material)

    notch_z = bottom + 0.055
    angle = math.radians(38.0)
    add_box(
        name + "_TrimNotchL",
        (center_x - width * 0.22, trim_y, notch_z + 0.045),
        (0.007, 0.007, width * 0.30),
        trim_material,
        rotation=(0.0, angle, 0.0),
    )
    add_box(
        name + "_TrimNotchR",
        (center_x + width * 0.22, trim_y, notch_z + 0.045),
        (0.007, 0.007, width * 0.30),
        trim_material,
        rotation=(0.0, -angle, 0.0),
    )

    add_offset_cylinder(
        name + "_Pole",
        0.014,
        height + 0.14,
        (center_x, y + 0.02, bottom + height * 0.5 + 0.04),
        trim_material,
        segments=12,
    )

    # Calavera pequeña emblemática cosida en la tela, mirando al frente (-Y).
    add_banner_skull(
        name + "_Skull",
        center_x,
        y - 0.028,
        bottom + height * 0.56,
        bone_material,
        eye_material,
    )
    return cloth


def add_banner_skull(name, center_x, y, base_z, bone_material, eye_material):
    bpy.ops.mesh.primitive_ico_sphere_add(
        subdivisions=2,
        radius=1.0,
        location=(center_x, y, base_z + 0.045),
    )
    cranium = bpy.context.object
    cranium.name = name + "_Cranium"
    cranium.scale = (0.045, 0.018, 0.040)
    apply_scale(cranium)
    assign_material(cranium, bone_material)

    add_box(name + "_Jaw", (center_x, y - 0.003, base_z + 0.010), (0.028, 0.010, 0.014), bone_material)
    for side, offset in (("L", -0.016), ("R", 0.016)):
        bpy.ops.mesh.primitive_ico_sphere_add(
            subdivisions=1,
            radius=1.0,
            location=(center_x + offset, y - 0.038, base_z + 0.050),
        )
        eye = bpy.context.object
        eye.name = name + "_Eye" + side
        eye.scale = (0.010, 0.005, 0.009)
        apply_scale(eye)
        assign_material(eye, eye_material)


def add_brazier(name, center_x, center_y, base_z, metal_material, trim_material, hollow_material):
    add_offset_cylinder(
        name + "_Base", 0.12, 0.045, (center_x, center_y, base_z + 0.023), metal_material, segments=20, bevel=0.012
    )
    add_offset_cylinder(
        name + "_Stem", 0.035, 0.23, (center_x, center_y, base_z + 0.155), metal_material, segments=12
    )
    bpy.ops.mesh.primitive_cone_add(
        vertices=20,
        radius1=0.09,
        radius2=0.17,
        depth=0.11,
        location=(center_x, center_y, base_z + 0.31),
    )
    bowl = bpy.context.object
    bowl.name = name + "_Bowl"
    assign_material(bowl, metal_material)
    add_torus(name + "_Rim", 0.17, 0.012, base_z + 0.365, trim_material, location_xy=(center_x, center_y))
    add_offset_cylinder(
        name + "_Hollow",
        0.145,
        0.010,
        (center_x, center_y, base_z + 0.36),
        hollow_material,
        segments=20,
    )


def add_skull(name, center_x, center_y, base_z, bone_material, eye_material):
    random.seed(int(abs(center_x) * 1000) + 77)
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=1.0, location=(center_x, center_y, base_z + 0.09))
    cranium = bpy.context.object
    cranium.name = name + "_Cranium"
    cranium.scale = (0.10, 0.09, 0.085)
    for vertex in cranium.data.vertices:
        vertex.co.z *= 0.94 + random.random() * 0.12
    apply_scale(cranium)
    assign_material(cranium, bone_material)

    add_box(name + "_Jaw", (center_x, center_y - 0.005, base_z + 0.018), (0.06, 0.05, 0.028), bone_material)
    for side, offset in (("L", -0.036), ("R", 0.036)):
        bpy.ops.mesh.primitive_ico_sphere_add(
            subdivisions=1,
            radius=1.0,
            location=(center_x + offset, center_y - 0.082, base_z + 0.10),
        )
        eye = bpy.context.object
        eye.name = name + "_Eye" + side
        eye.scale = (0.022, 0.011, 0.021)
        apply_scale(eye)
        assign_material(eye, eye_material)


def build():
    clear_scene()
    os.makedirs(OUT_DIR, exist_ok=True)

    materials = {
        "stone": make_material("Pedestal_Stone", STONE, roughness=0.86),
        "stone_dark": make_material("Pedestal_StoneDark", STONE_DARK, roughness=0.9),
        "stone_light": make_material("Pedestal_StoneLight", STONE_LIGHT, roughness=0.82),
        "gold": make_material("Pedestal_Gold", GOLD, metallic=0.65, roughness=0.34),
        "purple": make_material("Pedestal_PurpleCloth", PURPLE, roughness=0.92),
        "bone": make_material("Pedestal_Bone", BONE, roughness=0.7),
        "slot": make_material("Pedestal_RuneSlot", SLOT, roughness=1.0),
        "metal": make_material("Pedestal_BrazierMetal", METAL, metallic=0.45, roughness=0.55),
        "eye": make_material("Pedestal_EyeSocket", EYE, roughness=1.0),
    }

    root = bpy.data.objects.new("Pedestal_Root", None)
    bpy.context.collection.objects.link(root)

    # Dos niveles. El diámetro baja a ~1.8 para que quepa en el recuadro
    # del campeón (560x810) sin recortarse; la altura se mantiene en 0.55.
    tiers = (
        (0.0, 0.88, 0.24),
        (0.24, 0.70, 0.22),
    )
    for index, (bottom, radius, depth) in enumerate(tiers):
        add_cylinder(
            "PED_Tier_%02d" % (index + 1),
            radius,
            depth,
            bottom + depth * 0.5,
            materials["stone"] if index % 2 == 0 else materials["stone_light"],
            segments=64,
            bevel=0.035,
        )
        add_torus("PED_Tier_%02d_GoldRim" % (index + 1), radius - 0.035, 0.022, bottom + depth - 0.025, materials["gold"])

    top_z = 0.55
    add_cylinder("PED_TopPlate", 0.58, 0.06, top_z - 0.03, materials["stone"], segments=64, bevel=0.02)
    add_torus("PED_TopPlate_GoldRim", 0.55, 0.018, top_z - 0.012, materials["gold"])

    for index in range(12):
        start = math.tau * index / 12.0 + 0.035
        end = math.tau * (index + 1) / 12.0 - 0.035
        add_ring_segment(
            "PED_RuneSlot_%02d" % (index + 1),
            0.34,
            0.54,
            start,
            end,
            top_z + 0.008,
            0.010,
            materials["slot"],
        )

    for index in range(8):
        angle = math.tau * index / 8.0
        radius = 0.44
        add_box(
            "PED_RuneBar_%02d" % (index + 1),
            (radius * math.cos(angle), radius * math.sin(angle), top_z + 0.018),
            (0.050, 0.013, 0.008),
            materials["slot"],
            rotation=(0.0, 0.0, angle),
        )

    add_torus("PED_CenterSlot", 0.20, 0.015, top_z + 0.012, materials["slot"])

    rock_rings = (
        (0.86, 0.10, 0.09, 18, 0.11),
        (0.68, 0.075, 0.070, 12, 0.22),
    )
    rock_seed = 100
    for ring_index, (radius, sx, sy, count, z_offset) in enumerate(rock_rings):
        for index in range(count):
            angle = math.tau * index / count + 0.07 * ring_index
            location = (radius * math.cos(angle), radius * math.sin(angle), z_offset)
            add_rock(
                "PED_Rock_%02d_%02d" % (ring_index + 1, index + 1),
                location,
                (sx, sy, sy * 0.75),
                materials["stone_dark"] if index % 3 == 0 else materials["stone"],
                rock_seed + index,
            )
        rock_seed += 100

    # Estandartes pequeños, colgados del primer nivel y desplazados a la
    # derecha para no tapar al campeón ni a los braseros.
    banner_y = -0.78
    for index, center_x in enumerate((-0.10, 0.16, 0.42)):
        add_banner(
            "PED_Banner_%02d" % (index + 1),
            center_x,
            banner_y,
            0.06,
            0.20,
            0.30,
            materials["purple"],
            materials["gold"],
            materials["bone"],
            materials["eye"],
        )

    # Braseros en la primera tapa, agrupados en el lado derecho trasero.
    for index, (center_x, center_y) in enumerate(((0.38, 0.46), (0.68, 0.28))):
        add_brazier(
            "PED_Brazier_%02d" % (index + 1),
            center_x,
            center_y,
            0.24,
            materials["metal"],
            materials["gold"],
            materials["slot"],
        )

    for index, center_x in enumerate((0.44, 0.72)):
        add_skull(
            "PED_Skull_%02d" % (index + 1),
            center_x,
            -0.58,
            0.30,
            materials["bone"],
            materials["eye"],
        )

    front_marker = bpy.data.objects.new("PED_FrontMarker", None)
    front_marker.location = (0.0, -2.4, 0.0)
    bpy.context.collection.objects.link(front_marker)

    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0

    bpy.ops.export_scene.fbx(
        filepath=FBX_PATH,
        use_selection=False,
        object_types={"EMPTY", "MESH"},
        apply_unit_scale=True,
        global_scale=1.0,
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=False,
        use_mesh_modifiers=True,
        add_leaf_bones=False,
        path_mode="AUTO",
    )
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)

    mesh_count = sum(1 for obj in bpy.data.objects if obj.type == "MESH")
    print("PEDGEOM_OK meshes=%d fbx=%s" % (mesh_count, FBX_PATH))


if __name__ == "__main__":
    build()
