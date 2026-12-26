"""Blender 4.5: run headless with --python-exit-code 1 to verify the exported FBXs."""
from pathlib import Path
import bpy
import numpy as np

folder = Path(__file__).resolve().parents[2]/'Assets/Art/Arsenal/Resources/Arsenal'
models = sorted(folder.glob('*.fbx'))
assert len(models) == 45
counts = []
for model in models:
    for i, file in enumerate((model,folder/'Distance'/(model.stem+'LOD.fbx'))):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=str(file))
        parts=sorted(bpy.data.objects,key=lambda obj: obj.name)
        assert len(parts)==6, (file, [o.name for o in parts])
        codes=set()
        corners=[]
        triangles=[]
        for rank,obj in enumerate(parts):
            assert obj.name.startswith('Rank'+str(rank)+'_'),(file,obj.name)
            mesh = obj.data
            assert obj.type == 'MESH' and not obj.animation_data
            assert np.isfinite(obj.bound_box).all() and max(obj.dimensions) > .001
            colors = mesh.color_attributes['Metal']
            arr = np.empty(len(colors.data)*4,dtype=np.float32)
            colors.data.foreach_get('color',arr)
            codes.update(np.rint(arr[3::4]*8).astype(int))
            assert len(mesh.loop_triangles)>0
            triangles.append(len(mesh.loop_triangles))
            corners.extend(np.array(obj.bound_box)*np.array(obj.scale))
        assert {0,2,5}.issubset(codes) and min(codes)>=0 and max(codes)<=8,(file,codes)
        if model.stem in ('VigilSword','VigilGreatsword'):
            assert 8 in codes, file
        bounds=np.ptp(corners,axis=0)
        if i == 0:
            counts.append(np.cumsum(triangles))
            size = bounds
        else:
            assert np.allclose(size,bounds,rtol=.1,atol=.003),(file,size,bounds)
            assert sum(triangles)<counts[-1][-1]*.32,(file,triangles,counts[-1])
print('Checked 45 pairs of six-layer FBXs, material channels and LOD bounds.')
print('Triangle counts by tier, min/max:',np.min(counts,axis=0),np.max(counts,axis=0))
