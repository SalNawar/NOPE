# Character art processing (`tools/characters`)

## Full library completion: 2026-10-04

The completion pipeline processes the 455 new sources without rerunning the approved pilot. It stages 902 outputs, then installs a complete 944-key library alongside the 42 pilot keys. The eight interim skin 2–5 face-a recolours are archived in `Completion/InterimPilotHeads` before replacement; existing Unity GUIDs are retained. All other pilot sources, resources and metadata remain unchanged.

Run from the project root with Python, NumPy and Pillow:

```
python tools/characters/process_library.py --workers 8
python tools/characters/seal_library_gaps.py
python tools/characters/library_qa.py --previews
# Review Completion/ProcessedQA and the processing reports before installation.
python tools/characters/library_qa.py --install
python tools/characters/test_processing_stencils.py
python ArtDeliverables/TimeDesk/Characters/Completion/validate_sources.py
```

`process_library.py --resume` resumes checked source records; `--only NAME ...` reprocesses selected sources. Staging is under the ignored `Temp/CharacterLibrary` directory. `processing-overrides.json` records reviewed landmarks and isolation regions for ambiguous fringes and connected calibration garments. Head items fit the approved pilot eyes and nose; outfits fit scalp and soles; named expressions share their neutral character's scale. Wrist jewellery and bags retain the full accessory canvas. Natural hair/beards receive the five game palette variants; planned rear hair is separated. The finisher removes fitting marks, disconnected support clothing and enclosed mannequin gaps. No raw art is changed.

`processing_stencils.py` uses exact disk footprints and bounded colour bleeding to accelerate the existing keyer. Its three equivalence tests cover boundaries, extrema and unvisited RGB. `library_qa.py` checks every required key, recorded output hashes, RGBA canvas, nonblank alpha, clear borders and key-colour contamination; it writes 23 source-stack sheets and ten plates covering 96 full/desk/passport wardrobe combinations. Installation verifies all 944 installed hashes and refuses unrelated changed resources. Reinstalling identical files is safe.

Run `CharacterLibraryValidation.ValidateInBatch` in Unity batch mode, or use `Tools > Terminal Art > Completion > Validate Character Library`, to audit every sprite's actual import, canvas, foot pivot, pixels per unit, importer settings and runtime Resources lookup. Reports are saved under `ArtDeliverables/TimeDesk/Characters/Completion`. The remainder of this document records the preserved pilot implementation.

Unity clears its `Temp` directory on editor exit. Finish extraction, preview review and installation before launching it; regenerate staging for a later processing run. Durable records and QA live under `Completion`, including `processing-report.json`. Save test results under `Completion` rather than `Temp`.

Turns ChatGPT's raw green-and-magenta character sources into the game-ready
layers the game loads by name. First used for the pilot (batch 1,
2026-09-26); the steps are the brief's "Claude processes" steps
(`docs/superpowers/drafts/art/CHARACTER_ART_BRIEF_v2.md` v2.2, sections 3, 4,
6, 7, 8 and 13) under the contract `docs/CHARACTER_ART_CONTRACT.md`.

```
python tools/characters/process_pilot.py                       # install into Assets/Art/Characters/Resources/Characters
python tools/characters/process_pilot.py --qa <dir>            # ... and write the QA composites + report.json into <dir>
python tools/characters/process_pilot.py --out <dir> --no-meta # try it somewhere else, no Unity metas
python tools/characters/process_pilot.py --only hair_f_egypt_ancient --out <dir> --no-meta   # one source (+ the bases)
```

Needs Python 3 with numpy and Pillow only. A full run takes about 5 minutes
(7 with QA). The output is deterministic for the same inputs.

## Files

| File | What it does |
|---|---|
| `process_pilot.py` | The pilot's source table (raw file, layer, gender, place, how it is registered) and the run: bases first, then each layer; writes the keys, their metas and the report. |
| `charkit/contract.py` | Reads the game's numbers from the game: `LookCanvas.cs` (landmarks, photo rect), `CharacterSwatches.cs` (skin swatches, hair colours), `LookKeys.cs` (hair-colour tokens), `CharacterArt.cs` (the Resources folder), `world_source.json` (wig / back / covers flags). Builds key names with the LookKeys grammar and checks every name against `coverage.json` (the brief's LookKeys-derived list): a name the game would not load stops the run. |
| `charkit/keying.py` | The keyer (green and magenta removal, despill). |
| `charkit/landmarks.py`, `charkit/measure.py` | Landmarks: silhouette top and bottom, centre line, eyes, nose, mouth, chin, contours. |
| `charkit/register.py` | Similarity transforms, least-squares point fits, contour (chamfer + ICP) registration. |
| `charkit/warp.py` | Premultiplied resampling onto the canvas. |
| `charkit/layers.py` | Head/body split, skin and hair colour baking, the hair-back split, sealing mannequin gaps. |
| `charkit/unitymeta.py` | Hand-written Unity `.meta` files (fresh GUIDs). |
| `charkit/qa.py` | QA composites and the alpha-edge fringe check. |
| `charkit/imgops.py` | numpy morphology, labelling, colour bleeding. |

## Decisions

### Canvas and output

- Every output is a 1024 x 1536 RGBA PNG, **untrimmed**, straight (not
  premultiplied) alpha, the figure on `LookCanvas`'s landmarks (contract 2).
- Fully transparent pixels carry the nearest item colour (bled 6 px), so
  bilinear filtering and Unity's alpha-is-transparency dilation never pull a
  dark or green halo in.
- Names: `body_{g}_skin{N}`, `head_{g}_skin{N}_face{v}`,
  `{layer}_{g}_{nation}_{era}[_{colour}]` exactly as `LookKeys` builds them;
  files go to `CharacterArt.AssetFolder`
  (`Assets/Art/Characters/Resources/Characters/{key}.png`), which is where
  `CharacterArt` calls `Resources.Load<Sprite>("Characters/{key}")`.
- Metas: written by hand with fresh GUIDs, following the project's existing
  sprite metas (TextureImporter serializedVersion 13, like the retired
  `Assets/Art/Office/Placeholder/traveller.png.meta`) with exactly what
  `CharacterArtImporter` enforces on import: Sprite, Single, FullRect mesh,
  custom pivot (0.5, 46/1536 = the soles), pixels per unit 1536 (one unit
  tall; Unity scales it with the imported size), readable, no mipmaps with
  bilinear filtering, high-quality (BC7) compression, no crunch, max size
  1020 (the canvas imports at 680 x 1020), alpha is transparency, in the form
  Unity writes it. The three new folders get folder metas. An existing meta
  is never replaced (re-runs keep GUIDs). (2026-09-30: mipmaps and BC7
  replaced "no mipmaps, normal compression", the pilot review's open import
  question: at the desk a figure is drawn at about a third of its size, where
  thin outlines sampled without mips break up and shimmer, and the default
  compression's 4x4 blocks smear the line art. 2026-11-07, BLD-05, the
  director's call D11: no mipmaps, BC7, max size 1020. Unity cannot
  block-compress a mipmapped texture that is not a power of two, so every
  canvas shipped as RGBA32, 12 GB of a 13.9 GB player. At 680 x 1020 the
  figure is drawn at about half its imported size, where bilinear sampling
  without mips holds; the edge measure is in the char-bc7 night report.)

### Keying (`keying.py`)

The raw sources are opaque: the item on a flat magenta mannequin on flat
#00FF00 (or, for a base, the figure on green).

- **Green** is keyed by its colour difference gd = G - max(R, B), divided by
  the measured background's (the median of a 20 px border; about (4, 249, 7)).
  A pixel is background when gd >= 0.3 of the background's (about 73). The
  review's materials sit far below: bottle green (24, 64, 40) has gd 24,
  olive about 0, grey-green jade (64, 88, 72) about 16. So **bright chroma green
  and dark or desaturated greens are separated by the difference key, not by
  hue**, and the bottle-green qamis and the jade survive whole.
- **Magenta** is keyed as a hue family: ms = min(R, B) - G >= 25 with R and B
  balanced (the smaller at least half the larger). That covers the fill, the
  darker outline, the face marks and any shading painted on the mannequin
  (the review's "flatten unintended mannequin shading": it is all removed).
  Wine reds (R much larger than B) are outside the family.
- **Dark pixels are ambiguous**: the mannequin's dark outline and an item's
  outline have the same near-black colours. Dark pixels with a clear magenta
  tint (the mannequin's marks) join the magenta family outright. Any other
  dark pixel (tested after unmixing any green blended into it) is **mask**
  only when magenta is within 3 px, no item fill is within 2 px, no thick
  dark area (at least 7 px across: a black wig, a dark gown panel) is within
  3 px, and it is either not warm or sits on the mannequin's silhouette
  (touching both green and magenta). Warm dark pixels (blue the lowest
  channel: the dark-brown #3B2A20 outline, a leather cord) off the
  silhouette are item, so thin cords and straps drawn over the magenta
  survive (the petasos's chin cord was cut into dashes before this rule).
- Where magenta meets green with no outline, the one-pixel blend of the two
  (a grey) is mask when it lies on such a boundary.
- Specks: item components under 12 px, and under 40 px that lie more than
  8 px from any real part, are dropped (edge noise of the mask colours).
- **Soft alpha** only in a 2 px band where the item meets a key colour:
  alpha = (k_key - k_pixel) / (k_key - k_item) along that key's own
  difference axis (gd for green, ms for magenta), k_item being the most
  key-free item colour within 3 px. Item pixels in the band keep at least
  0.15.
- **Despill / edge decontamination**: every visible pixel within 6 px of the
  green has its green clamped to max(R, B) + the local legitimate green (the
  highest gd of deep item pixels within 6 px: 0 next to skin, cream or red,
  about 25 next to the bottle-green gown); within 6 px of magenta the
  magenta excess min(R, B) - G is removed from R and B (no item is
  legitimately magenta). Band pixels then take the colour of the nearest
  solid item pixel (blended with their own despilled colour above 50%
  coverage). Algebraic un-mixing was tried first and rejected: it amplifies
  noise into purple and green outlines.

### Registration

Every transform is a similarity (one uniform scale + translation; no
rotation: the figures are upright, and a rotated source would show up as
large residuals).

- **Bases -> LookCanvas** (brief 13, step 1): the scalp (first silhouette
  row) goes to y 260, the soles (last row) to y 1490, the skull's centre line
  to x 512. The chin is not fitted: its residual is the brief's head-size test
  ("with the top of the head and the soles on their lines, the chin sits
  clearly below the CHIN line" = head too big). The eyes, nose, mouth and
  chin are measured for the layers that register to the face.
- **Full-body mannequin sources -> their base**: the visible mannequin
  contour (figure edge next to magenta: parts the item does not cover) is
  matched to the base's silhouette contour by a grid search on a distance
  map then ICP (points over 6 px off are ignored). Composed with the base's
  transform. Outfits and accessories use the whole body.
- **Head items drawn on the full mannequin** (the man's hair, beard and
  petasos) use only the **head-and-neck contour** (down to 70 px below the
  chin) **plus the eye and nose marks** (equal weight): ChatGPT redraws the
  head a few pixels off the body (the petasos source's head sits 11 px higher
  than its body), and a head item must fit the head.
- **Head-only sources** (the review's registration exception: the five female
  hair / headwear images) are fitted by least squares on five face points,
  eyes, nose, mouth and chin, to the base woman's same points. Their heads
  were drawn 0-30% too big; the fit rescales them.
- Face marks: eyes are the largest blobs left after opening the dark marks
  with a 4 px disk (thin brows, nose, mouth and outlines disappear); nose,
  mouth and chin are the successive dark runs down the centre line (the
  mouth at least 10 px below the nose, the chin line at least 12 px below the
  mouth). On a mannequin only the eyes and nose are used (its mouth and chin
  marks are too faint to find reliably).
- Resampling: colours premultiplied, Pillow's antialiased bicubic resize
  over the exact fractional source box; after un-premultiplying, pixels
  under 60% coverage take the nearest solid colour (the filter's overshoot
  otherwise tints faint edge pixels).

### Mannequin gaps

Where a source shows magenta that, after registration, falls outside the
base figure, and that region is enclosed by the item (not touching the
source's green), the room would show through the item. Such holes are filled
with the item's nearest colour. The count is in the report (`sealed_gap_px`);
large counts mean a misregistration, and were how the petasos's shifted head
was found.

### Base figures: head / body split and skin tones

- Head = everything above 10 px under the chin outside the neck's columns
  (skull, ears, jaw corners), and over the neck everything down to the jaw
  outline's last dark row (the jaw line is the lowest short dark run in each
  column; the neck's own side outlines are skipped; a median over 7 columns
  removes outliers). No lighter row is left under the jaw: on a darker body
  it would show as a line.
- Body = the rest. Over the neck it is continued upwards behind the face to
  40 px above the chin by repeating the neck row just under the jaw (hidden
  by the head), so a head of another face or skin tone never leaves a gap at
  the chin (brief 7: faces keep face a's outline "within a few pixels").
- The brief (sections 6, 7, 8; coverage.json) has Claude make
  `body_{g}_skin1`..`skin5` from the approved skin-1 base: skin 1 is cut
  from it and **bodies 2-5 are recoloured** to the section-7 swatches
  (from `CharacterSwatches.SkinSwatches`). Skin pixels (within about 25
  degrees of the measured skin hue, not grey, not outline) are moved from the
  measured skin fill to the swatch per channel in linear light, so the one
  hard shade keeps its ratio. The grey undergarment and the outlines keep
  their colours.
- **Skin 1 is normalised to its swatch too** (#F1D3C0; the drawings measured
  (243, 201, 178) and (250, 208, 182)), head and body with the same mapping,
  so they agree. The review asked for the skin to be normalised/validated.
- **Interim heads** (2026-09-30, Saleh: "characters should only use new
  assets by chat gpt"; the game no longer draws placeholders): heads for
  skins 2-5 with face a are recoloured from the skin-1 head with the same
  mapping as the bodies (the contract's section 6: skins 2-5 are recoloured
  from skin 1), so a traveller's face always matches their body. The brief
  still asks Batch 2 for its own `base_{g}_skin[2-5]_facea`; when they
  arrive, their heads replace these files by name. Faces b, c and d are not
  made: until Batch 2 draws them the game shows face a of the same skin
  (`CharacterArtFallback`, contract section 9).

### Hair colours (brief 7, 8)

- Natural hair and every beard are baked into the five `LookKeys.HairColours`
  (black, brown, blond, red, grey) using the game's own colours from
  `CharacterSwatches.Hair`, so every baked file uses the same five colours. Brown
  is re-baked too, so every place's brown is the same brown.
- A hair pixel (hue within about 30 degrees of the drawing's measured fill,
  saturated) becomes the target colour scaled by the pixel's luminance
  relative to the fill (linear light): shade and highlight keep their
  brightness ratios and take the target's hue exactly. Scaling each channel
  separately was tried first and rejected: brown's weak blue channel blew up
  into purple fringes on grey and blond.
- The dark outline keeps the brief's dark brown for every colour except
  black, where it is moved too so it stays darker than the fill.
- Ornaments are masked by hue (anything far from the brown: white, silver,
  blue, gold). The pilot has no hair ornaments (the brief lists none for its
  places).
- Wigs (`wig: true` in world_source.json: the Egyptian tripartite wig) keep
  their drawn colour: one file, no colour suffix.

### Hair back (contract 3; brief 6)

Only hair flagged `back: true` gets a `hairback_` key (in the pilot: the
tripartite wig, `hair_f_egypt_ancient`). The contract's hair back is "the
part of the hair that shows beside the neck behind the shoulders". In front
view the rear hair shows only where it hangs outside, and shorter than, the
front locks: from each outer edge inwards, the columns whose hair ends at
least 20 px above the front locks' lowest point are rear hair, and their
pixels below the chin move to the hair-back layer (drawn behind the body).
The lappets stay in front of the shoulders, as the review requires. As drawn,
the wig's rear section is only the thin outer strip at the bottom corners
(about 1000 px); it now sits behind the shoulders.

### Covers check

For headwear that hides the hair (`covers: ["Hair"]`: the izar hood) the
report counts, per processed hairstyle of that gender, the head pixels that
hair would cover but the headwear leaves bare (`hair_left_uncovered_px`):
bald scalp that would show when the game drops the hair.

### Not done here (needs later approved batches)

- `mannequin_{m,f}.png`, `style_card.png` and `premadebase_*` are made after
  the pilot is approved (brief 13 step 4, 14); the working mannequins in
  `References/` are ChatGPT's.
- No contact shade is added under hats (brief 4 allows it; the pilot's
  headwear reads without it).

## QA (`--qa`)

`stack_*_full.png` (full stacks in LookLayer order), `stacks_sheet.png`,
`desk_1080.png` / `desk_720.png` (the office view: the head 58 / 39 px tall,
headroom to waist, antialiased downscale) and their `_x3` enlargements,
`passport.png` (the LookCanvas photo rect at 48x60, 60x75, 95x119, 134x167
and full size), `keying_sheet.png` (raw | keyed on a checker | on dark |
alpha | pixel classes: green, magenta, blue = dark mask, black = dark item,
white = item fill, orange = dropped speck), `edges_worst.png` (each layer's three worst edge windows at 4x over
black and white), `hair_colours_and_skins.png`, and `report.json`.

The fringe check samples every visible edge pixel (coverage >= 0.25 next to
transparency, or partial coverage): a **green fringe** pixel has
gd more than 12 above the most-green solid item colour within 12 px (so the
bottle green and the jade are not fringe); a **magenta fringe** pixel has
min(R, B) - G > 12 with R and B balanced (the smaller at least 60% of the
larger: a madder or wine red is not magenta). `key_colour_px` counts any pixel of at least 10%
coverage still close to a key colour (gd or ms over 100): it must be 0.

## 1980s sources (`process_retro.py`, 2026-10-07)

GPT's 1980s raw sources (`ArtDeliverables/TimeDesk/Characters/RetroRegeneration/Raw`, merged from `codex/textured-travellers-all`) become the 80s art set (`Assets/Art/Characters/Resources/Characters/80s`, contract section 10). Staging is the ignored `Temp/CharacterRetro` (records, `processing-report.json`); nothing raw is changed. The environment variables `RETRO_RAW` and `RETRO_STAGE` move the raw sources and the stage out of the repo (2026-11-29, gpt-nation-wardrobes: the raws are exported with `git show` and `git lfs` to a folder outside the repo and never committed); `--install` removes the keys it did not stage, so a partial stage must be installed by copying the accepted keys.

```
python tools/characters/process_retro.py --workers 10           # stage every source (about 8 minutes)
python tools/characters/process_retro.py --qa <dir>             # contact sheets: premades, bases, Egypt looks with their pose frames, ID photos
python tools/characters/process_retro.py --install              # copy the accepted keys and their metas into the 80s set (existing metas kept)
```

Decisions: one similarity per gender from the skin-1 fitting figure (every wardrobe source is checked against it, raw space, arms left out for pose sources: drift over 6 px or 1.5% is rejected); premades by GPT's convention (eyes 340, soles 1473; automatic eye finding fails on beards, glasses and veils); heads split at the jaw over the neck's chin-row run, the body's neck continued behind the face; bodies 2-5 recoloured from skin 1 by luminance to GPT's own tones (a hue-window recolour leaves the textured art's light speckles); hair and beards baked in the five colours, `back` hair split; head items keep only what is connected to the head; the civil hair is cut from its jacket guide by colour. Mannequins are fitting guides and never processed. Rejected: `facialhair_m_egypt_modern` (drawn in the fitting figure's magenta-tinted ink).
