"""Write data/lab-fit.json from the fit's outputs (registration.json, hybrid-regions.json) and the inputs it was made on.

    python make_fit.py <work folder> <data/lab-fit.json>

The work folder holds registration.json (registration.py's output; hybrid-regions.json lies beside this script) and sources/Labs.svg.txt, the drawing as
downloaded; SHTURMAP_CACHE is Shturmap's download cache, whose map-tiles/the-lab holds the tiles the fit was made on.
`canonical_svg_hash` and `tile_set_hash` define the hashes the app checks (LabFit.cs does the same); run
`python make_fit.py --hash <svg file>` to print a drawing's hash.
"""
import hashlib, json, os, pathlib, sys
import xml.etree.ElementTree as ET

FLOORS = {'1st': 'First_Level', '2nd': 'Second_Level', 'technical': 'Technical_Level'}
RENDER = dict(width=1440, height=1172)  # render.py/rasterize.py: the SVG's viewBox 720 x 586 at scale 2
FRAME = dict(width=2048, height=1536, zoom=3, firstColumn=0, firstRow=1, columns=8, rows=6)


def canonical_svg_hash(path):
    """SHA-256 of the drawing's elements: names, attributes (without data-*), text. Not of its bytes, which tarkov.dev's
    CDN rewrites (self-closing tags, data-layer) without changing the drawing."""
    out = []

    def walk(e):
        out.append('<' + e.tag)
        for k in sorted(a for a in e.attrib if not a.startswith('data-')):
            out.append(' ' + k + '=' + e.attrib[k])
        out.append('>')
        text = ((e.text or '') + ''.join(c.tail or '' for c in e)).strip()
        if text:
            out.append(text)
        for c in e:
            walk(c)
        out.append('/')

    walk(ET.parse(path).getroot())
    return hashlib.sha256(''.join(out).encode('utf-8')).hexdigest()


def tile_set_hash(folder):
    """SHA-256 of 'x_y <sha256 of the tile file>' lines, columns then rows ascending, one line each."""
    files = sorted(pathlib.Path(folder).glob('*.png'), key=lambda p: tuple(int(v) for v in p.stem.split('_')))
    lines = ''.join(f'{p.stem} {hashlib.sha256(p.read_bytes()).hexdigest()}\n' for p in files)
    return hashlib.sha256(lines.encode('ascii')).hexdigest()


def main(work, out):
    work = pathlib.Path(work)
    registration = json.loads((work / 'registration.json').read_text())
    regions = json.loads((pathlib.Path(__file__).resolve().parent / 'hybrid-regions.json').read_text())
    cache = pathlib.Path(os.environ['SHTURMAP_CACHE'])
    floors = {}
    for f, group in FLOORS.items():
        floors[f] = dict(
            group=group,
            affine=registration[f]['affine'],
            tilesHash=tile_set_hash(cache / 'map-tiles' / 'the-lab' / f / '3'),
            regions=[dict(name=r['name'], polygon=r['polygon']) for r in regions[f]])
    fit = dict(
        version=1,
        svgUrl='https://assets.tarkov.dev/maps/svg/Labs.svg',
        svgHash=canonical_svg_hash(work / 'sources' / 'Labs.svg.txt'),
        svgAuthor='Shebuka',
        render=RENDER,
        frame=FRAME,
        floors=floors)
    pathlib.Path(out).write_text(json.dumps(fit, indent=2) + '\n')


if __name__ == '__main__':
    if sys.argv[1] == '--hash':
        print(canonical_svg_hash(sys.argv[2]))
    else:
        main(sys.argv[1], sys.argv[2])
