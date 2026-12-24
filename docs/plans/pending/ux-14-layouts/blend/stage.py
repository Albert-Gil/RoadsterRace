# Collects the page and everything it shows in one flat folder for the owner's private page: python stage.py <folder>
# The comparison pictures and the flights become a few packs (name.js), which the page fetches when it first needs them.
import base64, glob, os, shutil, sys
here, out = os.path.dirname(os.path.abspath(__file__)), os.path.abspath(sys.argv[1]); os.chdir(here); game, public = '../redesign/pictures/', '../../../../../public/assets/'
if os.path.exists(out): sys.exit('Give a folder that does not exist yet: ' + out)
os.makedirs(out + '/pictures'); os.makedirs(out + '/fonts')
for f in ('app.css', 'app.js', 'page.css', 'page.js', '../redesign/lines.js', '../redesign/tags.js', '../app-icon/logo.svg'): shutil.copy(f, out)
for f in ('Barlow-Regular', 'Barlow-SemiBold', 'BarlowCondensed-BoldItalic'): shutil.copy(f'{public}fonts/{f}.ttf', out + '/fonts')
for f in glob.glob(game + '*.webp'):
    if os.path.basename(f).split('-')[0] in ('home', 'venue', 'map', 'draw', 'race', 'win'): shutil.copy(f, out + '/pictures')
for f in glob.glob('../pictures/car-*.webp') + [f'../pictures/tile-{m}-drivers-grid.webp' for m in ('solo', 'multi', 'trial', 'cup')] + [public + 'hero/drivers-grid-tall.webp']: shutil.copy(f, out + '/pictures')
def pack(name, files): open(f'{out}/{name}.js', 'w', newline='\n').write('Object.assign(window.PACK, {' + ','.join(f'"{os.path.basename(f)[:-5]}":"data:image/webp;base64,{base64.b64encode(open(f, "rb").read()).decode()}"' for f in sorted(files)) + '});\n')
for k in 'pl':
    pack('compare-' + k, glob.glob(f'{game}approved-*-{k}.webp') + glob.glob(f'pictures/new-*-{k}.webp'))
    for m in ('solo', 'friends', 'trial'): pack(f'fly-{m}-{k}', glob.glob(f'{game}fly-{m}-{k}-*.webp'))
open(out + '/config.js', 'w', newline='\n').write("window.PATHS = { game: 'pictures/', kit: 'pictures/', hero: 'pictures/', own: 'pictures/', fonts: 'fonts/', logo: 'logo.svg' }; window.PACKS = true; window.PACK = {};\n")
open(out + '/index.html', 'w', encoding='utf-8', newline='\n').write(open('index.html', encoding='utf-8').read().replace('../redesign/', ''))
files = [os.path.relpath(os.path.join(d, f), out) for d, _, n in os.walk(out) for f in n]; print(len(files), 'files,', round(sum(os.path.getsize(os.path.join(out, f)) for f in files) / 1e6, 1), 'MB')
