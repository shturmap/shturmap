"""Offline Lab registration experiment; game coordinates are (z, x), pixels are native cached PNG pixels."""
import json, os, pathlib
import cv2
import numpy as np
from scipy.ndimage import map_coordinates
from scipy.optimize import minimize

# The work folder holds sources/ (inputs, see README.md) and receives every output; the cache is Shturmap's download cache.
ROOT=pathlib.Path(os.environ.get('LAB_FIT_WORK',pathlib.Path.cwd())).resolve()
CACHE=pathlib.Path(os.environ['SHTURMAP_CACHE'])
MAP_CONFIG=json.loads((ROOT/'sources/lab-map-config.json').read_text())['maps'][0]
assert MAP_CONFIG['coordinateRotation']==270
assert MAP_CONFIG['transform'][0]==MAP_CONFIG['transform'][2]
PPM=8*MAP_CONFIG['transform'][0]*256/MAP_CONFIG['tileSize']
FLOORS=('1st','2nd','technical')

def project(points):
    p=np.asarray(points,float)
    t=MAP_CONFIG['transform']
    return (p*[t[0],t[2]]+[t[1],t[3]])*8*256/MAP_CONFIG['tileSize']-[0,256]

def apply(points,matrix):
    p=np.asarray(points,float)
    return p @ np.asarray(matrix)[:,:2].T+np.asarray(matrix)[:,2]

def hybrid_image(candidate,tiles,mask):
    return np.where(mask[:,:,None],tiles,candidate)

def edges(rgba,structural=False):
    a=rgba[:,:,3:4]/255.
    rgb=(rgba[:,:,:3]*a+221*(1-a)).astype(np.uint8)
    e=cv2.Canny(cv2.cvtColor(rgb,cv2.COLOR_RGB2GRAY),50,130)
    if structural:
        h=cv2.morphologyEx(e,cv2.MORPH_OPEN,np.ones((1,15),np.uint8))
        v=cv2.morphologyEx(e,cv2.MORPH_OPEN,np.ones((15,1),np.uint8))
        e=h|v
    return e

def fit_edges(source,target,initial,ppm=PPM,affine=False):
    """Robust distance-transform fit. Uses image edges only, never known game positions."""
    sy,sx=np.nonzero(source)
    step=max(1,len(sx)//10000)
    points=np.column_stack([sx[::step],sy[::step]]).astype(float)
    distance=cv2.distanceTransform(255-target,cv2.DIST_L2,cv2.DIST_MASK_PRECISE)
    # Smooth the distance field enough to escape subpixel nearest-edge minima.
    field=cv2.GaussianBlur(distance,(0,0),1.2).astype(float)
    initial=np.asarray(initial,float)
    base=apply(points,initial)
    centre=base.mean(axis=0)
    rel=base-centre
    def move(p):
        if affine:
            linear=np.array([[1+p[0],p[1]],[p[2],1+p[3]]]);shift=p[4:6]
        else:
            co,si=np.cos(p[1])*np.exp(p[0]),np.sin(p[1])*np.exp(p[0])
            linear=np.array([[co,-si],[si,co]]);shift=p[2:4]
        return rel @ linear.T+centre+shift,linear,shift
    def residual(p):
        pts,_,_=move(p)
        return map_coordinates(field,[pts[:,1],pts[:,0]],order=1,mode='constant',cval=30*ppm)
    limit=10*ppm
    bounds=([-0.12,-.08,-.08,-.12,-limit,-limit],[.12,.08,.08,.12,limit,limit]) if affine else ([-.12,-.08,-limit,-limit],[.12,.08,limit,limit])
    p=np.zeros(6 if affine else 4)
    # Coarse translation search keeps the optimizer from settling on adjacent furniture lines.
    best=float(np.mean(np.minimum(residual(p),4*ppm)**2))
    for dx in [-2*ppm,0,2*ppm]:
        for dy in [-2*ppm,0,2*ppm]:
            trial=p.copy();trial[-2:]=[dx,dy]
            cost=float(np.mean(np.minimum(residual(trial),4*ppm)**2))
            if cost<best:best,p=cost,trial
    def objective(p):
        r=residual(p)/(1.5*ppm)
        return float(np.mean(np.sqrt(1+r*r)-1))
    fit=minimize(objective,p,method='Powell',bounds=list(zip(*bounds)),options=dict(maxiter=120,xtol=1e-6,ftol=1e-7))
    _,linear,shift=move(fit.x)
    matrix=np.column_stack([linear @ initial[:,:2],linear @ (initial[:,2]-centre)+centre+shift])
    before=residual(np.zeros_like(p))/ppm;after=residual(fit.x)/ppm
    info=dict(samples=len(points),edge_before_median_m=float(np.median(before)),edge_after_median_m=float(np.median(after)),edge_before_p95_m=float(np.percentile(before,95)),edge_after_p95_m=float(np.percentile(after,95)),parameters=fit.x.tolist(),converged=bool(fit.success))
    return matrix,info

def initial_matrix():
    c=json.loads((ROOT/'sources/prior-calibration.json').read_text())
    a,j=c['a_real'],c['a_imag'];n=a*a+j*j
    inv=np.array([[a,j],[-j,a]])/n
    return np.column_stack([PPM*inv/2,project([[0,0]])[0]-PPM*inv @ np.array([c['offset_u'],c['offset_v']])])

def rgba_read(path):
    a=cv2.imread(str(path),cv2.IMREAD_UNCHANGED)
    return cv2.cvtColor(a,cv2.COLOR_BGRA2RGBA)

def write(path,im):
    cv2.imwrite(str(path),cv2.cvtColor(im,cv2.COLOR_RGBA2BGRA))

def recolour(rgba):
    """Discrete colours from style_common.css; no geometry or alpha changes."""
    rgb=rgba[:,:,:3].astype(float);luma=rgb @ np.array([.2126,.7152,.0722]);chroma=rgb.max(2)-rgb.min(2)
    palette=np.array([[26,38,50],[55,65,76],[112,119,127],[198,194,194],[74,107,150],[20,64,67],[89,55,0]],np.uint8)
    cls=np.digitize(luma,[54,102,156]);r,g,b=np.moveaxis(rgb,2,0)
    blue=(chroma>=32)&(b>=r)&(b>=g);green=(chroma>=32)&(~blue)&(g>r)&(g>b);red=(chroma>=32)&(~blue)&(~green)&(r>g)&(r>b)
    cls[blue]=4;cls[green]=5;cls[red]=6
    out=rgba.copy();out[:,:,:3]=palette[cls];return out

def recolour_drawn(rgba):
    """Neutralise drawn room tints, retaining cyan fixtures as water and red doors as locked."""
    rgb=rgba[:,:,:3].astype(float);luma=rgb @ np.array([.2126,.7152,.0722]);r,g,b=np.moveaxis(rgb,2,0)
    palette=np.array([[26,38,50],[55,65,76],[112,119,127],[198,194,194],[74,107,150]],np.uint8)
    cls=np.full(luma.shape,2,dtype=np.uint8)
    cls[luma<72]=1;cls[luma<32]=0;cls[luma>=170]=3
    # Blue/yellow/pink paint denotes rooms, not water/wood/vegetation.
    chroma=rgb.max(2)-rgb.min(2)
    cls[(chroma>20)&(luma>=50)&(luma<170)]=2
    cls[(r>150)&(g<45)&(b<45)]=1
    cls[(g>150)&(b>150)&(r<80)]=4
    out=rgba.copy();out[:,:,:3]=palette[cls];return out

def run():
    prior=ROOT/'sources/prior-calibration.json'
    assert prior.exists(),'sources/prior-calibration.json (the starting transform) is missing; see README.md'
    initial=initial_matrix();all_info={}
    for floor in FLOORS:
        candidate=rgba_read(ROOT/'sources'/f'{floor}-clean.png')
        structure=rgba_read(ROOT/'sources'/f'{floor}-walls.png')
        target=rgba_read(ROOT/'sources'/f'{floor}-tiles.png')
        se,te=edges(structure,True),edges(target,True)
        sim,si=fit_edges(se,te,initial)
        aff,ai=fit_edges(se,te,sim,affine=True)
        all_info[floor]=dict(initial=initial.tolist(),similarity=sim.tolist(),affine=aff.tolist(),similarity_info=si,affine_info=ai)
        for name,m in [('initial',initial),('similarity',sim),('affine',aff)]:
            transformed=cv2.warpAffine(recolour_drawn(candidate),m,(target.shape[1],target.shape[0]),flags=cv2.INTER_LINEAR)
            write(ROOT/'pictures'/f'{floor}-{name}.png',transformed)
        cv2.imwrite(str(ROOT/'sources'/f'{floor}-target-edges.png'),te)
        cv2.imwrite(str(ROOT/'sources'/f'{floor}-source-edges.png'),se)
        print(floor,all_info[floor],flush=True)
    (ROOT/'registration.json').write_text(json.dumps(all_info,indent=2))

if __name__=='__main__':run()
