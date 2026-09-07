"""Re-import generated character FBXs and report structural integrity."""

import os
import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "Game", "Features",
                                     "Player", "Models", "ConceptCharacters"))

failed = False
for name in ("Dog", "Cat", "Chick", "Bunny", "Pig"):
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    for action in list(bpy.data.actions):
        bpy.data.actions.remove(action)
    bpy.ops.import_scene.fbx(filepath=os.path.join(ROOT, name + ".fbx"))
    meshes = [obj for obj in bpy.context.scene.objects if obj.type == "MESH"]
    rigs = [obj for obj in bpy.context.scene.objects if obj.type == "ARMATURE"]
    verts = sum(len(obj.data.vertices) for obj in meshes)
    faces = sum(len(obj.data.polygons) for obj in meshes)
    triangles = 0
    world_z = []
    for obj in meshes:
        obj.data.calc_loop_triangles()
        triangles += len(obj.data.loop_triangles)
        world_z.extend((obj.matrix_world @ vertex.co).z for vertex in obj.data.vertices)
    height = max(world_z) - min(world_z) if world_z else 0
    bones = sum(len(obj.data.bones) for obj in rigs)
    actions = len(bpy.data.actions)
    ok = (len(meshes) == 1 and len(rigs) == 1 and verts > 0 and faces > 0 and
          bones == 18 and actions >= 6 and triangles <= 6000 and abs(height - 1.65) <= .01)
    failed |= not ok
    print(f"[VERIFY] {name}: ok={ok} meshes={len(meshes)} rigs={len(rigs)} "
          f"verts={verts} faces={faces} triangles={triangles} height={height:.3f}m "
          f"bones={bones} actions={actions}")

if failed:
    raise RuntimeError("One or more concept character FBXs failed verification")
