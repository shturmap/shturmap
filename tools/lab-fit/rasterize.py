"""Render clean per-floor artwork and structural-only layers, retaining the shared viewBox."""
import json, pathlib, xml.etree.ElementTree as ET
from playwright.sync_api import sync_playwright
import os
ROOT=pathlib.Path(os.environ.get('LAB_FIT_WORK',pathlib.Path.cwd())).resolve()
# The headless Chromium shell Playwright installed (LAB_FIT_CHROMIUM: path of its executable).
CHROMIUM=os.environ['LAB_FIT_CHROMIUM']
NS='{http://www.w3.org/2000/svg}'
ET.register_namespace('',NS[1:-1])
ET.register_namespace('xlink','http://www.w3.org/1999/xlink')
floors={'1st':'First_Level','2nd':'Second_Level','technical':'Technical_Level'}
with sync_playwright() as p:
 b=p.chromium.launch(executable_path=CHROMIUM,headless=True,args=['--no-sandbox'])
 page=b.new_page(viewport={'width':1440,'height':1172},device_scale_factor=1)
 boxes={}
 for floor,gid in floors.items():
  for structural in [False,True]:
   tree=ET.parse(ROOT/'sources/Labs.svg.txt');r=tree.getroot();r.set('width','1440');r.set('height','1172')
   for e in list(r):
    if e.tag==NS+'g' and e.get('id')!=gid:r.remove(e)
    if e.tag==NS+'style':r.remove(e)
   group=r.find(NS+'g');group.attrib.pop('class',None)
   for e in list(group):
    if e.get('id')=='Arrows' or (structural and e.get('id')=='Details'):group.remove(e)
   out=ROOT/'sources'/f'{floor}-{"walls" if structural else "clean"}.svg';tree.write(out)
   page.set_content('<style>html,body{margin:0;background:transparent}</style>'+ET.tostring(r,encoding='unicode'))
   page.locator('svg').screenshot(path=str(out.with_suffix('.png')),omit_background=True)
   if not structural:
    boxes[floor]=page.evaluate('''() => [...document.querySelectorAll('svg>g>g')].filter(g=>g.id==='Doors').flatMap(g=>[...g.children]).map((e,i)=>{const b=e.getBBox();return {index:i,tag:e.tagName,style:e.getAttribute('style'),x:b.x,y:b.y,w:b.width,h:b.height}})''')
 b.close()
(ROOT/'sources/door-boxes.json').write_text(json.dumps(boxes,indent=2))
