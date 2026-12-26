import sys,UnityPy,re,json
f=sys.argv[1]; env=UnityPy.load(f)
names=set(); defs=[]; cont=list(env.container.keys())
print('##',f.split('/')[-1],'containers',len(cont))
for c in cont:
    if c.endswith(('.json','.prefab','.asset','.txt')): print('  ',c)
for o in env.objects:
    if o.type.name=='TextAsset':
        d=o.read(); t=d.m_Script; t=t if isinstance(t,str) else t.decode('utf8','ignore')
        print('  TEXT',d.m_Name,len(t),t[:200].replace('\n',' '))
    if o.type.name=='MonoBehaviour':
        try:
            d=o.read_typetree()
            if 'jsonKey' in d or 'unitName' in d: print('  DEF',d.get('m_Name'),'|',d.get('jsonKey'),'|',d.get('unitName'),'|',d.get('code'))
        except Exception as e: pass
