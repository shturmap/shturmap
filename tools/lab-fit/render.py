"""Rebuild cached mosaics, the selected affine comparison, overlays and hybrid evidence."""
import hashlib,json,pathlib
import cv2
import numpy as np
from PIL import Image,ImageDraw,ImageFont
from registration import ROOT,CACHE,FLOORS,PPM,project,apply,rgba_read,recolour,recolour_drawn,write,hybrid_image,edges

FONT='/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf'
def font(n):return ImageFont.truetype(FONT,n)
def snapshot():
    records=[]
    for p in [CACHE/'tarkov-dev/tarkov-dev_maps.json',CACHE/'tarkov-dev/pve_maps.json']:
        data=p.read_bytes();records.append(dict(path=str(p),sha256=hashlib.sha256(data).hexdigest(),bytes=len(data)))
    current=next(x for x in json.loads((CACHE/'tarkov-dev/tarkov-dev_maps.json').read_text()) if x['normalizedName']=='the-lab')
    assert current==json.loads((ROOT/'sources/lab-map-config.json').read_text()),'Map configuration changed; review projection before proceeding.'
    for f in FLOORS:
        out=Image.new('RGBA',(2048,1536))
        paths=sorted((CACHE/'map-tiles/the-lab'/f/'3').glob('*.png'))
        expected={f'{x}_{y}.png' for x in range(8) for y in range(1,7)}
        assert {p.name for p in paths}==expected,'Tile extent changed; review stitching and region masks.'
        for p in paths:
            data=p.read_bytes();records.append(dict(path=str(p),sha256=hashlib.sha256(data).hexdigest(),bytes=len(data)))
            x,y=map(int,p.stem.split('_'));im=Image.open(p).convert('RGBA');assert im.size==(256,256)
            out.paste(im,(x*256,(y-1)*256))
        out.save(ROOT/'sources'/f'{f}-tiles.png')
    for p in [ROOT/'sources/Labs.svg.txt',ROOT/'sources/css.txt',ROOT/'sources/prior-calibration.json',ROOT/'sources/lab-map-config.json',ROOT/'sources/lab-pve.json']:
        data=p.read_bytes();records.append(dict(path=str(p),sha256=hashlib.sha256(data).hexdigest(),bytes=len(data)))
    (ROOT/'input-manifest.json').write_text(json.dumps(records,indent=2))

def known_positions():
    lab=json.loads((ROOT/'sources/lab-pve.json').read_text());points=[]
    for kind,key in [('E','extracts'),('L','locks')]:
        for i,e in enumerate(lab[key],1):
            p=e['position']
            f='1st' if kind=='E' and i in (1,6) else 'technical' if p['y']<-.9 else '2nd' if p['y']>=3 and -271<=p['x']<=-101 and -422<=p['z']<=-270 else '1st'
            points.append(dict(id=kind+str(i),kind=kind,name=e.get('name',e.get('key')),floor=f,position=p,pixel=project([[p['z'],p['x']]])[0].tolist(),outline=e.get('outline')))
    return points

def display(im,points,show_regions=None):
    bg=Image.new('RGBA',(2048,1536),'#e4e6e8');bg.alpha_composite(Image.fromarray(im));d=ImageDraw.Draw(bg)
    if show_regions:
        for r in show_regions:d.line([tuple(p) for p in r['polygon']]+[tuple(r['polygon'][0])],fill='#df8700',width=3)
    matched={q['id'] for q in json.loads((ROOT/'validation-points.json').read_text()) if q['kind']=='locked-door centre'}
    for p in points:
        x,y=p['pixel'];colour='#bd0074' if p['kind']=='E' else '#00607d' if p['id'] in matched else '#c37100'
        if p['outline']:
            line=project([[v['z'],v['x']] for v in p['outline']]);line=[tuple(v) for v in line];d.line(line+[line[0]],fill=colour,width=3)
        if p['kind']=='E':d.ellipse((x-10,y-10,x+10,y+10),fill='white',outline=colour,width=3)
        else:d.rectangle((x-8,y-8,x+8,y+8),fill='white',outline=colour,width=3)
        # Alternate labels for paired neighbouring doors without moving their marker coordinates.
        number=int(p['id'][1:]);tx=x+13;ty=y-28 if number%2 else y+10
        text=p['id'];box=d.textbbox((tx,ty),text,font=font(22));d.rectangle((box[0]-2,box[1]-1,box[2]+2,box[3]+1),fill='#ffffffdf');d.text((tx,ty),text,font=font(22),fill=colour)
    d.line([(1640,1450),(1640+50*PPM,1450)],fill='#20252a',width=5);d.text((1680,1460),'50 m',font=font(25),fill='#20252a')
    return bg.convert('RGB')

def run():
    snapshot();rs=json.loads((ROOT/'registration.json').read_text());regions=json.loads((ROOT/'hybrid-regions.json').read_text());positions=known_positions();coverage=[];info={}
    for f in FLOORS:
        target=rgba_read(ROOT/'sources'/f'{f}-tiles.png');candidate=rgba_read(ROOT/'sources'/f'{f}-clean.png');m=np.array(rs[f]['affine'])
        registered=cv2.warpAffine(recolour_drawn(candidate),m,(2048,1536),flags=cv2.INTER_LINEAR)
        write(ROOT/'pictures'/f'{f}-registered.png',registered)
        for variant in ['initial','similarity','affine']:
            write(ROOT/'pictures'/f'{f}-{variant}.png',cv2.warpAffine(recolour_drawn(candidate),np.array(rs[f][variant]),(2048,1536)))
        mask=np.zeros((1536,2048),np.uint8)
        for r in regions[f]:cv2.fillPoly(mask,[np.array(r['polygon'],np.int32)],255)
        hybrid=hybrid_image(registered,recolour(target),mask.astype(bool));write(ROOT/'pictures'/f'{f}-hybrid.png',hybrid)
        cv2.imwrite(str(ROOT/'pictures'/f'{f}-hybrid-mask.png'),mask)
        # Coverage only: distance to any rendered geometry is not landmark registration error.
        for name,im in [('initial',cv2.warpAffine(candidate,np.array(rs[f]['initial']),(2048,1536))),('registered',registered),('hybrid',hybrid)]:
            dist=cv2.distanceTransform((im[:,:,3]<128).astype(np.uint8),cv2.DIST_L2,cv2.DIST_MASK_PRECISE)
            for p in [p for p in positions if p['floor']==f]:
                x,y=p['pixel'];gap=float(cv2.getRectSubPix(dist,(1,1),(x,y))[0,0]/PPM)
                coverage.append(dict(id=p['id'],floor=f,model=name,distance_to_any_geometry_m=gap))
        pts=[p for p in positions if p['floor']==f]
        panels=[display(target,pts),display(registered,pts),display(hybrid,pts,regions[f])]
        titles=['labs_v4 cached tiles','Labs.svg / per-floor affine / CSS palette','Hybrid / tiles inside amber boundaries']
        big=Image.new('RGB',(6144,1704),'white');d=ImageDraw.Draw(big)
        for j,(im,title) in enumerate(zip(panels,titles)):
            d.text((j*2048+20,18),f'{f}: {title}',font=font(32),fill='#222');big.paste(im,(j*2048,76))
        d.text((20,1620),'E: extraction centroid + volume | cyan L: 12 checked doors | amber L: 5 unpaired locks | marker coordinates identical in all panels',font=font(29),fill='#222')
        d.text((20,1660),'SVG: Shebuka / tarkov-dev-svg-maps contributors, CC BY-NC-SA 4.0. Recoloured and warped. Tiles: Tarkov.dev; artwork rights unverified.',font=font(25),fill='#333')
        big.save(ROOT/'pictures'/f'{f}-comparison-native.png');big.resize((3072,852),Image.Resampling.LANCZOS).save(ROOT/'pictures'/f'{f}-comparison.png')
        # Full-resolution edge diagnostic exposes residual walls and silhouette disagreements.
        te=edges(target,True)>0;se=cv2.warpAffine(edges(rgba_read(ROOT/'sources'/f'{f}-walls.png'),True),m,(2048,1536))>80
        diag=np.full((1536,2048,3),245,np.uint8);diag[te]=[25,80,170];diag[se]=[215,45,65];diag[te&se]=[15,15,15]
        Image.fromarray(diag).save(ROOT/'pictures'/f'{f}-edge-overlay.png')
        info[f]=dict(hybrid_regions=regions[f],tile_pixels_in_patches=int(np.sum((mask>0)&(target[:,:,3]>=128))),total_tile_foreground=int(np.sum(target[:,:,3]>=128)),registered_matrix=m.tolist())
    (ROOT/'known-positions.json').write_text(json.dumps(positions,indent=2));(ROOT/'coverage.json').write_text(json.dumps(coverage,indent=2));(ROOT/'render-info.json').write_text(json.dumps(info,indent=2))
    # Inspect missing gate, technical corridor and dense matched doors at a common native scale.
    for name,f,box in [('parking','1st',(0,260,650,650)),('sewage','technical',(1170,890,1800,1320)),('security-doors','2nd',(970,180,1230,420))]:
        ims=[Image.open(ROOT/'pictures'/f'{f}-comparison-native.png').crop((j*2048+box[0],76+box[1],j*2048+box[2],76+box[3])) for j in range(3)]
        w,h=ims[0].size;out=Image.new('RGB',(w*3,h+50),'white');d=ImageDraw.Draw(out)
        for j,im in enumerate(ims):out.paste(im,(j*w,50));d.text((j*w+8,12),['Tiles','Registered SVG','Hybrid'][j],font=font(22),fill='black')
        out.save(ROOT/'pictures'/f'closeup-{name}.png')
    print('Rendered three native and overview comparisons, three close-ups and edge diagnostics.')
if __name__=='__main__':run()
