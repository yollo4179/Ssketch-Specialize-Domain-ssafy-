import bpy, math, os
from mathutils import Vector
path = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)),
                                     "..", "..", "Art", "Bunny", "bunny_prepared.blend"))
bpy.ops.wm.open_mainfile(filepath=path)
OUT = r"C:\Users\SSAFY\AppData\Local\Temp\claude\C--Users-SSAFY-specialized-project\e51530df-e351-4d0f-a081-753924a8ec1a\scratchpad\bunny"
os.makedirs(OUT, exist_ok=True)

ld = bpy.data.lights.new("K","AREA"); ld.energy=400; ld.size=4
lt = bpy.data.objects.new("K", ld); lt.location=(2.4,-3.2,3.4)
lt.rotation_euler=(math.radians(48),0,math.radians(38)); bpy.context.collection.objects.link(lt)
w = bpy.data.worlds.new("W"); w.use_nodes=True
next(n for n in w.node_tree.nodes if n.type=="BACKGROUND").inputs[0].default_value=(0.22,0.22,0.22,1)
bpy.context.scene.world = w
cd = bpy.data.cameras.new("C"); cd.lens=70
cam = bpy.data.objects.new("C", cd); bpy.context.collection.objects.link(cam)
bpy.context.scene.camera = cam
sc = bpy.context.scene
sc.render.engine="BLENDER_EEVEE"; sc.render.resolution_x=760; sc.render.resolution_y=760

target = Vector((0,0,0.82)); dist=3.4
for name, yaw, tz, d in (("prep_front",0,0.82,3.4), ("prep_side",90,0.82,3.4), ("prep_legs",0,0.22,1.1)):
    a=math.radians(yaw); t=Vector((0,0,tz))
    cam.location=(t.x+d*math.sin(a), t.y-d*math.cos(a), t.z+d*0.10)
    cam.rotation_euler=(t-Vector(cam.location)).to_track_quat("-Z","Y").to_euler()
    sc.render.filepath=os.path.join(OUT, name+".png")
    bpy.ops.render.render(write_still=True); print("렌더:", sc.render.filepath)
