"""QA-RIG sequence tools (P0-B): the offline analysis of what SeqRecorder captured (f0000.png ..., frames.tsv,
events.tsv), promoted from the DOC audit's seqtools.py and static_flicker.py, the PLAY audit's seqtool.py and the VIS
audit's blockiness.py. Every analysis prints a report, writes its pictures into the sequence folder, and with
--result-dir writes a gate result DemoGate reads (Library/QA/results/<id>.json).

usage:
  python seqtools.py flicker <seq> [--static] [--mask mask.png] [--th 24] [--back 8] [--within 3] [--max-toggles 2]
  python seqtools.py flash <seq> [--max-per-s 3] [--th 20]
  python seqtools.py latency <seq> [--roi x0,y0,x1,y1] [--track name] [--need-cue] [--max-frames 1]
  python seqtools.py sound <seq> [--need-cue] [--max-frames 1] [--cue-window 6]
  python seqtools.py frozen <seq> [--max-seconds 0.25]
  python seqtools.py blackrun <seq> [--max-black 0.35]
  python seqtools.py blackpatch <seq> [--max-excess 0.02]   (a camera move: dark share of a frame above the first and last frame)
  python seqtools.py cuts <seq> [--cut-th 15]
  python seqtools.py colour <seq> [--max-diff 3] [--colour-roi x0,y0,x1,y1]   (each frame taken with a still against it)
  python seqtools.py hitches <seq> [--budget-ms 33.4]   (a timing sequence: recorded after the op realtime n=1)
  python seqtools.py all <seq>                 (flicker, flash and cuts; a camera_moves run is judged by blackpatch, not flicker; latency and sound when the sequence has
                                                presses; colour when a still was taken while it recorded; cuts
                                                is skipped on a sequence recorded with motion off (meta.json
                                                motionStill: its views cut by design); on a timing sequence,
                                                which has no frames, hitches only)
  python seqtools.py gif <seq> <out.gif> [--scale 0.67] [--start N] [--end M] [--step K]
  python seqtools.py sheet <seq> <out.png> [--start N] [--end M] [--step 3] [--cols 4]
  python seqtools.py side <seq> <reference frames folder> <out.gif> [--frames N] [--step K] [--height 360]
  python seqtools.py blockiness <png> [<png> ...]
  python seqtools.py import-run <run.json> --result-dir D [--bp] [--commit C [--dirty] | --build-info qa_build.json]
result options (every analysis): --result-dir D --id ID --owner TRACK [--commit C [--dirty]] [--bp]
  (the id defaults to <run>.seq.<seq>.<analysis>, the owner to QA-RIG, the commit to git HEAD of --repo or the cwd;
  --dirty marks a result measured on uncommitted changes, which DemoGate counts as stale; without --commit it is read
  from git: changes to Assets, Packages or ProjectSettings less Unity's churn, as GitDirty)
"""
import argparse
import json
import os
import subprocess
import sys

import numpy as np
from PIL import Image, ImageDraw

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import seqlib  # noqa: E402


def git_head(repo):
    try:
        return subprocess.run(['git', '-C', repo, 'rev-parse', 'HEAD'], capture_output=True, text=True, check=True).stdout.strip()
    except (OSError, subprocess.CalledProcessError):
        return ''


# Unity's own churn (GitDirty.Churn): never a change to what is measured. An editor rewrites the build scene list and the
# current quality level by itself; the generated project files (*.csproj, *.sln) are outside the paths and dropped anyway.
CHURN = {p.lower() for p in ('Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - Fallback.asset',
                             'ProjectSettings/EditorBuildSettings.asset',
                             'ProjectSettings/QualitySettings.asset')}
CHURN_EXTENSIONS = ('.csproj', '.sln')


def dirty_paths(name_only_output):
    """GitDirty.Filter: git diff --name-only's output less the churn paths and the generated project files."""
    paths = (line.strip() for line in (name_only_output or '').splitlines())
    return [p for p in paths if p and p.lower() not in CHURN and not p.lower().endswith(CHURN_EXTENSIONS)]


def git_dirty(repo):
    """GitDirty.Changed: tracked files under Assets, Packages and ProjectSettings whose content differs from HEAD, less
    the churn (False when git cannot run)."""
    try:
        out = subprocess.run(['git', '-C', repo, '-c', 'core.quotepath=off', 'diff', '--name-only', 'HEAD', '--',
                              'Assets', 'Packages', 'ProjectSettings'], capture_output=True, text=True, check=True).stdout
    except (OSError, subprocess.CalledProcessError):
        return False
    return bool(dirty_paths(out))


def load(seq):
    files = seqlib.frame_files(seq)
    rows = seqlib.read_tsv(os.path.join(seq, 'frames.tsv'))
    events = seqlib.read_tsv(os.path.join(seq, 'events.tsv'))
    return files, rows, events


def default_id(seq, analysis):
    seq = os.path.abspath(seq)
    name = os.path.basename(seq.rstrip('\\/'))
    parent = os.path.dirname(seq)
    run = os.path.basename(os.path.dirname(parent)) if os.path.basename(parent) == 'seq' else ''
    # A run folder is <scenario>_<yyyyMMdd_HHmmss>: the scenario is the id's prefix.
    scenario = run.rsplit('_', 2)[0] if run.count('_') >= 2 else run
    return f'{scenario}.seq.{name}.{analysis}' if scenario else f'seq.{name}.{analysis}'


def emit(args, seq, analysis, ok, measured, detail):
    print(f"{'PASS' if ok else 'FAIL'} {analysis} {seq}: {measured}")
    if detail:
        print('  ' + detail)
    if not getattr(args, 'result_dir', None):
        return
    rid = args.id or default_id(seq, analysis)
    if args.bp and not rid.startswith('bp.'):
        rid = 'bp.' + rid
    if args.commit is not None:
        commit, dirty = args.commit, args.dirty
    else:
        commit, dirty = git_head(args.repo or os.getcwd()), git_dirty(args.repo or os.getcwd())
    path = seqlib.write_result(args.result_dir, seqlib.gate_result(rid, args.owner, ok, measured, detail, commit, os.path.abspath(seq), args.bp,
                                                                   dirty))
    print('  result', path)


def heat_png(seq, files, heat, name):
    base = np.asarray(Image.open(files[len(files) // 2]).convert('RGB')).copy()
    hm = np.clip(heat * 60, 0, 255).astype(np.uint8)
    base[..., 0] = np.maximum(base[..., 0], hm)
    base[..., 1] = np.where(hm > 0, base[..., 1] // 3, base[..., 1])
    base[..., 2] = np.where(hm > 0, base[..., 2] // 3, base[..., 2])
    out = os.path.join(seq, name)
    Image.fromarray(base).save(out)
    return out


def cmd_flicker(args, seq=None):
    seq = seq or args.seq
    files, rows, _ = load(seq)
    lumas = [seqlib.load_luma(f) for f in files]
    states = [seqlib.frame_state(r) for r in rows] if rows else None
    if states is not None and len(states) < len(lumas):
        states += [states[-1]] * (len(lumas) - len(states))
    mask = None
    if getattr(args, 'mask', None):
        mask = np.asarray(Image.open(args.mask).convert('L')) > 127
    known = seqlib.known_flicker_mask(os.path.basename(os.path.abspath(seq)), lumas[0].shape)
    if known is not None:
        mask = known if mask is None else mask | known
    r = seqlib.flicker(lumas, states, mask, args.th, args.back, args.within, max_toggles=args.max_toggles, static_only=args.static)
    analysis = 'static_flicker' if args.static else 'flicker'
    lines = [f'frames {r["n"]}; toggles {r["toggles"]}; pixels over {args.max_toggles} toggles in 10 s: {r["bad_px"]}; worst pixel {r["worst"]}']
    if r['heat'] is not None and r['toggles']:
        lines.append('heat map ' + heat_png(seq, files, r['heat'], analysis + '_heat.png'))
        lines.append('top blocks (toggles, x, y): ' + ', '.join(f'{s}@{x},{y}' for s, x, y in seqlib.hot_blocks(r['heat'], top=10)))
        lines.append('frames: ' + ', '.join(f'{i}:{n}px {bb}' for i, n, bb in r['frames'][:12]))
    with open(os.path.join(seq, analysis + '.txt'), 'w', encoding='utf-8') as f:
        f.write('\n'.join(lines) + '\n')
    emit(args, seq, analysis, r['pass'], f'{r["bad_px"]} px toggling > {args.max_toggles}x in 10 s (worst {r["worst"]})', '; '.join(lines[1:3]))
    return r['pass']


def rgb_frames(files):
    return [np.asarray(Image.open(f).convert('RGB')) for f in files]


def cmd_flash(args, seq=None):
    seq = seq or args.seq
    files, _, _ = load(seq)
    r = seqlib.flash(rgb_frames(files), th=args.flash_th, max_per_s=args.max_per_s)
    detail = f'full-field changes at frames {r["full_field"][:10]}; red {r["red"][:10]}; busiest cells {sorted(r["cells"].items(), key=lambda kv: -kv[1])[:5]}'
    emit(args, seq, 'flash', r['pass'], f'{r["worst_per_s"]} flashes/s at worst (max {args.max_per_s}); {len(r["red"])} red full-field', detail)
    return r['pass']


def cmd_latency(args, seq=None):
    seq = seq or args.seq
    files, rows, events = load(seq)
    if not any(e.get('channel') in ('mouse', 'key') for e in events):
        print(f'SKIP latency {seq}: no press in events.tsv')
        return True
    lumas = [seqlib.load_luma(f) for f in files]
    roi = None
    if getattr(args, 'roi', None):
        roi = tuple(float(v) for v in args.roi.split(','))
    r = seqlib.latency(lumas, rows, events, roi=roi, max_frames=args.max_frames, need_cue=args.need_cue)
    if getattr(args, 'track', None) and rows:
        # The ROI is the tracked object's rect at each press.
        r = {'presses': [], 'pass': True}
        index_of = {int(row['frame']): int(row['i']) for row in rows}
        for e in events:
            if e.get('channel') not in ('mouse', 'key'):
                continue
            i = index_of.get(int(e['frame']))
            if i is None or i >= len(rows):
                continue
            rect = seqlib.parse_rects(rows[i].get('tracked', '')).get(args.track)
            sub = seqlib.latency(lumas, rows, [x for x in events if x is e or x.get('channel') not in ('mouse', 'key')], roi=rect,
                                 max_frames=args.max_frames, need_cue=args.need_cue)
            r['presses'] += sub['presses']
        r['pass'] = bool(r['presses']) and all(p['pass'] for p in r['presses'])
    worst = max((p['visual_frames'] for p in r['presses'] if p['visual_frames'] is not None), default=None)
    missing = sum(1 for p in r['presses'] if p['visual_frames'] is None)
    detail = '; '.join(f'press f{p["frame"]} {p["name"]}: visual {p["visual_frames"]}, cue {p["cue_frames"]}' for p in r['presses'][:12])
    emit(args, seq, 'latency', r['pass'], f'{len(r["presses"])} presses; worst {worst} frames to the first change (max {args.max_frames}); {missing} with no change', detail)
    return r['pass']


def cmd_frozen(args, seq=None):
    seq = seq or args.seq
    files, _, _ = load(seq)
    r = seqlib.frozen([seqlib.load_luma(f) for f in files])
    ok = r['seconds'] <= args.max_seconds
    emit(args, seq, 'frozen', ok, f'longest still run {r["seconds"]:.2f} s ({r["frames"]} frames from f{r["start"]}); max {args.max_seconds} s', '')
    return ok


def cmd_blackrun(args, seq=None):
    seq = seq or args.seq
    files, _, _ = load(seq)
    r = seqlib.black_run([seqlib.load_luma(f) for f in files])
    limit = getattr(args, 'max_black', 0.35)
    ok = r['seconds'] <= limit
    emit(args, seq, 'blackrun', ok, f'longest full-black run {r["seconds"]:.2f} s ({r["frames"]} frames from f{r["start"]}); max {limit} s', '')
    return ok


def cmd_blackpatch(args, seq=None):
    seq = seq or args.seq
    files, _, _ = load(seq)
    r = seqlib.black_patch([seqlib.load_luma(f) for f in files])
    limit = getattr(args, 'max_excess', 0.02)
    ok = r['excess'] <= limit
    emit(args, seq, 'blackpatch', ok, f'worst dark share {r["worst"] * 100:.2f} % at f{r["frame"]} against {r["base"] * 100:.2f} % at the ends: '
         f'excess {r["excess"] * 100:.2f} %; max {limit * 100:.1f} %', '')
    return ok


def cmd_cuts(args, seq=None):
    seq = seq or args.seq
    files, _, _ = load(seq)
    c = seqlib.cuts([seqlib.load_luma(f) for f in files], th=args.cut_th)
    emit(args, seq, 'cuts', not c, f'{len(c)} single-frame jumps in mean luma over {args.cut_th:g} in {len(files)} frames',
         ', '.join(f'f{i} {a}' for i, a in c[:12]))
    return not c


def cmd_sound(args, seq=None):
    seq = seq or args.seq
    _, _, events = load(seq)
    if not any(e.get('channel') in ('mouse', 'key') for e in events):
        print(f'SKIP sound {seq}: no press in events.tsv')
        return True
    r = seqlib.sound(events, max_frames=args.max_frames, window=args.cue_window, need_cue=args.need_cue)
    by = {}
    for p in r['presses']:
        by[p['state']] = by.get(p['state'], 0) + 1
    worst = max((p['cue_frames'] for p in r['presses'] if p['cue_frames'] is not None), default=None)
    detail = '; '.join(f'press f{p["frame"]} {p["name"]}: {p["state"]}' + (f' {p["cue"]} at {p["cue_frames"]:+d}' if p['cue_frames'] is not None else '')
                       for p in r['presses'][:12])
    emit(args, seq, 'sound', r['pass'],
         f'{len(r["presses"])} presses: {by.get("on time", 0)} cue on time, {by.get("late", 0)} late, {by.get("silent", 0)} silent '
         f'(worst {worst} frames, max {args.max_frames}; {r["cues"]} cue rows)', detail)
    return r['pass']


def still_rows(seq):
    """The stills taken while the sequence recorded (events.tsv channel 'still'): [(frame index, still path)], the still
    in the run's stills folder beside seq/."""
    _, _, events = load(seq)
    stills = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(seq))), 'stills')
    out = []
    for e in events:
        if e.get('channel') == 'still':
            try:
                out.append((int(e['i']), os.path.join(stills, e.get('name', ''))))
            except (KeyError, ValueError):
                pass
    return out


def cmd_colour(args, seq=None):
    """GATE-05: each frame captured with a still shows the still's colour (mean R, G, B within --max-diff)."""
    seq = seq or args.seq
    rows = still_rows(seq)
    if not rows:
        print(f'SKIP colour {seq}: no still was taken while it recorded')
        return True
    roi = tuple(float(v) for v in args.colour_roi.split(',')) if getattr(args, 'colour_roi', None) else None
    worst, lines, ok = 0.0, [], True
    for i, still in rows:
        frame = os.path.join(seq, f'f{i:04d}.png')
        if not os.path.exists(frame) or not os.path.exists(still):
            ok = False
            lines.append(f'f{i:04d} or {os.path.basename(still)} is missing')
            continue
        c = seqlib.colour_match(np.asarray(Image.open(frame).convert('RGB')), np.asarray(Image.open(still).convert('RGB')), roi)
        worst = max(worst, c['diff'], c['roi_diff'] or 0.0)
        lines.append(f'f{i:04d} {c["frame"]} against {os.path.basename(still)} {c["still"]}' +
                     (f'; region {c["roi_frame"]} against {c["roi_still"]}' if roi else ''))
    ok = ok and worst <= args.max_diff
    emit(args, seq, 'colour', ok, f'{len(rows)} frame(s) against their stills: worst mean RGB difference {worst:g} (max {args.max_diff:g})', '; '.join(lines[:6]))
    return ok


def cmd_windows(args, seq=None):
    """CITY-05: the lit window squares of a night city recording (a citywin_ sequence) do not turn on and off: no frame has more than --max-px toggling bright pixels."""
    seq = seq or args.seq
    files, _, _ = load(seq)
    counts = seqlib.window_toggles([seqlib.load_luma(f) for f in files], args.lit, 40.0, args.back, args.within)
    worst = max(counts) if counts else 0
    ok = len(counts) >= 30 and worst <= args.max_px
    over = ', '.join(f'{i + 1}:{n}px' for i, n in enumerate(counts) if n > args.max_px)[:300]
    emit(args, seq, 'windows', ok, f'{len(files)} frames; lit window pixels toggling per frame: worst {worst} (max {args.max_px}), total {sum(counts)}', over)
    return ok


def cmd_hitches(args, seq=None):
    seq = seq or args.seq
    _, rows, _ = load(seq)
    r = seqlib.hitches(rows, args.budget_ms)
    ok = r['frames'] > 0 and not r['over']
    emit(args, seq, 'hitches', ok, f'{len(r["over"])} of {r["frames"]} frames over {args.budget_ms:.1f} ms; worst {r["worst"]:.1f} ms, median {r["median"]:.1f} ms',
         ', '.join(f'f{i} {t:.0f} ms' for i, t in r['over'][:12]) + ('' if r['frames'] else 'no frame times: record with the realtime op'))
    return ok


def cmd_all(args):
    # Each analysis writes its own result under its default id.
    args.id = None
    if seqlib.is_timing(args.seq):
        # A timing sequence has frame times and no frames: the hitch measurement is all it is for.
        return cmd_hitches(args)
    name = os.path.basename(os.path.abspath(args.seq))
    # A pan_ sequence is the camera's pan across the desk: the whole frame moves by design, so its textures toggle. It keeps its cue, latency and
    # sound checks; the same scene at rest is judged for flicker in a steady sequence.
    # A rain_ sequence is falling rain, moving pixels by design: it is recorded for its direction, never judged for flicker.
    rain = name.startswith(('rain_', 'pan_'))
    # A camera_moves run pans the whole frame, so pixels toggle past every edge by design: its sequences are judged for black patches.
    camera = os.path.basename(os.path.dirname(os.path.dirname(os.path.abspath(args.seq)))).startswith('camera_moves')
    # A citywin_ sequence is the night city, whose cars and clouds move by design: it is judged by the lit window squares alone.
    ok = rain or (cmd_blackpatch(args) if camera else cmd_windows(args) if name.startswith('citywin_') else cmd_flicker(args))
    ok = cmd_flash(args) and ok
    if not seqlib.is_timing(args.seq):
        ok = cmd_blackrun(args) and ok
    if seqlib.motion_still(args.seq):
        print(f'SKIP cuts {args.seq}: recorded with motion off (Reduced Motion or intensity 0: the views cut by design)')
    else:
        ok = cmd_cuts(args) and ok
    ok = cmd_latency(args) and ok
    ok = cmd_sound(args) and ok
    if still_rows(args.seq):
        ok = cmd_colour(args) and ok
    if rain:
        ok = cmd_rain(args) and ok   # the gate check city.weather.rain.direction reads this result
    return ok


def cmd_rain(args, seq=None):
    """CITY-WEATHER direction: the streaks move down the screen (dy > 0) along their slant (within 20 degrees); a deep rain has layers, the strongest one is judged, and the layers fall at 300 to 1800 px/s at 1080p."""
    seq = seq or args.seq
    files, rows, _ = load(seq)
    r = seqlib.rain_motion([np.asarray(Image.open(f).convert('RGB')) for f in files])
    scale = float(rows[0]['screenW']) / float(rows[0]['capW'])   # the capture may be smaller than the screen
    r['dx'] *= scale
    r['dy'] *= scale
    ok = 300 <= r['dy'] <= 1800 and r['angle'] <= 20
    emit(args, seq, 'rain', ok, f'motion dx {r["dx"]:.0f} dy {r["dy"]:.0f} px/s, {r["angle"]:.1f} degrees off the slant',
         'the streak axis pointing down is (%.2f, %.2f)' % (r['axis_dx'], r['axis_dy']))
    return ok


def cmd_depth(args):
    """CITY-02 depth (city_depth2): at each size the night city with the effects off differs from the city with them on (beams, trails, blur), and the pointer at the left edge shows another city than at the right edge (parallax)."""
    stills = os.path.join(args.run, 'stills')
    ok = True
    for size in ('1920x1080', '1280x1024'):
        def img(n):
            return np.asarray(Image.open(os.path.join(stills, f'{n}_{size}.png')).convert('RGB'))
        fx = seqlib.mean_abs_diff(img('beam_night_on'), img('beam_night_off'))
        pan = seqlib.mean_abs_diff(img('p_left'), img('p_right'))
        good = fx >= args.min_fx and pan >= args.min_pan
        ok = ok and good
        emit(args, args.run, 'depth_' + size, good, f'effects on vs off {fx:.2f}, pointer left vs right {pan:.2f} (of 255) at {size}',
             f'needs at least {args.min_fx} and {args.min_pan}')
    return ok


def cmd_gif(args):
    files, rows, _ = load(args.seq)
    frames = []
    for i, f in enumerate(files):
        if i < args.start or (args.end is not None and i > args.end) or (i - args.start) % args.step:
            continue
        im = Image.open(f).convert('RGB')
        if i < len(rows):
            st = seqlib.frame_state(rows[i])
            if st['mouse']:
                x, y = st['mouse']
                down = rows[i].get('down') == '1'
                d = ImageDraw.Draw(im)
                d.ellipse([x - 7, y - 7, x + 7, y + 7], outline=(255, 0, 0) if down else (255, 255, 0), width=3)
        ImageDraw.Draw(im).text((6, 6), f'{os.path.basename(args.seq)} f{i:03d} t={i / seqlib.FPS:.2f}s', fill=(255, 255, 255))
        if args.scale != 1:
            im = im.resize((int(im.width * args.scale), int(im.height * args.scale)), Image.LANCZOS)
        frames.append(im.quantize(colors=128, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE))
    if not frames:
        print('no frames')
        return False
    frames[0].save(args.out, save_all=True, append_images=frames[1:], duration=int(1000 / seqlib.FPS * args.step), loop=0, optimize=True)
    print('gif', args.out, len(frames), 'frames')
    return True


def cmd_sheet(args):
    files, _, _ = load(args.seq)
    sel = [i for i in range(len(files)) if i >= args.start and (args.end is None or i <= args.end) and (i - args.start) % args.step == 0]
    if not sel:
        print('no frames')
        return False
    w = 480
    ims = []
    for i in sel:
        im = Image.open(files[i]).convert('RGB')
        im = im.resize((w, int(w * im.height / im.width)))
        ImageDraw.Draw(im).text((4, 4), f'f{i}', fill=(255, 255, 0))
        ims.append(im)
    rows = (len(ims) + args.cols - 1) // args.cols
    sheet = Image.new('RGB', (args.cols * w, rows * ims[0].height))
    for k, im in enumerate(ims):
        sheet.paste(im, ((k % args.cols) * w, (k // args.cols) * ims[0].height))
    sheet.save(args.out)
    print('sheet', args.out, len(ims), 'frames')
    return True


def cmd_side(args):
    """Our sequence next to a reference clip's frames (Papers, Please or ReStory, FIX_PLAN_v2 rule 8), as one GIF."""
    ours = seqlib.frame_files(args.seq)
    ref = sorted(f for f in os.listdir(args.ref) if f.lower().endswith('.png'))
    n = min(len(ours), len(ref)) if args.frames <= 0 else min(args.frames, len(ours), len(ref))
    if n == 0:
        print('no frames')
        return False
    frames = []
    for k in range(0, n, args.step):
        a = Image.open(ours[k]).convert('RGB')
        b = Image.open(os.path.join(args.ref, ref[k])).convert('RGB')
        h = args.height
        a = a.resize((int(a.width * h / a.height), h))
        b = b.resize((int(b.width * h / b.height), h))
        both = Image.new('RGB', (a.width + b.width + 8, h), (0, 0, 0))
        both.paste(a, (0, 0))
        both.paste(b, (a.width + 8, 0))
        ImageDraw.Draw(both).text((6, 6), f'ours f{k}', fill=(255, 255, 0))
        ImageDraw.Draw(both).text((a.width + 14, 6), f'reference f{k}', fill=(255, 255, 0))
        frames.append(both.quantize(colors=160, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE))
    frames[0].save(args.out, save_all=True, append_images=frames[1:], duration=int(1000 / seqlib.FPS * args.step), loop=0, optimize=True)
    print('side by side', args.out, len(frames), 'frames')
    return True


def cmd_blockiness(args):
    for p in args.pngs:
        print(f'{p}\t{seqlib.blockiness(np.asarray(Image.open(p).convert("RGBA"))):.2f}')
    return True


def cmd_import_run(args):
    with open(args.run, encoding='utf-8') as f:
        run = json.load(f)
    commit, dirty = args.commit, args.dirty
    if commit is None and args.build_info:
        with open(args.build_info, encoding='utf-8-sig') as f:
            info = json.load(f)
        commit, dirty = info.get('commit', ''), bool(info.get('dirty', False))
    if commit is None:
        commit, dirty = git_head(args.repo or os.getcwd()), git_dirty(args.repo or os.getcwd())
    results = seqlib.results_from_run(run, commit, os.path.dirname(os.path.abspath(args.run)), args.bp, dirty)
    for r in results:
        seqlib.write_result(args.result_dir, r)
    print(f'imported {len(results)} result(s) from {args.run} into {args.result_dir} (commit {commit or "unknown"})')
    return all(r['pass'] for r in results)


def parser():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest='cmd', required=True)

    def result_opts(p):
        p.add_argument('--result-dir')
        p.add_argument('--id')
        p.add_argument('--owner', default='QA-RIG')
        p.add_argument('--commit')
        p.add_argument('--dirty', action='store_true')
        p.add_argument('--repo')
        p.add_argument('--bp', action='store_true')

    def flicker_opts(p):
        p.add_argument('--static', action='store_true')
        p.add_argument('--mask')
        p.add_argument('--th', type=float, default=24.0)
        p.add_argument('--back', type=float, default=8.0)
        p.add_argument('--within', type=int, default=3)
        p.add_argument('--max-toggles', type=int, default=2)

    def windows_opts(p):
        p.add_argument('--lit', type=float, default=80.0)
        p.add_argument('--max-px', type=int, default=40)

    def flash_opts(p):
        p.add_argument('--max-per-s', type=int, default=3)
        p.add_argument('--flash-th', type=float, default=20.0)

    def latency_opts(p):
        p.add_argument('--roi')
        p.add_argument('--track')
        p.add_argument('--need-cue', action='store_true')
        p.add_argument('--max-frames', type=int, default=1)

    def sound_opts(p):
        p.add_argument('--cue-window', type=int, default=6)

    def cuts_opts(p):
        p.add_argument('--cut-th', type=float, default=15.0)

    def colour_opts(p):
        p.add_argument('--max-diff', type=float, default=3.0)
        p.add_argument('--colour-roi')

    p = sub.add_parser('flicker'); p.add_argument('seq'); flicker_opts(p); result_opts(p); p.set_defaults(fn=cmd_flicker)
    p = sub.add_parser('flash'); p.add_argument('seq'); flash_opts(p); result_opts(p); p.set_defaults(fn=cmd_flash)
    p = sub.add_parser('latency'); p.add_argument('seq'); latency_opts(p); result_opts(p); p.set_defaults(fn=cmd_latency)
    p = sub.add_parser('sound'); p.add_argument('seq'); p.add_argument('--need-cue', action='store_true')
    p.add_argument('--max-frames', type=int, default=1); sound_opts(p); result_opts(p); p.set_defaults(fn=cmd_sound)
    p = sub.add_parser('frozen'); p.add_argument('seq'); p.add_argument('--max-seconds', type=float, default=0.25); result_opts(p); p.set_defaults(fn=cmd_frozen)
    p = sub.add_parser('blackrun'); p.add_argument('seq'); p.add_argument('--max-black', type=float, default=0.35); result_opts(p); p.set_defaults(fn=cmd_blackrun)
    p = sub.add_parser('blackpatch'); p.add_argument('seq'); p.add_argument('--max-excess', type=float, default=0.02); result_opts(p); p.set_defaults(fn=cmd_blackpatch)
    p = sub.add_parser('cuts'); p.add_argument('seq'); cuts_opts(p); result_opts(p); p.set_defaults(fn=cmd_cuts)
    p = sub.add_parser('colour'); p.add_argument('seq'); colour_opts(p); result_opts(p); p.set_defaults(fn=cmd_colour)
    p = sub.add_parser('hitches'); p.add_argument('seq'); p.add_argument('--budget-ms', type=float, default=1000.0 / 30 + 0.1); result_opts(p); p.set_defaults(fn=cmd_hitches)
    p = sub.add_parser('all'); p.add_argument('seq'); flicker_opts(p); windows_opts(p); flash_opts(p); latency_opts(p); sound_opts(p); cuts_opts(p)
    colour_opts(p); result_opts(p)
    p.add_argument('--budget-ms', type=float, default=1000.0 / 30 + 0.1); p.set_defaults(fn=cmd_all)
    p = sub.add_parser('windows'); p.add_argument('seq'); flicker_opts(p); windows_opts(p); result_opts(p); p.set_defaults(fn=cmd_windows)
    p = sub.add_parser('rain'); p.add_argument('seq'); result_opts(p); p.set_defaults(fn=cmd_rain)
    p = sub.add_parser('depth'); p.add_argument('run'); p.add_argument('--min-fx', type=float, default=0.3); p.add_argument('--min-pan', type=float, default=1.0)
    result_opts(p); p.set_defaults(fn=cmd_depth)
    p = sub.add_parser('gif'); p.add_argument('seq'); p.add_argument('out'); p.add_argument('--scale', type=float, default=0.67)
    p.add_argument('--start', type=int, default=0); p.add_argument('--end', type=int); p.add_argument('--step', type=int, default=1); p.set_defaults(fn=cmd_gif)
    p = sub.add_parser('sheet'); p.add_argument('seq'); p.add_argument('out'); p.add_argument('--start', type=int, default=0)
    p.add_argument('--end', type=int); p.add_argument('--step', type=int, default=3); p.add_argument('--cols', type=int, default=4); p.set_defaults(fn=cmd_sheet)
    p = sub.add_parser('side'); p.add_argument('seq'); p.add_argument('ref'); p.add_argument('out'); p.add_argument('--frames', type=int, default=0)
    p.add_argument('--step', type=int, default=1); p.add_argument('--height', type=int, default=360); p.set_defaults(fn=cmd_side)
    p = sub.add_parser('blockiness'); p.add_argument('pngs', nargs='+'); p.set_defaults(fn=cmd_blockiness)
    p = sub.add_parser('import-run'); p.add_argument('run'); p.add_argument('--result-dir', required=True); p.add_argument('--bp', action='store_true')
    p.add_argument('--commit'); p.add_argument('--dirty', action='store_true'); p.add_argument('--build-info'); p.add_argument('--repo')
    p.set_defaults(fn=cmd_import_run)
    return ap


def main(argv=None):
    args = parser().parse_args(argv)
    return 0 if args.fn(args) else 1


if __name__ == '__main__':
    sys.exit(main())
