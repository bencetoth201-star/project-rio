# Erzeugt die Schildertexte der Bruecke Rio-Niteroi als flache Dreiecksnetze.
# Aufruf (Blender 5.x):
#   blender --background --factory-startup --python schrift_blender.py
# Liest schrift_texte.json im selben Ordner und schreibt bruecke_schrift.json:
# je Text die 2D-Punkte (Schriftgroesse 1, x nach rechts, y nach oben) und Dreiecke.
import bpy, bmesh, json, os

ordner = os.path.dirname(os.path.abspath(__file__))
font = bpy.data.fonts.load(r"C:\Windows\Fonts\arialbd.ttf")
texte = json.load(open(os.path.join(ordner, "schrift_texte.json"), encoding="utf-8"))
liste = []
for k, s in texte.items():
    cu = bpy.data.curves.new(k, 'FONT')
    cu.body = s
    cu.font = font
    cu.size = 1.0
    cu.resolution_u = 4
    ob = bpy.data.objects.new(k, cu)
    bpy.context.scene.collection.objects.link(ob)
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=0.0001)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bm.verts.index_update()
    v, t = [], []
    for vert in bm.verts:
        v += [round(vert.co.x, 4), round(vert.co.y, 4)]
    for f in bm.faces:
        t += [f.verts[0].index, f.verts[1].index, f.verts[2].index]
    liste.append({"k": k, "v": v, "t": t})
    bm.free()
with open(os.path.join(ordner, "bruecke_schrift.json"), "w", encoding="utf-8") as f:
    json.dump({"liste": liste}, f, separators=(",", ":"))
print("Schrift geschrieben:", len(liste), "Texte")
