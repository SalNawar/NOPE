# Time Sorter: sound list

Drop each file into `ArtDeliverables/TimeDesk/Audio/` under the exact name in the **File** column. The game picks it up by name, so no code changes are needed. A file that isn't there yet plays a generated placeholder, or nothing.

**Format**
- WAV, 48 kHz, 16- or 24-bit, mono. The ambience beds may be stereo.
- Trim the silence at the start: the sound must begin within 5 ms.
- Peak around -3 dBFS, no limiter pumping. One-shots should be dry (no reverb); the game adds the room.

**Variants**
- Where a row says ×3, supply `_v1`, `_v2` and `_v3` (e.g. `paper_drop_v1.wav`). The game rotates them and nudges pitch ±4%.

**Style reference**
- The stamp Saleh is generating with GPT is the reference for the whole set. Everything else is matched to it in weight, loudness and room.
- The overall tone is a heavy, analogue, 1980s office in a worn-out future: paper, wood, bakelite, metal, relays, CRT hum. No glossy modern UI blips.

**Priority:** P1 = the game feels empty without it. P2 = big improvement. P3 = polish.

## 1. Desk: papers and objects

| # | File | When it plays | Length | Character | Var | P |
|---|---|---|---|---|---|---|
| 1 | `stamp_approve` | APPROVED stamp hits the passport | 0.3 s | the reference stamp: heavy thunk with a rubber slap and a little wood resonance | ×3 | P1 |
| 2 | `stamp_deny` | DENIED stamp hits | 0.3 s | same family as 1, slightly lower and harder | ×3 | P1 |
| 3 | `stamp_miss` | stamp hits bare desk (no paper) | 0.25 s | dull wood knock, no paper slap | ×2 | P2 |
| 114 | `stamp_thunk` | a dater's own press and release clicks (the stamp tray plays its stand-in clips under this id; a bank row of rank 1 so the cap never drops them) | 0.1 s | silent row, no file | ×1 | P1 |
| 4 | `drawer_open` | the brass stamp drawer opens (TAB): a slow heave, an accelerating carry, a hard stop, then the daters stand up | 1.0 s | typewriter carriage return, heavy brass: the ratchet clicks speed up with the slide, a heavy metal clunk at the stop (0.42 s in), a finer ratchet as the daters stand | ×1 | P1 |
| 5 | `drawer_close` | the brass stamp drawer shoves shut (after the daters fold down) | 0.75 s | typewriter carriage return, heavy brass, in reverse: a shorter rasp slowing down, a deep thud as it seats (0.28 s in) | ×1 | P1 |
| 6 | `stamp_lift` | a stamp is raised before the slam | 0.15 s | small creak/whoosh, anticipation | ×2 | P3 |
| 7 | `paper_pickup` | a paper is picked up | 0.2 s | a crisp paper lift | ×3 | P1 |
| 8 | `paper_drop` | paper dropped on the desk | 0.3 s | soft paper flop | ×3 | P1 |
| 9 | `paper_slide` | papers slide across the counter / hand-back | 0.5 s | paper dragged across wood | ×3 | P1 |
| 10 | `passport_open` | passport booklet opened | 0.3 s | stiff booklet page, laminate crackle | ×2 | P2 |
| 11 | `passport_close` | booklet closed | 0.25 s | soft clap | ×2 | P2 |
| 12 | `card_drop` | plastic card (transponder, ID) dropped | 0.2 s | light plastic clack on wood | ×3 | P2 |
| 13 | `rulebook_page` | rulebook tab / page turn | 0.3 s | folder page turn, manila card | ×3 | P1 |
| 14 | `rulebook_drop` | rulebook dropped on desk | 0.35 s | heavier folder thump | ×2 | P2 |
| 15 | `citation_print` | the citation prints out | 1.2 s | dot-matrix/receipt printer burst | ×1 | P1 |
| 16 | `citation_tear` | citation torn off the printer / stub torn | 0.4 s | paper tear along perforation | ×2 | P1 |
| 17 | `citation_land` | citation lands on the desk after its twist | 0.3 s | paper slap, a little louder than paper_drop | ×2 | P1 |
| 18 | `newspaper_unfold` | morning newspaper opens | 0.8 s | big newsprint rustle | ×2 | P2 |
| 19 | `scanner_start` | paper placed on scanner bed | 0.3 s | relay click plus motor start | ×1 | P1 |
| 20 | `scanner_sweep` | scan light sweeps (loopable 1 s) | 1.0 s | mechanical carriage whirr | loop | P1 |
| 21 | `scanner_done` | scan finished | 0.4 s | two-tone confirmation beep, retro | ×1 | P1 |
| 22 | `scanner_flag` | scan finds a fault | 0.5 s | low buzzer | ×1 | P1 |
| 86 | `scanner_lid_open` | the cream scanner's lid swings open (a paper dragged near it; the scan done) | 0.35 s | xerox/photocopier: a sprung plastic hinge swinging up, a light stop click | ×1 | P2 |
| 87 | `scanner_lid_close` | the scanner's lid shuts (the paper dropped on the glass; idle) | 0.3 s | xerox/photocopier: the lid's hollow plastic clack, a short rattle | ×1 | P2 |
| 88 | `scanner_scan` | the scan runs under the shut lid | 1.4 s | xerox/photocopier: a relay tick, the motor spinning up, the carriage's whine out and back, the end clicks | ×1 | P1 |
| 23 | `inspect_on` | inspect mode toggled on | 0.3 s | lamp switch click plus faint hum | ×1 | P2 |
| 24 | `inspect_link` | two fields linked in inspect mode | 0.2 s | soft marker tick | ×3 | P2 |
| 25 | `inspect_match` | a discrepancy confirmed | 0.5 s | sharp "found it" ding, typewriter bell | ×1 | P1 |
| 26 | `till_open` | cash till opens | 0.5 s | mechanical cash drawer ring | ×1 | P2 |
| 27 | `coins` | credits paid into the till | 0.6 s | coins dropping into a tray | ×3 | P2 |
| 28 | `mug_set` | coffee mug put down | 0.2 s | ceramic on wood | ×2 | P3 |
| 29 | `prop_click` | other desk props clicked (plant, photo) | 0.2 s | small thud | ×3 | P3 |
| 78 | `dater_wheel_click` | a dater's date wheel turned one notch | 0.03 s | small metal ratchet click, like a date stamp's band | ×3 | P2 |
| 79 | `dater_reink` | a dater pressed on its ink pad | 0.2 s | soft wet squish of a rubber die on a felt pad | ×2 | P2 |

## 2. The booth and travellers

| # | File | When it plays | Length | Character | Var | P |
|---|---|---|---|---|---|---|
| 30 | `call_next` | the next traveller is called | 0.8 s | intercom buzz plus a short "Next." in a tired clerk voice (or a buzz only) | ×2 | P1 |
| 31 | `available_on` | the AVAILABLE sign turns on | 0.4 s | neon/relay clunk plus a buzz | ×1 | P2 |
| 32 | `footsteps_arrive` | a traveller walks up | 1.5 s | footsteps on stone, approaching | ×3 | P2 |
| 33 | `footsteps_leave` | a traveller walks away | 1.5 s | footsteps receding | ×3 | P2 |
| 34 | `booth_shutter_open` | shift starts, shutter goes up | 1.2 s | metal roller shutter | ×1 | P1 |
| 35 | `booth_shutter_close` | shift ends, shutter down | 1.2 s | metal roller shutter down, final clang | ×1 | P1 |
| 36 | `portal_through` | an approved traveller goes through the portal | 1.5 s | rising warp whoosh, tonal | ×2 | P2 |
| 107 | `portal_kawoosh` | a hall portal sends its group (the gate's kawoosh) | 1.2 s | a gate's burst: a deep whoomp, a rushing swell, a watery settle | ×1 | P2 |
| 37 | `detain` | a traveller is detained | 1.0 s | alarm chirp plus guard boots | ×1 | P2 |
| 80 | `detain_cover` | the DETAIN button's clear cover flips up or snaps shut | 0.1 s | a stiff plastic hinge snapping | ×2 | P2 |
| 38 | `dialogue_blip` | each line of dialogue appears | 0.05 s | tiny voice-like blip (Papers, Please murmur) | ×4 | P2 |

## 3. The PC (terminal)

| # | File | When it plays | Length | Character | Var | P |
|---|---|---|---|---|---|---|
| 39 | `pc_on` | the PC wakes / monitor zoom-in | 1.0 s | CRT power-on thump plus a high whine | ×1 | P1 |
| 40 | `pc_off` | leave the PC | 0.6 s | CRT collapse | ×1 | P2 |
| 41 | `key_tap` | typing / keyboard actions | 0.08 s | mechanical key | ×5 | P1 |
| 42 | `mouse_click` | clicks on the PC screen | 0.05 s | old mouse button | ×3 | P1 |
| 43 | `window_open` | a PC window opens | 0.25 s | soft retro UI "pop" | ×1 | P1 |
| 44 | `window_close` | a window closes | 0.2 s | reverse pop | ×1 | P1 |
| 45 | `pc_error` | invalid action | 0.3 s | low two-note error | ×1 | P1 |
| 46 | `pc_notify` | new message / order arrives | 0.5 s | three-note chime | ×1 | P2 |
| 47 | `purchase` | an upgrade/order bought | 0.6 s | register "ka-ching", digital | ×1 | P2 |
| 77 | `evidence_pin` | a finding pinned on the PC's case board (the scanner app) | 0.3 s | a pin pushed into a corkboard, a soft thunk | ×2 | P2 |

## 4. Interface (menus, buttons)

| # | File | When it plays | Length | Character | Var | P |
|---|---|---|---|---|---|---|
| 48 | `ui_hover` | pointer over a button | 0.04 s | very soft tick | ×2 | P2 |
| 49 | `ui_press` | button pressed down | 0.06 s | plastic switch down | ×2 | P1 |
| 50 | `ui_release` | button released (the action) | 0.08 s | switch up with a little spring | ×2 | P1 |
| 51 | `ui_toggle` | toggle / segmented control | 0.15 s | chunky slider switch | ×2 | P1 |
| 52 | `ui_tab` | tab change | 0.1 s | card flick | ×2 | P2 |
| 53 | `ui_error` | locked button pressed | 0.2 s | dull "nope" thunk | ×1 | P1 |
| 54 | `ui_popup` | a pop-up appears | 0.25 s | soft paper pop | ×1 | P2 |
| 55 | `wheel_open` | dialogue wheel opens | 0.3 s | quick fan-out flutter | ×1 | P2 |
| 81 | `slot_lever` | the Home slot machine's lever clicks past a ratchet notch | 0.05 s | one heavy metal ratchet tooth | ×2 | P1 |
| 82 | `slot_spin` | the slot machine's reels start spinning | 0.6 s | a motor whirr spinning up, a mechanical rattle | ×1 | P2 |
| 83 | `slot_stop` | a reel lands on the payline | 0.15 s | a solid clunk, a reel's stop catching | ×3 | P1 |
| 84 | `slot_win` | a winning spin lands | 1.2 s | a bright arcade bell ringing out | ×1 | P1 |
| 85 | `slot_lose` | a spin lands on nothing | 0.6 s | a soft descending "womp" | ×1 | P2 |

## 5. Shift and time

| # | File | When it plays | Length | Character | Var | P |
|---|---|---|---|---|---|---|
| 56 | `clock_tick` | desk clock tick (very quiet, only near the clock) | 0.03 s | mechanical tick | ×2 | P3 |
| 57 | `last_hour_alarm` | the last hour of the shift begins | 1.5 s | an alarm ding: an old wind-up desk alarm or a two-tone ding-ding, clear but not shrill | ×1 | P1 |
| 58 | `shift_end_bell` | shift ends | 2.5 s | big mechanical bell, decays | ×1 | P1 |
| 59 | `pa_chime` | before a hall announcement | 1.5 s | three-note station chime, slightly detuned | ×1 | P1 |
| 60 | `board_flip` | departure board letters flip (loopable 1 s) | 1.0 s | split-flap clatter | loop | P1 |
| 61 | `day_start` | morning briefing card appears | 1.0 s | short musical sting, warm | ×1 | P2 |

## 6. Stability (the Helix River) and penalties

| # | File | When it plays | Length | Character | Var | P |
|---|---|---|---|---|---|---|
| 62 | `citation_hit` | a citation is issued (with the hit-stop) | 0.6 s | low impact plus a dissonant sting | ×2 | P1 |
| 63 | `helix_pulse` | the Helix River pulses on a citation | 1.0 s | deep swelling hum, glitchy tail | ×1 | P2 |
| 64 | `helix_breach` | the river breaches (the screen shakes) | 2.0 s | sub-boom plus a tearing reverse cymbal | ×1 | P1 |
| 65 | `famous_pass` | a famous traveller is let through | 1.5 s | tonal "history shifts" swell | ×1 | P2 |

## 7. Ambience beds (loops, 30-60 s, seamless)

| # | File | When it plays | Character | P |
|---|---|---|---|---|
| 66 | `amb_hall_day` | the hall in the daytime | crowd murmur in a big stone hall, distant footsteps, no clear words | P1 |
| 67 | `amb_hall_rush` | busy hours (layered over day) | denser crowd, luggage wheels | P2 |
| 68 | `amb_hall_night` | night shifts (days 12-15) | sparse, echoing, a cleaner's cart, a hum | P1 |
| 69 | `amb_portal_hum` | always, very low | tonal machinery drone, slow beating | P1 |
| 70 | `amb_rain` | wet weather | rain on high windows | P2 |
| 71 | `amb_booth_room` | inside the booth | small room tone, a fluorescent buzz, a CRT whine | P1 |
| 72 | `amb_city` | look-left city view | far traffic, wind, distant sirens | P2 |
| 73 | `amb_home` | Home screen | apartment room tone, fridge hum, rain on the glass | P2 |

## 8. Music (optional, later)

| # | File | When | P |
|---|---|---|---|
| 74 | `mus_title` | title screen loop | P2 |
| 75 | `mus_desk_calm` | early shift, low and sparse (synth plus tape warble) | P3 |
| 76 | `mus_desk_tense` | last hour / low stability layer | P3 |

## 9. Desk machines and the upgrades' desk objects (the desk machines spec, 2026-10-17)

| # | File | When it plays | Length | Character | Var | P |
|---|---|---|---|---|---|---|
| 89 | `chip_insert` | a paper slides onto the chip reader's pad, its slot flap flicking | 0.15 s | a chunky plastic clunk, a sprung flap | ×1 | P1 |
| 90 | `chip_read` | the chip reader's readout ticks while it reads (six ticks) | 0.04 s | a tiny electronic tick, an 80s terminal's | ×2 | P2 |
| 91 | `chip_ok` | the chip holds what the paper prints (CHIP OK) | 0.3 s | a two-tone rising beep, a card terminal's approval | ×1 | P1 |
| 92 | `chip_fault` | the chip holds another value (MISMATCH) | 0.5 s | a low buzz, the terminal's refusal | ×1 | P1 |
| 93 | `chip_eject` | the paper comes back off the reader | 0.12 s | a short mechanical push-out | ×1 | P2 |
| 94 | `uv_on` | the UV torch's thumb switch slides on | 0.05 s | a small plastic slide switch's click | ×1 | P1 |
| 95 | `uv_off` | the UV torch's switch slides off as it goes back to its cradle | 0.05 s | the same switch, a little softer | ×1 | P1 |
| 96 | `uv_hum` | the UV torch's lamp while it is lit (loopable 1 s) | 1.0 s | a blacklight tube's soft ballast hum, faintly buzzing | loop | P2 |
| 97 | `crate_tear` | the supply crate's tape is torn off on a delivery morning | 0.4 s | packing tape ripping off cardboard | ×2 | P2 |
| 98 | `crate_pop` | the crate's flaps pop open, the item springs out | 0.2 s | cardboard flaps flopping, a small whoosh | ×1 | P2 |
| 99 | `adf_feed` | the Auto-Feed's rollers pull a paper in | 0.5 s | rubber rollers zipping paper through | ×2 | P2 |
| 100 | `beacon_pop` | the Analysis beacon pops up and spins | 0.2 s | a sprung pop and a motor starting | ×1 | P2 |
| 101 | `cartridge_in` | a translator cartridge clunks into the BABEL rack | 0.12 s | a cartridge seating with a solid click | ×1 | P2 |
| 102 | `translator_chirp` | the BABEL rack's test chirp (a click on it) | 0.2 s | a short rising electronic chirp | ×1 | P3 |
| 103 | `loupe_tick` | the loupe's ring ticks as the Translation Lens flips a word | 0.03 s | a tiny brass detent | ×3 | P3 |
| 104 | `arm_fold` | the Fresnel arm folds or unfolds | 0.25 s | a stiff hinge swinging with a soft stop | ×1 | P3 |
| 105 | `relay_clack` | a RING SERVICE lamp or breaker is clicked | 0.06 s | a heavy relay closing | ×2 | P2 |
| 106 | `rolodex_flick` | the Rolodex's cards flick past | 0.03 s | an index card flicking over a rail | ×4 | P3 |
| 107 | `machine_slide_unlatch` | a desk machine's base unlatches before it slides | 0.06 s | a very low wooden tick | ×1 | P2 |
| 108 | `machine_slide` | a desk machine's base slides out on its track | 0.45 s | a felt shush, airy | ×1 | P2 |
| 109 | `machine_slide_stop` | the base stops at the end of its track | 0.15 s | a muted wooden knock | ×1 | P2 |
| 110 | `machine_slide_back` | the base slides home (also the hand-off loser's) | 0.45 s | the shush reversed | ×1 | P2 |
| 111 | `machine_seat` | the base seats in its well | 0.12 s | a short wooden clack | ×1 | P2 |
| 112 | `switch_buzz` | the switchboard's soft buzz | 0.2 s | a soft electric buzz | ×1 | P3 |
| 113 | `credits_ding` | the credits readout counts up (a paid case): the till bell | 0.4 s | a small bright bell, dry, one strike | ×1 | P1 |

**Total:** 113 entries; about 205 files counting the variants. **P1 alone:** 49 entries.
