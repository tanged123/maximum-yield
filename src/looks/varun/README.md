# HF-30 Varun

New paint, a new landing gear and finer shapes for the HF-30 Varun. The mod's own files stay as their author made them. Checked with 0.1.2.

The mod's jet has good proportions, but almost nothing on its long hull, blurred lines in its paint, plain pipes for landing gear legs and an
empty space behind the seat.

- **Paint**: all six liveries keep their colours, badges and numbers. The blurred lines are gone. Sharp seams, hatches with screws, small
  print, different tones of the plates and light wear take their place. They are drawn in metres on the aircraft, so lines run on across parts.
- **Surface**: the same seams, hatches and screws in relief, with gloss to match.
- **Nose**: 0.55 m longer, with a boom for air data and the ball of an infrared sensor ahead of the windscreen.
- **Landing gear**: new legs with braces, torque links, brakes, hoses and lamps, on two small sheets of their own. The wheels stay.
- **Fittings**: equipment behind the seat, aerials, jackets for the flaps' drives, static wicks and a warning receiver on the fin.

It is an ordinary fighter of about 1990 and not a stealthy one, so its seams and hatches are easy to see.

## How it works

The shapes go in the way those of [`models`](../models/README.md) do. The livery's picture is changed when an aircraft
first wears it, as on the [P220](../p220/README.md). One switch covers both.

Sizes, pivots, hit areas and everything that moves stay the mod's. The nose, the boom and the aerials have no hit area of their own.

Each livery takes 22 MB of graphics memory while an aircraft wears it, the same as the mod's. The relief takes 22 MB and the gloss 5 MB.

`BepInEx/LogOutput.log` says `Varun has HF-30 Varun: N of N new models in M places`, and `Varun paint: on ... surfaces` for the first one.

## Make it again

    python3 -I model/extract.py <varun_0.1.0.nobp> <work folder>
    python3 model/paint.py <work folder>
    python3 model/export.py <work folder> <data folder>/varun
    python3 -I model/shapes.py <varun_0.1.0.nobp> <work folder> <data folder>/varun

They need numpy, numba, scipy, Pillow, etcpak and UnityPy. The results hold the author's work in part, so they are not in this repository.
