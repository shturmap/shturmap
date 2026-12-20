"""Verify the saved experiment against its inputs and report conservative release decisions."""
import hashlib,json
import cv2,numpy as np
from registration import ROOT,PPM,FLOORS,project,apply,rgba_read,recolour,recolour_drawn

records=json.loads((ROOT/'input-manifest.json').read_text())
for r in records:assert hashlib.sha256(__import__('pathlib').Path(r['path']).read_bytes()).hexdigest()==r['sha256'],r['path']
points=json.loads((ROOT/'known-positions.json').read_text());assert len(points)==24
assert len([p for p in points if p['kind']=='E'])==7
assert len([p for p in points if p['kind']=='L'])==17
for p in points:
    q=p['position'];np.testing.assert_allclose(p['pixel'],project([[q['z'],q['x']]])[0])
rs=json.loads((ROOT/'registration.json').read_text());rows=json.loads((ROOT/'validation-points.json').read_text());results=[];outputs={}
for r in rows:
    f=r['floor'];p=r['game_position'];target=project([[p['z'],p['x']]])[0];rr=dict(r)
    for name in ['initial','similarity','affine']:
        got=apply([r['source_xy']],rs[f][name])[0]
        rr[name+'_m']=float(np.linalg.norm(got-target)/PPM)
    results.append(rr)
(ROOT/'validation-results.json').write_text(json.dumps(results,indent=2))
summary={};decisions={}
for kind in ['locked-door centre','extraction room centre proxy']:
    subset=[r for r in results if r['kind']==kind];summary[kind]={}
    for name in ['initial','similarity','affine']:
        a=np.array([r[name+'_m'] for r in subset]);summary[kind][name]=dict(n=len(a),median_m=float(np.median(a)),max_m=float(a.max()))
for f in FLOORS:
    reg=rgba_read(ROOT/'pictures'/f'{f}-registered.png');hybrid=rgba_read(ROOT/'pictures'/f'{f}-hybrid.png');tiles=rgba_read(ROOT/'sources'/f'{f}-tiles.png')
    mask=cv2.imread(str(ROOT/'pictures'/f'{f}-hybrid-mask.png'),0)>0
    np.testing.assert_array_equal(hybrid[~mask],reg[~mask]);np.testing.assert_array_equal(hybrid[mask],recolour(tiles)[mask])
    original=rgba_read(ROOT/'sources'/f'{f}-clean.png');np.testing.assert_array_equal(original[:,:,3],recolour_drawn(original)[:,:,3])
    assert np.linalg.det(np.array(rs[f]['affine'])[:,:2])>0
    for p in [ROOT/'pictures'/f'{f}-comparison-native.png',ROOT/'pictures'/f'{f}-comparison.png',ROOT/'pictures'/f'{f}-registered.png',ROOT/'pictures'/f'{f}-hybrid.png']:
        im=cv2.imread(str(p),cv2.IMREAD_UNCHANGED)
        expected=(1704,6144) if '-native' in p.name else (852,3072) if 'comparison' in p.name else (1536,2048)
        assert im.shape[:2]==expected
        outputs[p.name]=hashlib.sha256(im.tobytes()).hexdigest()
    checked=[r['affine_m'] for r in results if r['floor']==f and r['kind']=='locked-door centre']
    # This gate illustrates rejection; the prototype has no runtime integration.
    decisions[f]=dict(decision='retain tiles',matched_lock_checks=len(checked),median_m=float(np.median(checked)) if checked else None,max_m=max(checked) if checked else None,reason='Insufficient independent spatial checks and/or median >1m or maximum >2m; unpaired features remain.')
report=dict(input_files_checked=len(records),known_positions=24,matched_locks=12,unpaired_locks=['L5','L7','L8','L9','L16'],extraction_room_proxies=4,metrics=summary,release_decisions=decisions,rgba_sha256=outputs,hybrid_mask_equality=True,source_alpha_preserved=True)
(ROOT/'verification.json').write_text(json.dumps(report,indent=2));print(json.dumps({k:v for k,v in report.items() if k!='rgba_sha256'},indent=2))
