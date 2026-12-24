"""Packs the captures into pictures/ and the friends' name tags into tags.js: python pack.py <capture folder>"""
from PIL import Image; import glob, json, os, sys
for f in sorted(glob.glob(sys.argv[1] + '/*.png')):
    n = os.path.basename(f)[:-4]
    if not n.startswith(('home-', 'venue-', 'map-', 'win-', 'draw-', 'race-', 'fly-', 'tile-')): continue
    i = Image.open(f).convert('RGB')
    if i.width / i.height > 2.3:  # taken 1096 wide: the course moves left, so that the buttons have the right side
        k, step = i.height / 440, int(n[-2:]) / 12 if n.startswith('fly') else 1
        x = round((70 + 70 * step) * k); i = i.crop((x, 0, x + round(956 * k), i.height))
    if n.startswith('map'): i.thumbnail((560, 560))
    i.save(f'pictures/{n}.webp', quality=60 if n.startswith('fly') else 78, method=6)
tags = {os.path.basename(f)[:-10]: json.load(open(f)) for f in sorted(glob.glob(sys.argv[1] + '/*.tags.json'))}
if tags: open('tags.js', 'w', newline='\n').write("// Where each friend's car stands in a picture, in its points. Made by capture.mjs and pack.py.\nconst TAGS = " + json.dumps(tags, separators=(',', ':')) + ';\n')
