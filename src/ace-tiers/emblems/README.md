# Emblems of the ace squadrons

Every emblem in `../squadrons` except Archer's is a sewn patch made in two steps:

1. **The picture** is drawn by an image model, 640 x 640. `prompts.txt` has a line per squadron: name, what to draw, colours.
   Borders that the model adds are cut off.
2. **The patch** is made by `patch.py`: shape, stitched border, name, motto and cloth. `patches.json` has the words and colours.

```
python3 patch.py artwork.png jade-court ../squadrons/Jade-Court-modded/emblem.png
```

An emblem is a 1024 x 1024 PNG with a clear background. It has to be readable at 90 pixels, so the subject fills the picture and the
border is thick.

## Credits and licences

- **Pictures:** made with [FLUX.2 [klein] 4B](https://huggingface.co/black-forest-labs/FLUX.2-klein-4B) by Black Forest Labs, under the
  [Apache License 2.0](https://www.apache.org/licenses/LICENSE-2.0), which allows commercial use and sharing. The exact file is
  `flux-2-klein-4b-Q8_0.gguf` from [unsloth's copy](https://huggingface.co/unsloth/FLUX.2-klein-4B-GGUF) (SHA-256 `24a812e8...d509c`),
  with the text model Qwen3 4B (Apache 2.0), run in [stable-diffusion.cpp](https://github.com/leejet/stable-diffusion.cpp) (MIT).
  Stay with the 4B version: the 9B version has a non-commercial licence.
- **Lettering:** [Graduate](https://fonts.google.com/specimen/Graduate) by Eduardo Tunni, SIL Open Font License (`OFL-Graduate.txt`).
