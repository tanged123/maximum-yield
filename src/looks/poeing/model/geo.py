import sys
import re
import pickle
import numpy as np
from load import WORK
from load import load
from refine import refine
from load import PL
from mend import turn_around

SKIP = re.compile(r'flightdeck|\$deck|\$column|wheelGrip|hrottle|pedal|Handle|Lever|CDU|navlens|\$liner|\$inside|structure|wingframe')
if __name__ == '__main__':
    k = sys.argv[1]
    d = load(PL[k]['bin'])
    if k != 'e9':
        d = turn_around(k, d)
    if k == 'yal':
        from smooth_yal import dedent

        d = dedent(d)
    if k == 'p5':  # the mod's left spoilers face down and can't be seen from above
        for n, (v, t, h, hi) in d.items():
            if 'liftL' in n and len(t):
                v = v.copy()
                v[:, 3:6] *= -1
                d[n] = (v, t[:, ::-1].copy(), h, hi)
    legs = lambda p: (p[:, 1] > 2.7) & (np.abs(p[:, 2] + 5.5) < 4) & (np.abs(p[:, 0]) < 2.2)  # of the E-9's radome
    r = refine(d, lambda n: bool(SKIP.search(n)), still=legs if k == 'e9' else None)
    print(k, [sum(len(x[1]) for x in q.values()) for q in (d, r)])
    pickle.dump(r, open(f'{WORK}/{k}.pkl', 'wb'))
