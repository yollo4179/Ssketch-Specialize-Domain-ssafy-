"""Build five original low-poly characters from image (10)..(14) concept sheets.

The reference sheets are used only as visual design guides. No geometry is copied from
the existing Bunny or BlackCat source files. Run with Blender in background mode.
"""

import math
import os
import sys

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
CLIENT = os.path.normpath(os.path.join(HERE, "..", ".."))
ART = os.path.join(CLIENT, "Art", "ConceptCharacters")
UNITY = os.path.join(CLIENT, "Assets", "Game", "Features", "Player", "Models", "ConceptCharacters")
sys.path.append(HERE)
import chibi_rig


PALETTE = {
    "cream": (0.93, 0.70, 0.38, 1), "cream2": (0.98, 0.86, 0.65, 1),
    "orange": (0.95, 0.32, 0.035, 1), "orange2": (0.60, 0.16, 0.015, 1),
    "yellow": (1.00, 0.64, 0.08, 1), "pink": (1.00, 0.43, 0.47, 1),
    "pink2": (0.82, 0.23, 0.27, 1), "beige": (0.67, 0.57, 0.49, 1),
    "white": (0.94, 0.89, 0.81, 1), "black": (0.015, 0.012, 0.012, 1),
    "brown": (0.30, 0.13, 0.045, 1), "brown2": (0.39, 0.25, 0.15, 1),
    "red": (0.63, 0.025, 0.035, 1), "teal": (0.04, 0.32, 0.33, 1),
    "navy": (0.015, 0.08, 0.20, 1), "gray": (0.22, 0.20, 0.19, 1),
    "olive": (0.34, 0.29, 0.035, 1), "burgundy": (0.31, 0.055, 0.10, 1),
    "inner": (1.00, 0.55, 0.57, 1), "gold": (0.85, 0.48, 0.04, 1),
    "tan": (0.43, 0.32, 0.23, 1), "collar": (0.98, 0.91, 0.80, 1),
}


def reset_scene():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    for datablocks in (bpy.data.meshes, bpy.data.curves, bpy.data.materials,
                       bpy.data.armatures, bpy.data.actions, bpy.data.cameras, bpy.data.lights):
        for block in list(datablocks):
            datablocks.remove(block)


def material(key):
    name = "M_" + key
    found = bpy.data.materials.get(name)
    if found:
        return found
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = PALETTE[key]
    mat.roughness = 0.82
    mat.use_nodes = True
    principled = next(node for node in mat.node_tree.nodes if node.type == "BSDF_PRINCIPLED")
    principled.inputs["Base Color"].default_value = PALETTE[key]
    principled.inputs["Roughness"].default_value = 0.82
    return mat


def finish(obj, key):
    obj.data.materials.append(material(key))
    for face in obj.data.polygons:
        face.use_smooth = False
    return obj


def ellipsoid(name, loc, scale, key, subdivisions=2):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=subdivisions, radius=1, location=loc)
    obj = bpy.context.object
    obj.name = name
    obj.scale = scale
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    finish(obj, key)
    for face in obj.data.polygons:
        face.use_smooth = True
    return obj


def box(name, loc, scale, key, bevel=0.04):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc)
    obj = bpy.context.object
    obj.name = name
    obj.scale = scale
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if bevel:
        mod = obj.modifiers.new("LowPolyBevel", "BEVEL")
        mod.width = bevel
        mod.segments = 1
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=mod.name)
    return finish(obj, key)


def tube(name, a, b, radius, key, vertices=8, radius2=None):
    a, b = Vector(a), Vector(b)
    direction = b - a
    bpy.ops.mesh.primitive_cone_add(vertices=vertices, radius1=radius,
                                    radius2=radius if radius2 is None else radius2,
                                    depth=direction.length, location=(a + b) * 0.5)
    obj = bpy.context.object
    obj.name = name
    obj.rotation_mode = "QUATERNION"
    obj.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(direction.normalized())
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return finish(obj, key)


def cone(name, loc, radius, depth, key, direction=(0, -1, 0), vertices=6):
    direction = Vector(direction).normalized()
    bpy.ops.mesh.primitive_cone_add(vertices=vertices, radius1=radius, radius2=0,
                                    depth=depth, location=Vector(loc) + direction * depth * 0.5)
    obj = bpy.context.object
    obj.name = name
    obj.rotation_mode = "QUATERNION"
    obj.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(direction)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return finish(obj, key)


def torus(name, loc, major, minor, key, rotation=(0, 0, 0)):
    bpy.ops.mesh.primitive_torus_add(major_radius=major, minor_radius=minor,
                                    major_segments=12, minor_segments=4,
                                    location=loc, rotation=rotation)
    obj = bpy.context.object
    obj.name = name
    return finish(obj, key)


def extruded_polygon(name, points, depth, y, key):
    """Create a flat low-poly silhouette from front-view x/z points."""
    front_y, back_y = y - depth * .5, y + depth * .5
    verts = [(x, front_y, z) for x, z in points] + [(x, back_y, z) for x, z in points]
    count = len(points)
    faces = [list(range(count - 1, -1, -1)), list(range(count, count * 2))]
    for i in range(count):
        j = (i + 1) % count
        faces.append((i, j, count + j, count + i))
    mesh = bpy.data.meshes.new(name + "Mesh")
    mesh.from_pydata(verts, [], faces)
    mesh.validate()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    return finish(obj, key)


def face(parts, species, body):
    # Front is -Y. Eyes sit on the front of the head.
    eye_z = 1.28
    for side in (-1, 1):
        parts.append(ellipsoid("Eye", (side * 0.145, -0.335, eye_z), (0.075, 0.035, 0.105), "black", 1))
    muzzle_key = "white" if species in {"cat", "bunny"} else "cream2"
    if species not in {"chick", "pig"}:
        parts.append(ellipsoid("Muzzle", (0, -0.355, 1.16), (0.22, 0.07, 0.12), muzzle_key, 2))
    if species == "chick":
        parts.append(cone("Beak", (0, -0.36, 1.17), 0.085, 0.14, "orange", vertices=4))
    elif species == "pig":
        parts.append(ellipsoid("Snout", (0, -0.375, 1.15), (0.16, 0.065, 0.105), "pink2", 1))
        for side in (-1, 1):
            parts.append(ellipsoid("Nostril", (side * 0.052, -0.438, 1.16), (0.022, 0.012, 0.032), "black", 1))
    else:
        nose_key = "pink2" if species == "bunny" else "brown"
        parts.append(ellipsoid("Nose", (0, -0.427, 1.19), (0.052, 0.025, 0.04), nose_key, 1))
        parts.append(tube("MouthStem", (0, -0.447, 1.17), (0, -0.449, 1.115), 0.009, "brown", 6))
        parts.append(tube("MouthL", (0, -0.449, 1.115), (-0.045, -0.445, 1.085), 0.009, "brown", 6))
        parts.append(tube("MouthR", (0, -0.449, 1.115), (0.045, -0.445, 1.085), 0.009, "brown", 6))


def common_body(species, colors):
    parts = []
    fur, shirt, pants, shoe = colors
    # Feet, legs, torso and shirt/apron silhouette.
    for side in (-1, 1):
        parts.append(ellipsoid("Shoe", (side * 0.15, -0.045, 0.085), (0.14, 0.18, 0.085), shoe, 1))
        parts.append(tube("Leg", (side * 0.15, 0, 0.12), (side * 0.15, 0, 0.39), 0.092, fur, 8, 0.105))
    parts.append(ellipsoid("Body", (0, 0, 0.63), (0.34, 0.22, 0.38), fur, 2))
    # Clothing shells sit just outside the body so their silhouette survives the join/export.
    parts.append(ellipsoid("Shorts", (0, -0.006, 0.43), (0.345, 0.235, 0.18), pants, 1))
    parts.append(ellipsoid("Top", (0, -0.018, 0.69), (0.355, 0.238, 0.275), shirt, 2))
    # A-pose arms. This is close to the sheet while leaving clean shoulder deformation.
    for side, tag in ((-1, "R"), (1, "L")):
        parts.append(tube("UpperArm_" + tag, (side * 0.28, -0.01, 0.82),
                          (side * 0.405, -0.025, 0.67), 0.082, fur, 8, 0.07))
        parts.append(tube("Forearm_" + tag, (side * 0.405, -0.025, 0.67),
                          (side * 0.455, -0.06, 0.52), 0.07, fur, 8, 0.055))
        parts.append(ellipsoid("Hand_" + tag, (side * 0.465, -0.065, 0.49), (0.07, 0.06, 0.085), fur, 1))
    parts.append(ellipsoid("Head", (0, 0, 1.28), (0.39, 0.33, 0.37), fur, 2))
    face(parts, species, fur)
    return parts


def add_scarf(parts, key):
    parts.append(torus("Scarf", (0, 0, 0.965), 0.235, 0.055, key))
    parts.append(box("ScarfTail", (0.07, -0.245, 0.84), (0.07, 0.025, 0.17), key, 0.018))


def add_beret(parts):
    parts.append(ellipsoid("Beret", (-0.035, 0, 1.62), (0.31, 0.25, 0.075), "red", 2))
    parts.append(tube("BeretStem", (0.02, 0, 1.675), (0.005, 0, 1.75), 0.025, "red", 6, 0.015))


def add_cap(parts, key):
    parts.append(ellipsoid("Cap", (0, 0.015, 1.61), (0.31, 0.255, 0.12), key, 2))
    parts.append(box("CapBrim", (0, -0.255, 1.565), (0.25, 0.13, 0.035), key, 0.018))


def add_fedora(parts):
    parts.append(torus("FedoraBrim", (0, 0, 1.62), 0.34, 0.055, "black"))
    parts.append(ellipsoid("FedoraCrown", (0, 0, 1.72), (0.26, 0.22, 0.16), "black", 1))


def build_geometry(species):
    if species == "dog":
        # Image (10): tall oval head, long flat hanging ears, narrow apron body and short legs.
        parts = []
        for side in (-1, 1):
            parts.append(ellipsoid("Shoe", (side*.145, -.055, .075), (.145, .18, .075), "brown", 1))
            parts.append(tube("Leg", (side*.145, 0, .10), (side*.145, 0, .31), .078, "cream2", 8, .085))
            parts.append(extruded_polygon("Shorts", [
                (side*.025, .43), (side*.27, .43), (side*.25, .27), (side*.04, .27)
            ], .30, .015, "gray"))
        parts.append(ellipsoid("Torso", (0, .015, .63), (.285, .20, .34), "teal", 3))
        parts.append(extruded_polygon("Apron", [(-.275,.88),(.275,.88),(.315,.37),(-.315,.37)],
                                      .095, -.215, "teal"))
        for side in (-1, 1):
            parts.append(extruded_polygon("ApronStrap", [(side*.235,.97),(side*.18,.97),(side*.15,.84),(side*.22,.84)],
                                          .035, -.24, "teal"))
        # Cream shirt sleeves and slim paws, separated from the apron silhouette.
        for side, tag in ((-1,"R"),(1,"L")):
            parts.append(tube("Sleeve_"+tag, (side*.265,-.01,.80), (side*.37,-.025,.68), .09, "cream2", 8, .078))
            parts.append(tube("Arm_"+tag, (side*.37,-.025,.68), (side*.44,-.07,.49), .062, "cream2", 8, .050))
            parts.append(ellipsoid("Paw_"+tag, (side*.45,-.075,.465), (.065,.055,.085), "cream2", 1))
        parts.append(ellipsoid("Head", (0, 0, 1.285), (.39, .31, .39), "cream2", 2))
        # Broad, slab-like ears with the slight outward flare visible in front and back views.
        parts.append(extruded_polygon("Ear_L", [(.275,1.53),(.405,1.49),(.50,.95),(.37,.87),(.285,1.05)],
                                      .16, .025, "orange2"))
        parts.append(extruded_polygon("Ear_R", [(-.275,1.53),(-.405,1.49),(-.50,.95),(-.37,.87),(-.285,1.05)],
                                      .16, .025, "orange2"))
        # Round eyes, eyebrows and compact muzzle from the sheet.
        for side in (-1,1):
            parts.append(ellipsoid("Eye", (side*.145,-.305,1.30), (.072,.040,.092), "black", 3))
            brow = tube("Brow", (side*.19,-.323,1.43), (side*.115,-.327,1.455), .013, "brown", 5)
            parts.append(brow)
        parts.append(ellipsoid("Muzzle", (0,-.33,1.17), (.205,.075,.115), "cream2", 2))
        parts.append(ellipsoid("Nose", (0,-.405,1.20), (.052,.025,.038), "brown", 1))
        parts.append(tube("MouthStem", (0,-.428,1.18), (0,-.43,1.125), .008, "brown", 6))
        parts.append(tube("MouthL", (0,-.43,1.125), (-.043,-.427,1.095), .008, "brown", 6))
        parts.append(tube("MouthR", (0,-.43,1.125), (.043,-.427,1.095), .008, "brown", 6))
        add_scarf(parts, "red")
        # Tilted beret and the small hair tuft peeking from beneath it.
        beret = ellipsoid("Beret", (-.055,-.005,1.64), (.315,.245,.075), "red", 2)
        beret.rotation_euler[1] = math.radians(-8)
        parts.append(beret)
        parts.append(tube("BeretStem", (-.055,0,1.69), (-.075,0,1.755), .023, "red", 6, .015))
        for x in (.11,.16,.20):
            parts.append(cone("HairTuft", (x,-.02,1.56), .035, .12, "cream2", (.25,0,1), 4))
        for x,z,key in ((-.13,.66,"orange"),(.10,.62,"cream2"),(.19,.55,"olive")):
            parts.append(ellipsoid("PaintPatch", (x,-.269,z), (.055,.012,.055), key, 1))
        parts.append(ellipsoid("Tail", (0,.24,.43), (.065,.09,.085), "cream2", 2))
    elif species == "cat":
        parts = []
        for side in (-1, 1):
            parts.append(ellipsoid("Shoe", (side*.15,-.05,.075), (.14,.18,.075), "brown", 2))
            parts.append(tube("Leg", (side*.15,0,.10),(side*.15,0,.32),.075,"orange",10,.085))
            parts.append(extruded_polygon("Shorts", [(side*.025,.45),(side*.285,.45),(side*.25,.27),(side*.04,.27)],.31,.01,"gray"))
        parts.append(ellipsoid("Torso", (0,.02,.64),(.30,.21,.34),"teal",3))
        # White shirt and the pointed teal waistcoat shown in image (11).
        parts.append(extruded_polygon("Shirt", [(-.30,.88),(.30,.88),(.29,.43),(-.29,.43)],.11,-.195,"white"))
        parts.append(extruded_polygon("Vest", [(-.265,.88),(.265,.88),(.25,.51),(0,.42),(-.25,.51)],.10,-.258,"teal"))
        for side,tag in ((-1,"R"),(1,"L")):
            parts.append(tube("Sleeve_"+tag,(side*.27,-.01,.82),(side*.36,-.03,.70),.09,"white",10,.078))
            parts.append(tube("Arm_"+tag,(side*.36,-.03,.70),(side*.44,-.07,.50),.064,"orange",10,.052))
            parts.append(ellipsoid("Paw_"+tag,(side*.45,-.075,.47),(.066,.055,.085),"orange",2))
        parts.append(ellipsoid("Head",(0,0,1.29),(.385,.325,.36),"orange",3))
        for side in (-1,1):
            parts.append(extruded_polygon("Ear", [(side*.12,1.52),(side*.25,1.80),(side*.36,1.48)],.15,.015,"orange"))
            parts.append(extruded_polygon("InnerEar", [(side*.18,1.55),(side*.25,1.72),(side*.30,1.53)],.018,-.075,"inner"))
            parts.append(ellipsoid("Eye",(side*.145,-.322,1.30),(.072,.038,.095),"black",3))
            parts.append(tube("Brow",(side*.19,-.34,1.43),(side*.115,-.342,1.455),.012,"brown",6))
            for dz in (-.035,.035,.105):
                parts.append(tube("Whisker",(side*.20,-.35,1.18+dz),(side*.47,-.37,1.15+dz),.007,"brown",6))
        parts.append(ellipsoid("Muzzle",(0,-.35,1.17),(.205,.070,.115),"white",3))
        parts.append(ellipsoid("Nose",(0,-.42,1.20),(.052,.025,.038),"brown",2))
        parts.append(tube("MouthStem",(0,-.44,1.18),(0,-.442,1.12),.008,"brown",6))
        parts.append(tube("MouthL",(0,-.442,1.12),(-.045,-.44,1.09),.008,"brown",6))
        parts.append(tube("MouthR",(0,-.442,1.12),(.045,-.44,1.09),.008,"brown",6))
        # Face stripes, curved tail, scarf and cap.
        for side in (-1,1):
            for z in (1.22,1.34,1.45):
                x0, x1 = side*.275, side*.37
                parts.append(extruded_polygon("Stripe", [(x0,z+.018),(x1,z-.012),(x1,z-.042),(x0,z-.012)],
                                              .018,-.326,"orange2"))
        parts.append(tube("Tail",(.24,.15,.43),(.48,.19,.30),.075,"orange",10,.06))
        parts.append(tube("TailTip",(.48,.19,.30),(.57,-.01,.43),.06,"orange",10,.04))
        add_scarf(parts,"gold"); add_cap(parts,"gray")
        for z in (.71,.61): parts.append(ellipsoid("VestButton",(0,-.322,z),(.024,.012,.024),"gold",2))
    elif species == "chick":
        parts = []
        for side in (-1,1):
            parts.append(ellipsoid("Foot",(side*.14,-.08,.065),(.14,.19,.065),"orange",2))
            parts.append(tube("Leg",(side*.14,0,.09),(side*.14,0,.30),.065,"orange",10,.072))
        parts.append(ellipsoid("Body",(0,.02,.62),(.34,.235,.36),"yellow",3))
        parts.append(ellipsoid("OverallBody",(0,.025,.56),(.345,.242,.27),"teal",3))
        parts.append(ellipsoid("ShirtBody",(0,.015,.80),(.315,.225,.18),"white",3))
        parts.append(extruded_polygon("Shirt",[(-.29,.87),(.29,.87),(.30,.40),(-.30,.40)],.11,-.19,"white"))
        parts.append(extruded_polygon("Overalls",[(-.22,.86),(-.15,.86),(-.12,.72),(.12,.72),(.15,.86),(.22,.86),(.285,.37),(-.285,.37)],.10,-.258,"teal"))
        # Wing silhouettes replace human-looking cylindrical arms.
        for side in (-1,1):
            wing=[(side*.25,.82),(side*.38,.75),(side*.47,.47),(side*.39,.43),(side*.34,.49),(side*.29,.45),(side*.24,.55)]
            parts.append(extruded_polygon("Wing",wing,.12,-.015,"yellow"))
        parts.append(ellipsoid("Head",(0,0,1.30),(.39,.34,.37),"yellow",3))
        for side in (-1,1):
            parts.append(ellipsoid("Eye",(side*.145,-.338,1.30),(.071,.035,.095),"black",3))
        parts.append(cone("Beak",(0,-.35,1.18),.078,.14,"orange",vertices=4))
        for i,(x,h) in enumerate(((-.09,.16),(0,.22),(.09,.18))):
            parts.append(cone("Crest",(x,0,1.60),.052,h,"yellow",(x*.5,0,1),6))
        add_scarf(parts,"navy"); add_beret(parts)
        for side in (-1,1):
            parts.append(extruded_polygon("OverallStrap", [(side*.20,.88),(side*.13,.88),(side*.09,.69),(side*.16,.69)],
                                          .025,-.322,"teal"))
            parts.append(ellipsoid("OverallButton",(side*.145,-.34,.73),(.025,.012,.025),"teal",2))
            for toe_x in (-.045,0,.045):
                parts.append(cone("Toe",(side*.14+toe_x,-.19,.075),.025,.10,"orange",(toe_x*.8,-1,0),6))
        parts.append(ellipsoid("Tail",(0,.25,.45),(.07,.09,.075),"yellow",2))
    elif species == "bunny":
        parts=[]
        for side in (-1,1):
            parts.append(ellipsoid("Shoe",(side*.15,-.05,.075),(.145,.18,.075),"brown2",2))
            parts.append(tube("Leg",(side*.15,0,.10),(side*.15,0,.31),.078,"beige",10,.085))
            parts.append(extruded_polygon("Shorts",[(side*.025,.45),(side*.285,.45),(side*.255,.27),(side*.04,.27)],.31,.01,"teal"))
        parts.append(ellipsoid("Torso",(0,.02,.64),(.30,.21,.34),"tan",3))
        parts.append(extruded_polygon("Shirt",[(-.29,.88),(.29,.88),(.29,.43),(-.29,.43)],.11,-.19,"white"))
        parts.append(extruded_polygon("Vest",[(-.27,.87),(.27,.87),(.25,.49),(0,.41),(-.25,.49)],.10,-.255,"tan"))
        parts.append(extruded_polygon("CollarL",[(-.20,.87),(-.02,.87),(-.08,.72)],.025,-.322,"collar"))
        parts.append(extruded_polygon("CollarR",[(.20,.87),(.02,.87),(.08,.72)],.025,-.322,"collar"))
        for side,tag in ((-1,"R"),(1,"L")):
            parts.append(tube("Sleeve_"+tag,(side*.27,-.01,.82),(side*.36,-.03,.70),.09,"white",10,.078))
            parts.append(tube("Arm_"+tag,(side*.36,-.03,.70),(side*.44,-.07,.50),.064,"beige",10,.052))
            parts.append(ellipsoid("Paw_"+tag,(side*.45,-.075,.47),(.066,.055,.085),"beige",2))
        parts.append(ellipsoid("Head",(0,0,1.29),(.385,.325,.37),"beige",3))
        for side in (-1,1):
            parts.append(ellipsoid("Ear",(side*.17,.025,1.69),(.105,.085,.40),"beige",3))
            parts.append(ellipsoid("InnerEar",(side*.17,-.068,1.69),(.052,.014,.31),"inner",2))
            parts.append(ellipsoid("Eye",(side*.145,-.335,1.30),(.072,.035,.096),"black",3))
        parts.append(ellipsoid("Muzzle",(0,-.35,1.17),(.205,.07,.115),"white",3))
        parts.append(ellipsoid("Nose",(0,-.42,1.20),(.048,.024,.037),"pink2",2))
        parts.append(tube("MouthStem",(0,-.44,1.18),(0,-.442,1.12),.008,"brown",6))
        parts.append(tube("MouthL",(0,-.442,1.12),(-.045,-.44,1.09),.008,"brown",6))
        parts.append(tube("MouthR",(0,-.442,1.12),(.045,-.44,1.09),.008,"brown",6))
        parts.append(ellipsoid("Tail",(0,.265,.51),(.105,.10,.105),"white",3))
        add_scarf(parts,"red"); add_cap(parts,"brown2")
        for z in (.76,.68,.60): parts.append(ellipsoid("Button",(0,-.315,z),(.025,.012,.025),"brown",2))
    else:  # pig
        parts=[]
        for side in (-1,1):
            parts.append(ellipsoid("Hoof",(side*.15,-.05,.07),(.14,.18,.07),"brown",2))
            parts.append(tube("Leg",(side*.15,0,.09),(side*.15,0,.29),.083,"pink",10,.09))
            parts.append(extruded_polygon("Shorts",[(side*.025,.45),(side*.30,.45),(side*.265,.25),(side*.04,.25)],.32,.01,"brown"))
        parts.append(ellipsoid("Torso",(0,.02,.63),(.34,.235,.36),"burgundy",3))
        parts.append(extruded_polygon("Jacket",[(-.33,.90),(.33,.90),(.32,.43),(0,.38),(-.32,.43)],.12,-.235,"burgundy"))
        for side,tag in ((-1,"R"),(1,"L")):
            parts.append(tube("Sleeve_"+tag,(side*.29,-.01,.82),(side*.39,-.03,.68),.095,"burgundy",10,.082))
            parts.append(tube("Arm_"+tag,(side*.39,-.03,.68),(side*.45,-.07,.50),.067,"pink",10,.055))
            parts.append(ellipsoid("HoofHand_"+tag,(side*.46,-.075,.47),(.07,.057,.085),"brown",2))
        parts.append(ellipsoid("Head",(0,0,1.30),(.405,.34,.37),"pink",3))
        for side in (-1,1):
            parts.append(ellipsoid("FloppyEar",(side*.35,.005,1.45),(.16,.105,.19),"pink",2))
            parts.append(ellipsoid("Eye",(side*.145,-.345,1.30),(.072,.035,.096),"black",3))
        parts.append(ellipsoid("Snout",(0,-.375,1.16),(.16,.065,.105),"pink2",2))
        for side in (-1,1): parts.append(ellipsoid("Nostril",(side*.052,-.438,1.16),(.022,.012,.032),"black",2))
        parts.append(torus("CurlyTail",(0,.27,.48),.075,.022,"pink2",(math.pi/2,0,0)))
        add_scarf(parts,"olive"); add_fedora(parts)
        parts.append(extruded_polygon("ShirtInsert",[(-.13,.88),(.13,.88),(0,.68)],.025,-.318,"collar"))
        parts.append(extruded_polygon("LapelL",[(-.30,.88),(-.13,.88),(-.02,.68),(-.17,.74)],.025,-.334,"burgundy"))
        parts.append(extruded_polygon("LapelR",[(.30,.88),(.13,.88),(.02,.68),(.17,.74)],.025,-.334,"burgundy"))
        for z in (.62,.51): parts.append(ellipsoid("JacketButton",(0,-.347,z),(.026,.012,.026),"brown",2))
        parts.append(torus("Monocle",(-.145,-.38,1.30),.088,.012,"gold",(math.pi/2,0,0)))
        parts.append(tube("MonocleChain",(-.215,-.39,1.23),(-.25,-.29,.96),.008,"gold",6))
    return parts


def bones():
    result = [
        ("root", (0, 0, 0), (0, 0, .38), None),
        ("hip", (0, 0, .38), (0, 0, .55), "root"),
        ("belly", (0, 0, .55), (0, 0, .72), "hip"),
        ("chest", (0, 0, .72), (0, 0, .90), "belly"),
        ("neck", (0, 0, .90), (0, 0, .98), "chest"),
        ("head", (0, 0, .98), (0, 0, 1.53), "neck"),
    ]
    for side, tag in ((1, "L"), (-1, "R")):
        result += [
            ("arm_"+tag, (side*.27, 0, .84), (side*.405, -.025, .67), "chest"),
            ("forearm_"+tag, (side*.405, -.025, .67), (side*.455, -.06, .53), "arm_"+tag),
            ("hand_"+tag, (side*.455, -.06, .53), (side*.47, -.065, .46), "forearm_"+tag),
            ("thigh_"+tag, (side*.15, 0, .38), (side*.15, 0, .23), "hip"),
            ("shin_"+tag, (side*.15, 0, .23), (side*.15, 0, .10), "thigh_"+tag),
            ("foot_"+tag, (side*.15, 0, .10), (side*.15, -.14, .06), "shin_"+tag),
        ]
    return result


def join_meshes(parts, name):
    bpy.ops.object.select_all(action="DESELECT")
    for part in parts:
        part.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    mesh = bpy.context.object
    mesh.name = name
    mesh.data.name = name + "Mesh"
    return mesh


def normalize_mesh(mesh, target_height=1.65):
    """Uniformly normalize the full silhouette (including ears/hats) to project height."""
    z_min = min(vertex.co.z for vertex in mesh.data.vertices)
    z_max = max(vertex.co.z for vertex in mesh.data.vertices)
    factor = target_height / (z_max - z_min)
    mesh.scale = (factor, factor, factor)
    bpy.context.view_layer.objects.active = mesh
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    mesh.location.z = -z_min * factor
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)
    mesh["source_z_min"] = z_min
    mesh["normalization_scale"] = factor
    mesh["target_height"] = target_height
    return factor, z_min


def scaled_bones(source, factor, z_min):
    def point(value):
        return (value[0] * factor, value[1] * factor, (value[2] - z_min) * factor)
    return [(name, point(head), point(tail), parent) for name, head, tail, parent in source]


def render_preview(mesh, rig, path):
    if rig.animation_data:
        rig.animation_data.action = None
    bpy.context.scene.frame_set(1)
    world = bpy.data.worlds.new("PreviewWorld")
    world.color = (.055, .055, .055)
    bpy.context.scene.world = world
    bpy.ops.object.light_add(type="AREA", location=(2.8, -3.8, 4.0))
    bpy.context.object.data.energy = 900
    bpy.context.object.data.shape = "DISK"
    bpy.context.object.data.size = 4
    bpy.ops.object.light_add(type="AREA", location=(-2.4, 3.2, 3.0))
    bpy.context.object.data.energy = 450
    bpy.context.object.data.shape = "DISK"
    bpy.context.object.data.size = 3
    z_min = min(vertex.co.z for vertex in mesh.data.vertices)
    z_max = max(vertex.co.z for vertex in mesh.data.vertices)
    target_z = (z_min + z_max) * .5
    bpy.ops.object.camera_add(location=(0, -5.4, target_z))
    camera = bpy.context.object
    camera.data.type = "ORTHO"
    camera.data.ortho_scale = max(2.05, (z_max - z_min) * 1.15)
    camera.rotation_euler = (Vector((0, 0, target_z)) - camera.location).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.camera = camera
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x, scene.render.resolution_y = 640, 720
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.film_transparent = False
    os.makedirs(os.path.dirname(path), exist_ok=True)
    for suffix, location in (("_front.png", (0,-5.4,target_z)),
                             ("_side.png", (5.4,0,target_z)),
                             ("_back.png", (0,5.4,target_z))):
        camera.location = location
        camera.rotation_euler = (Vector((0,0,target_z)) - camera.location).to_track_quat("-Z","Y").to_euler()
        scene.render.filepath = path.replace("_front.png", suffix)
        bpy.ops.render.render(write_still=True)
    walk = bpy.data.actions.get("Walk")
    if walk is not None:
        rig.animation_data.action = walk
        scene.frame_set(7)
        camera.location = (0,-5.4,target_z)
        camera.rotation_euler = (Vector((0,0,target_z)) - camera.location).to_track_quat("-Z","Y").to_euler()
        scene.render.filepath = path.replace("_front.png", "_walk.png")
        bpy.ops.render.render(write_still=True)
        rig.animation_data.action = None
        scene.frame_set(1)


def build(species):
    reset_scene()
    pretty = species.capitalize()
    pieces = build_geometry(species)
    mesh = join_meshes(pieces, pretty)
    scale, source_z_min = normalize_mesh(mesh)
    rig_bones = scaled_bones(bones(), scale, source_z_min)
    rig = chibi_rig.build_armature(rig_bones, pretty + "Rig")
    tz = lambda value: (value - source_z_min) * scale
    chibi_rig.bind_weights(mesh, rig, rig_bones, rigid_above_z=tz(.96),
                           leg_top_z=tz(.40),
                           arm_region=(.25*scale, tz(.45), tz(.90)))
    chibi_rig.build_walk_ik(rig, tz(.38), tz(.23), tz(.10),
                            step=.18*scale, lift=.045*scale, arm=16)
    chibi_rig.build_idle(rig)
    chibi_rig.build_carry(rig)
    chibi_rig.build_draw(rig)
    chibi_rig.build_hold_item(rig)
    chibi_rig.build_pick_up(rig)
    art_dir = os.path.join(ART, pretty)
    os.makedirs(art_dir, exist_ok=True)
    render_preview(mesh, rig, os.path.join(art_dir, pretty + "_v3_front.png"))
    chibi_rig.export_fbx(os.path.join(UNITY, pretty + ".fbx"), mesh, rig)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(art_dir, pretty + "_rigged.blend"))
    print("[ConceptCharacters] built", pretty)


if __name__ == "__main__":
    requested = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    characters = requested or ("dog", "cat", "chick", "bunny", "pig")
    for character in characters:
        build(character)
