"""draws the finished B-1B with its wings at another angle: sweep.py <degrees> <livery> <views>"""
import os
WORK=os.environ['LOOKS_WORK']
from render import *; import b1geo,smooth
a,L,vs=sys.argv[1:4]; xs=smooth.b1b(b1geo.geo(float(a))); build('b1b',*modset('b1b',L),ag=False,xs=xs)
for v in vs.split(','): shot('b1b',v,f'{WORK}/r/s{a}_{v}.jpg')
