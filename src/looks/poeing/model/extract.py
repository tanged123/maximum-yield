"""Takes the mod's models and pictures out of its DLL into the work folder: python3 -I extract.py <PoeingPack.dll> <work folder>"""

import os
import struct
import sys
import dnfile

dll, work = sys.argv[1:3]
os.makedirs(work, exist_ok=True)
wanted = {'eagle.bin', 'eagle.jpg', 'neptune.bin', 'neptune.jpg', 'neptune-gear.bin', 'neptune-gear.png', 'shape.bin', 'paint.png'}
pe = dnfile.dnPE(dll)
base = pe.get_offset_from_rva(pe.net.struct.ResourcesRva)
for row in pe.net.mdtables.ManifestResource:
    name = next((n for n in wanted if str(row.Name).endswith(n)), None)
    if name is None:
        continue
    start = base + row.Offset
    (size,) = struct.unpack_from('<I', pe.__data__, start)
    with open(os.path.join(work, name), 'wb') as file:
        file.write(pe.__data__[start + 4 : start + 4 + size])
    wanted.discard(name)
if wanted:
    raise SystemExit('Not in this version of the mod: ' + ', '.join(sorted(wanted)))
