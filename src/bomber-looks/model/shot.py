"""Draws the new look: python shot.py <aircraft> <gray|green|black|desert> <view>,<view>..."""
import os
import pickle
import sys

WORK = os.environ['LOOKS_WORK']
from render import *
d,name,vs=sys.argv[1:4]; q=f'{WORK}/{d}/new/'; c=WORK+'/centurion/new/'; L={'gray':'bdf_matte_gray','green':'bdf_forest_green','black':'pala_matte_black','desert':'pala_desert_camo','navy':'bdf_matte_gray','arctic':'pala_matte_black'}[name]
ao=lambda d:modset(d,L)[3]
import os
xs=pickle.load(open(f'{WORK}/{d}/shaped.pkl','rb')) if len(sys.argv)<5 else None
if d=='praetor' and xs: import moved; xs=moved.apply(xs)
build(d,q+name+'.png',q+'n.png',q+'m.png',ao(d),xs=xs,ag=False,cbase=(c+name+'.png',c+'n.png',c+'m.png',ao('centurion')))
for v in vs.split(','): shot(d,v,f'{WORK}/r/new_{d}_{name}_{v}.jpg')
