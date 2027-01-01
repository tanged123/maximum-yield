# Emblems of the ace squadrons

Every emblem in `../squadrons` except Archer's is a sewn patch made in three steps:

1. **Drawing:** an image model draws the subject flat, on a plain ground. `prompts.txt` has a line per squadron: name, subject,
   colours, ground. The rest of the request is the same for all, see below.
2. **Thread:** `sew.py` keeps only the squadron's few thread colours, drops small detail, smooths the edges and fills each shape with stitches.
3. **Patch:** `patch.py` adds shape, border, ribbon and name, and a `motto` where the squadron has one. The others have a small `sign` there: `star`,
   `bars`, `dots`, `crescent`, `chevron` or `diamond`.

```
python3 sew.py drawing.png pale-riders sewn.png
python3 patch.py sewn.png pale-riders ../squadrons/Pale-Riders-modded/emblem.png
```

`patches.json` has the words and colours. Keep the drawings simple: one bold subject, no background, four to six colours. A finely shaded
drawing falls apart in step 2 and looked machine-made without it.

The request around a line of `prompts.txt` (512 x 512, 4 steps):

> Bold screen print of SUBJECT. Heavy black ink outlines and large solid black hard-edged shadows, big flat areas of solid colour: COLOURS.
> Fierce and dynamic, strong silhouette, muscular. Plain solid GROUND background with nothing in it. No gradients, no texture, no fine lines,
> no hatching, no small details. The whole subject is visible, large and centred. No text, no letters, no border, no frame.

Some drawings were finished by hand before sewing: the Lamplighters' lantern, North Star's star, Winter Watch's northern lights,
Switchboard's cables, Mister X's sabres and the Rookery's nest. So a new drawing from the same line needs that work again.

`lettering.py` lists the fonts, and `"font"` in `patches.json` picks one that suits the squadron. The members of one squadron share it.

Save the finished emblem with 256 colours: it looks the same and takes about 200 KB instead of 1.4 MB.

An emblem is a 1024 x 1024 PNG with a clear background. It has to be readable at 90 pixels, so the subject fills the picture and the
border is thick.

## Squadrons without a file

The plugin does steps 2 and 3 itself for these (`../PatchSewer.cs`), with a figure that NO Aces High draws. It has the shapes of `patch.py`.
Its letters come from `../fonts/patch-letters.bin.gz`; `letters.py` makes that file from the fonts in `PACKED` (`lettering.py`), in about
a minute. The squadron's name picks the font, so another number or order of fonts gives most squadrons a new one.

## Credits and licences

- **Pictures:** made with [FLUX.2 [klein] 4B](https://huggingface.co/black-forest-labs/FLUX.2-klein-4B) by Black Forest Labs, under the
  [Apache License 2.0](https://www.apache.org/licenses/LICENSE-2.0), which allows commercial use and sharing. The exact file is
  `flux-2-klein-4b-Q8_0.gguf` from [unsloth's copy](https://huggingface.co/unsloth/FLUX.2-klein-4B-GGUF) (SHA-256 `24a812e8...d509c`),
  with the text model Qwen3 4B (Apache 2.0), run in [stable-diffusion.cpp](https://github.com/leejet/stable-diffusion.cpp) (MIT).
  Stay with the 4B version: the 9B version has a non-commercial licence.
- **Lettering:** all fonts are under the SIL Open Font License, unchanged; each has its `OFL-<font>.txt` here.
  [Graduate](https://fonts.google.com/specimen/Graduate) by Eduardo Tunni,
  [Saira Stencil One](https://fonts.google.com/specimen/Saira+Stencil+One) by Hector Gatti and Omnibus-Type,
  [Black Ops One](https://fonts.google.com/specimen/Black+Ops+One) by James Grieshaber and Eben Sorkin,
  [Anton](https://fonts.google.com/specimen/Anton) by Vernon Adams,
  [Alfa Slab One](https://fonts.google.com/specimen/Alfa+Slab+One) by JM Solé,
  [Russo One](https://fonts.google.com/specimen/Russo+One) by Jovanny Lemonad,
  [Cinzel](https://fonts.google.com/specimen/Cinzel) by Natanael Gama,
  [Uncial Antiqua](https://fonts.google.com/specimen/Uncial+Antiqua) by Astigmatic,
  [Rye](https://fonts.google.com/specimen/Rye) by Nicole Fally,
  [Limelight](https://fonts.google.com/specimen/Limelight) by Nicole Fally and Sorkin Type,
  [Playfair Display SC](https://fonts.google.com/specimen/Playfair+Display+SC) by Claus Eggers Sørensen.
