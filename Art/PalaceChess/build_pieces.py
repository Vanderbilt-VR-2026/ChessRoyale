"""Build the editable palace set and export six shared Unity meshes with Blender."""
from pathlib import Path
from math import cos, pi, sin

import bpy
from mathutils import Matrix, Vector

ROOT = Path(__file__).resolve().parents[2]
OUTPUT = ROOT / "Assets/ChessRoyale/Resources/PalaceChess"
KINDS = ("Pawn", "Rook", "Knight", "Bishop", "Queen", "King")

bpy.ops.wm.read_factory_settings(use_empty=True)


def linear_rgb(hex_color):
    def linear(channel):
        return channel / 12.92 if channel <= .04045 else ((channel + .055) / 1.055) ** 2.4

    return tuple(linear(int(hex_color[i:i+2], 16) / 255) for i in (0, 2, 4))


def material(name, hex_color, roughness, metallic=0):
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*linear_rgb(hex_color), 1)
    mat.use_nodes = True
    shader = mat.node_tree.nodes.get("Principled BSDF")
    shader.inputs["Base Color"].default_value = mat.diffuse_color
    shader.inputs["Metallic"].default_value = metallic
    shader.inputs["Roughness"].default_value = roughness
    return mat


STONE = material("PalaceStone", "E5F0FC", .57)
TRIM = material("PalaceTrim", "A9C7E7", .62)
DETAIL = material("PalaceDetail", "151C39", .70)
BRASS = material("PalaceBrass", "B8C9DD", .45, .62)
BLUE_STONE = material("PalaceBlueStone", "279DE8", .58)
BLUE_TRIM = material("PalaceBlueTrim", "1877BD", .60)
BLUE_STONE.use_fake_user = True
BLUE_TRIM.use_fake_user = True


def finish(name, mat, bevel=0):
    obj = bpy.context.object
    obj.name = name
    obj.data.materials.append(mat)
    if bevel:
        bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
        edge = obj.modifiers.new("Rounded edges", "BEVEL")
        edge.width = bevel
        edge.segments = 2
        bpy.ops.object.modifier_apply(modifier=edge.name)
        normals = obj.modifiers.new("Weighted normals", "WEIGHTED_NORMAL")
        bpy.ops.object.modifier_apply(modifier=normals.name)
    return obj


def oval(name, at, size, mat=STONE):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=12, ring_count=8, location=at)
    bpy.context.object.scale = size
    for poly in bpy.context.object.data.polygons:
        poly.use_smooth = True
    return finish(name, mat)


def box(name, at, size, mat=STONE, bevel=.025):
    bpy.ops.mesh.primitive_cube_add(size=1, location=at)
    bpy.context.object.scale = size
    return finish(name, mat, bevel)


def link(name, start, end, radius, mat=STONE, flatten=1):
    delta = Vector(end) - Vector(start)
    obj = oval(name, (Vector(start) + Vector(end)) / 2,
               (radius, radius * flatten, delta.length / 2 + radius * .6), mat)
    obj.rotation_euler = delta.to_track_quat("Z", "Y").to_euler()
    return obj


def disc(name, at, radius, depth, mat=STONE, front=False):
    bpy.ops.mesh.primitive_cylinder_add(vertices=32, radius=radius, depth=depth, location=at)
    obj = finish(name, mat, min(depth * .22, .028))
    if front:
        obj.rotation_euler.x = pi / 2
    return obj


def profile(name, rings, mat=STONE, folds=0, points=0):
    sides = 32
    verts = []
    rim_z = rings[-1][0]
    if points:
        _, rx, ry, center_y = rings[-1]
        rings += [(rim_z, rx-.024, ry-.024, center_y),
                  (rings[0][0]+.014, rx-.051, ry-.045, center_y)]
    for z, rx, ry, center_y in rings:
        for i in range(sides):
            a = i * 2 * pi / sides
            ripple = 1 + folds * cos(8 * a)
            peak = points * ((1 + cos(8 * a)) / 2) ** 4 if z == rim_z else 0
            verts.append((rx * cos(a) * ripple, center_y + ry * sin(a) * ripple, z + peak))
    faces = [tuple(reversed(range(sides)))]
    for j in range(len(rings) - 1):
        for i in range(sides):
            a, b = j * sides + i, j * sides + (i + 1) % sides
            faces.append((a, b, b + sides, a + sides))
    faces.append(tuple(range(len(verts) - sides, len(verts))))
    return mesh(name, verts, faces, mat, smooth=True)


def mesh(name, verts, faces, mat, smooth=False):
    data = bpy.data.meshes.new(name)
    data.from_pydata(verts, [], faces)
    data.update()
    obj = bpy.data.objects.new(name, data)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    if smooth:
        for poly in data.polygons:
            poly.use_smooth = len(poly.vertices) == 4
    return obj


def tube(name, points, radius, mat):
    data = bpy.data.curves.new(name, "CURVE")
    data.dimensions = "3D"
    data.resolution_u = 5
    data.bevel_depth = radius
    data.bevel_resolution = 2
    data.use_fill_caps = True
    spline = data.splines.new("BEZIER")
    spline.bezier_points.add(len(points) - 1)
    for control, point in zip(spline.bezier_points, points):
        control.co = point
        control.handle_left_type = "AUTO"
        control.handle_right_type = "AUTO"
    obj = bpy.data.objects.new(name, data)
    bpy.context.collection.objects.link(obj)
    data.materials.append(mat)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.convert(target="MESH")
    for poly in bpy.context.object.data.polygons:
        poly.use_smooth = True


def face(z, y, royal=False):
    oval("Round face", (0, y, z), (.225, .173, .222))
    for side in (-1, 1):
        oval("Ear", (side * .215, y - .007, z - .017), (.049, .040, .061))
        oval("Eye", (side * .080, y - .162, z + .022), (.016, .010, .025), DETAIL)
        oval("Brow", (side * .081, y - .156, z + .065), (.044, .012, .012), TRIM)
    oval("Nose", (0, y - .174, z - .022), (.038, .033, .031))
    if not royal:
        tube("Smile", [(x, y-.162, z-.075+7*x*x)
                       for x in (-.037, -.018, 0, .018, .037)], .008, DETAIL)


def helmet(z, y, plume=False):
    profile("Rounded helmet", [(z+.074, .255, .202, y-.011), (z+.126, .254, .194, y),
                                (z+.217, .202, .153, y), (z+.296, .116, .084, y),
                                (z+.326, .030, .025, y)], TRIM)
    if plume:
        oval("Crest", (0, y+.031, z+.284), (.062, .204, .111))


def sword(x, y, z, length, tilt):
    # A broad decorative blade and a compact rounded brass hilt.
    before = set(bpy.context.collection.objects)
    width, depth = .112, .030
    verts = [(px, py, pz) for py in (-depth, depth) for px, pz in
             [(-width/2, 0), (-.05, -length*.78), (0, -length),
              (.05, -length*.78), (width/2, 0)]]
    mesh("Sword blade", verts, [(0,1,2,3,4),(9,8,7,6,5)] +
         [(i,i+5,(i+1)%5+5,(i+1)%5) for i in range(5)], STONE)
    box("Brass guard", (0, 0, .016), (.21, .085, .063), BRASS, .02)
    disc("Sword grip", (0, 0, .083), .035, .105, TRIM)
    oval("Brass pommel", (0, 0, .147), (.049, .042, .044), BRASS)
    transform = Matrix.Translation((x, y, z)) @ Matrix.Rotation(tilt, 4, "Y")
    for obj in set(bpy.context.collection.objects) - before:
        obj.matrix_world = transform @ obj.matrix_basis
        obj["palace_sword"] = True


def body(height, width, long_robe):
    z0 = .20 if long_robe else .42
    profile("Folded robe" if long_robe else "Pleated tunic",
            [(z0, width, .25, .02), (z0+.12, width*.95, .23, .02),
             (height-.38, width*.64, .19, .02), (height-.23, width*.84, .205, .02),
             (height-.15, width*.63, .165, .03)], folds=.065)
    if not long_robe:
        for side in (-1, 1):
            link("Boot leg", (side*.118, .015, .24), (side*.118, .019, .48), .088, TRIM)
            oval("Rounded boot", (side*.12, -.057, .245), (.112, .155, .079))
    for side in (-1, 1):
        link("Cloak fold", (side*width*.78, .14, z0+.04),
             (side*width*.55, .186, height-.19), .10, TRIM)
        link("Sleeve", (side*width*.69, .005, height-.22),
             (side*width*.69, -.114, height-.44), .102)
        link("Forearm", (side*width*.69, -.114, height-.44),
             (side*.125, -.239, height-.43), .081)
        oval("Mitten", (side*.116, -.247, height-.421), (.071, .056, .074))
    oval("Cape shoulders", (0, .045, height-.181), (width*.84, .212, .099), TRIM)
    oval("Cape clasp", (0, -.166, height-.194), (.055, .021, .055), BRASS)


def build(kind):
    width = {"Pawn": .31, "Rook": .38, "Knight": .36,
             "Bishop": .34, "Queen": .40, "King": .435}[kind]
    height = {"Pawn": 1.15, "Rook": 1.30, "Knight": 1.50,
              "Bishop": 1.42, "Queen": 1.53, "King": 1.65}[kind]
    disc("Brass pedestal band", (0, 0, .038), width+.065, .076, BRASS)
    disc("Stone pedestal", (0, 0, .126), width+.059, .117)
    y = .13 if kind == "Knight" else -.009
    body(height, width, kind in {"Knight", "Bishop", "Queen", "King"})
    oval("Neck", (0, y+.025, height-.151), (.108, .101, .129), TRIM)
    if kind in {"Queen", "King"}:
        oval("Sculpted hair", (0, y+.065, height+.007), (.265, .171, .247), TRIM)
        for sign in (-1, 1):
            link("Hair lock", (sign*.179, y-.032, height+.131),
                 (sign*.224, y-.022, height-.114), .069, TRIM)
    face(height, y, royal=kind == "King")
    if kind == "Pawn":
        helmet(height, y)
        disc("Shield rim", (-.088, -.267, .724), .213, .048, TRIM, True)
        disc("Round shield", (-.088, -.299, .724), .185, .043, STONE, True)
        oval("Shield boss", (-.088, -.336, .724), (.067, .040, .067), BRASS)
        sword(.238, -.235, .657, .30, -.26)
    elif kind == "Rook":
        helmet(height+.022, y)
        for side in (-1, 1):
            x = side*.278
            box("Castle shoulder", (x, -.003, height-.236), (.206,.291,.138), TRIM)
            for offset in (-.070, .070):
                box("Rounded crenellation", (x+offset,-.071,height-.14), (.077,.15,.116))
        sword(.062, -.293, .723, .48, -.11)
    elif kind == "Knight":
        helmet(height, y, plume=True)
        oval("Horse chest", (.03,-.184,.53), (.25,.224,.346), TRIM)
        link("Arched horse neck", (.03,-.145,.45), (.071,-.274,1.095), .231)
        link("Horse mane", (-.087,-.104,.59), (.018,-.166,1.212), .138, TRIM)
        link("Horse head", (.067,-.284,1.192), (.144,-.455,1.00), .144)
        oval("Round muzzle", (.159,-.487,1.015), (.123,.115,.091))
        for side in (-1,1):
            link("Horse ear", (.074+side*.088,-.311,1.22),
                 (.078+side*.112,-.315,1.367), .040)
            oval("Horse eye", (.081+side*.111,-.384,1.166), (.022,.023,.024), DETAIL)
        oval("Horse nostril", (.215,-.582,1.047), (.016,.009,.013), DETAIL)
        sword(-.275, -.175, .894, .46, .26)
    elif kind == "Bishop":
        profile("Pointed mitre", [(height+.105,.231,.178,y), (height+.211,.245,.184,y),
                                 (height+.300,.196,.153,y),(height+.434,.089,.079,y),
                                 (height+.535,.009,.015,y)], TRIM)
        link("Mitre seam", (0,y-.178,height+.16), (0,y-.019,height+.51), .018, BRASS)
        x, cy, z = .26, -.283, 1.376
        link("Crozier shaft", (x,cy,.235), (x,cy,z), .034, TRIM)
        curl = [(x,cy,z)]
        for i in range(1, 16):
            a = pi - i * .35
            r = .104 - .0035*i
            curl.append((x+.104+r*cos(a), cy, z+r*sin(a)))
        tube("Crozier curl", curl, .029, TRIM)
        sword(-.223,-.264,.764,.48,.13)
    else:
        disc("Crown band", (0,y,height+.188), .231, .072, BRASS)
        peak = .143 if kind == "Queen" else .076
        profile("Crown points", [(height+.17,.21,.185,y),
                                 (height+.239,.252,.221,y)], BRASS, points=peak)
        if kind == "King":
            for i in range(-2,3):
                oval("Beard curl", (i*.066,y-.143,height-.108+abs(i)*.016),
                     (.056,.061,.089), TRIM)
            box("Crown cross upright", (0,y,height+.370), (.068,.06,.182), BRASS, .013)
            box("Crown cross arms", (0,y,height+.390), (.154,.06,.064), BRASS, .013)
        sword(.016,-.295,height-.58,.68 if kind == "King" else .63,-.08)


def join_export_parts(name, objects):
    bpy.ops.object.select_all(action="DESELECT")
    copies = []
    for obj in objects:
        copy = obj.copy()
        copy.data = obj.data.copy()
        bpy.context.collection.objects.link(copy)
        copy.select_set(True)
        copies.append(copy)
    bpy.context.view_layer.objects.active = copies[0]
    bpy.ops.object.join()
    joined = bpy.context.object
    joined.name = name
    return joined


OUTPUT.mkdir(parents=True, exist_ok=True)
for index, kind in enumerate(KINDS):
    existing = set(bpy.context.collection.objects)
    build(kind)
    objects = sorted(set(bpy.context.collection.objects) - existing, key=lambda obj: obj.name)
    collection = bpy.data.collections.new(kind)
    bpy.context.scene.collection.children.link(collection)
    # Export body and sword as separate meshes while preserving the sculpted pose.
    sword_side = -1 if kind in {"Knight", "Bishop"} else 1
    arm = [obj for obj in objects if obj.name.split(".")[0] in {"Sleeve", "Forearm", "Mitten"}
           and sword_side * obj.location.x > 0]
    blade = [obj for obj in objects if obj.get("palace_sword")]
    joined = [join_export_parts(kind, [obj for obj in objects if obj not in blade and obj not in arm]),
              join_export_parts("Sword", blade), join_export_parts("SwingArm", arm)]
    for obj, suffix in zip(joined, ("", "Sword", "SwingArm")):
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.wm.obj_export(filepath=str(OUTPUT / f"{kind}{suffix}.obj"),
                              export_selected_objects=True, forward_axis="NEGATIVE_Z",
                              up_axis="Y", export_uv=False, export_triangulated_mesh=True)
        bpy.data.objects.remove(obj, do_unlink=True)
    for obj in objects:
        bpy.context.collection.objects.unlink(obj)
        collection.objects.link(obj)
        obj.location.x += index * 1.24

bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT / "Art/PalaceChess/PalaceChess.blend"))
