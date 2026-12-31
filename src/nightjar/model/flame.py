"""The scramjets' flame: python3 flame.py <folder> writes flame.bin and flame-sheets.bin there. It is the FR-88's flame
(src/peregrine/model/flame.py explains it), for a slot that is wider and isn't slanted."""
import json
import os
import struct
import subprocess
import sys
import tempfile

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
THEIRS = os.path.join(HERE, '..', '..', 'peregrine', 'model')
HALF = .82       # half the width of the slot (m)

if __name__ == '__main__':
    target = sys.argv[1]
    sys.path.insert(0, THEIRS)
    import pack
    code = open(os.path.join(THEIRS, 'flame.py')).read()
    line = "if __name__ == '__main__':"
    assert code.count(line) == 1
    with tempfile.TemporaryDirectory() as work:
        ours = os.path.join(work, 'flame.py')
        with open(ours, 'w') as file:
            file.write(code.replace(line, f'HALF, SLOPE = {HALF}, 0.\nCENTRE_X = CENTRE_Y = CENTRE_Z = 0.\n{line}'))
        subprocess.run([sys.executable, ours, work], check=True)
        f = json.load(open(os.path.join(work, 'flame.json')))
        data = b'NF72' + struct.pack('<3f3f3f3iiif', *f['centre'], *f['low'], *f['high'], *f['counts'], f['side'], f['frames'], f['most'])
        data += struct.pack('<i', len(f['sheets'])) + b''.join(struct.pack('<if4i', *sheet) for sheet in f['sheets'])
        pack.write(os.path.join(target, 'flame-sheets.bin'), data)
        pack.write(os.path.join(target, 'flame.bin'), pack.picture(Image.open(os.path.join(work, 'flame.png'))))
