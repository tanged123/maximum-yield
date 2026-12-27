import sys
from load import WORK
from scene import *
from atlas import DECK
from prep import load_plane

k, vs = sys.argv[1:3]
style = sys.argv[3] if len(sys.argv) > 3 else 'std'
tag = sys.argv[4] if len(sys.argv) > 4 else 'new'
data, ex, info = load_plane(k)
reset()
m = mat('skin', img=f'{WORK}/{k}_{style}.png', normal=f'{WORK}/{k}_nrm.png', mask=f'{WORK}/{k}_msk.png')
gl = mat('glass', (0.03, 0.04, 0.05), rough=0.06)
for n, (v, ix, *_) in {**data, **ex}.items():
    if SK.match(n) or n == '$navlens' or DECK.search(n) or n == 'flightdeck':
        continue
    add(n, v, ix, gl if n in ('glass', '$glass') and k != 'e9' else m, TUR if n in ('$carrier', '$turret') else (0, 0, 0))
ground(PL[k]['g'])
for v in vs.split(','):
    shot(*VIEWS[v][k], f'{WORK}/{k}_{tag}_{v}.jpg')
