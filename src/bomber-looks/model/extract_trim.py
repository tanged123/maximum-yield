import os
WORK=os.environ['LOOKS_WORK']
import UnityPy,sys
d=open(sys.argv[1],'rb').read(); e=UnityPy.load(d[d.find(b'UnityFS\0'):])
for o in e.objects:
    if o.type.name=='Texture2D':
        t=o.read()
        if t.m_Name.startswith(('mech_trim','airframe_','gear_trim')): t.image.save(f'{WORK}/centurion/{t.m_Name}.png'); print(t.m_Name,t.m_Width,t.m_Height)
