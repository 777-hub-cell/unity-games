"""Run from repo root with the three.js ferrari.glb path. See CREDITS.md."""
import gzip, hashlib, json, struct, sys
from pathlib import Path
import numpy as np
from scipy.spatial.transform import Rotation
import DracoPy, meshoptimizer as mo
from embreex.rtcore_scene import EmbreeScene
from embreex.mesh_construction import TriangleMesh

data = Path(sys.argv[1]).read_bytes()
assert hashlib.sha256(data).hexdigest() == 'cafe3f48da6797aa9bde75ca768bc5b57db366575fd233e90df186ae988a876e'
size = struct.unpack_from('<I',data,12)[0]
g = json.loads(data[20:20+size])
buf = data[28+size:]
parts = []
pivots = [np.zeros(3)]
def visit(i,t,r,group):
    node = g['nodes'][i]
    t = t + r @ node['translation']
    r = r @ Rotation.from_quat(node['rotation']).as_matrix()
    if node['name'].startswith('wheel_'):
        group = len(pivots)
        pivots.append(t)
    if 'mesh' in node:
        p = g['meshes'][node['mesh']]['primitives'][0]
        v = g['bufferViews'][p['extensions']['KHR_draco_mesh_compression']['bufferView']]
        j = v['byteOffset']
        d = DracoPy.decode(buf[j:j+v['byteLength']])
        mat = p['material']
        if node['name'] == 'brake': mat = 17
        if node['name'] == 'rim_'+g['nodes'][i]['name'][-2:]: mat = 18
        parts.append((group,mat,(d.points@r.T+t).astype('f'),(d.normals@r.T).astype('f'),d.faces.astype('I')))
    for c in node.get('children',[]): visit(c,t,r,group)
visit(0,np.zeros(3),np.diag([1,1,-1]),0)
print('pivots',pivots)
scene=EmbreeScene()
geo=[TriangleMesh(scene,p,f.astype('i')) for _,m,p,n,f in parts if m!=9]
rng=np.random.default_rng(89)
def bake(p,n):
    # Soft occlusion in seams, wheel wells, engine bay and cabin
    lit=np.zeros(len(p))
    for _ in range(36):
        a=rng.normal(size=p.shape).astype('f')
        a=a/np.linalg.norm(a,axis=1)[:,None]+n
        rays=a/np.maximum(.001,np.linalg.norm(a,axis=1))[:,None]
        hit=scene.run(p+n*.003,rays,query='DISTANCE')
        lit+=np.clip(hit/.55,0,1)**.6
    return np.rint((.13+.87*lit/36)*255).astype('u1')
for low in [False,True]:
    raw=bytearray()
    for k in [0,1,2,3,4,5]:
        vs=[]; fs=[]; offset=0
        for group,m,p,n,f in parts:
            if (5 if m==9 else group)!=k: continue
            if low and m in (0,6,7,11,13,15): continue
            # Source includes both windings. Render one two-sided shell.
            _,weld=np.unique(p,axis=0,return_inverse=True)
            _,first=np.unique(np.sort(weld[f],axis=1),axis=0,return_index=True)
            f=f[np.sort(first)]
            ratio=(.24 if low else .94) if m in (14,9,8,18) else (.09 if low else .42)
            if low:
                import fast_simplification as dec
                from scipy.spatial import cKDTree
                coords,ix=np.unique(p,axis=0,return_inverse=True)
                q,faces=dec.simplify(coords,ix[f].astype('i'),target_reduction=1-ratio)
                if not len(faces): continue
                n=n[cKDTree(p).query(q)[1]]
                p=q.astype('f')
                f=faces.astype('I')
                ratio=1
            dest=np.empty(f.size,'I')
            count=mo.simplify(dest,f.ravel(),p,target_index_count=min(f.size,max(60,int(f.size*ratio))),target_error=.012 if low else .0025,options=2)
            ids,ix=np.unique(dest[:count],return_inverse=True)
            pos=p[ids]; norm=n[ids]
            ao=np.maximum(bake(pos,norm),bake(pos,-norm)) if not low and m!=9 else np.full(len(pos),210,'u1')
            center=pivots[k] if 1<=k<=4 else pivots[0]
            packed=np.empty((len(ids),11),'u1')
            packed[:,:6]=np.rint((pos-center)*10000).astype('<i2').view('u1')
            packed[:,6:9]=np.rint(norm*127).astype('i1').view('u1')
            packed[:,9]=m;packed[:,10]=ao
            vs.append(packed);fs.append(ix+offset);offset+=len(pos)
        v=np.vstack(vs);tri=np.concatenate(fs)
        print(low,k,len(v),len(tri)//3,v[:,-1].mean(),flush=True)
        pivot=pivots[k] if k<5 else pivots[0]
        raw.extend(struct.pack('<3f2i',*pivot,len(v),len(tri)))
        raw.extend(v.tobytes());raw.extend(tri.astype('<u4' if len(v)>65535 else '<u2').tobytes())
    dest=Path('Assets/Resources/'+('Rival' if low else 'Italia')+'.bytes')
    dest.write_bytes(gzip.compress(raw,compresslevel=7,mtime=0))
    print(dest,dest.stat().st_size)
