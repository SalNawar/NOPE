"""Lists the CUT and PILE lines of a run's cues.tsv (the sound mix's cue log, written by QaRunner).

usage: python tools/qa/cuelog.py <run folder> [--replay-old]

CUT  = a clip stopped before 90 percent of its length (an "end" row that played less), or faded before 60 percent (the fade of a quieter voice that makes room is allowed past 60 percent).
PILE = the same cue started again within 80 ms, or more than the bank's voiceCap one-shot voices sounding at once (a clip sounds until 90 percent of its length, less the shared 1 ms margin of SfxVoices.Margin).
DROPPED NEVER-DROP = a "drop" row of a cue whose rank is 1 in the sound bank (the player's own hand): there must be none.
--replay-old reads every ask (start and gap rows) as if the old rules played it (no gap, no cap, one voice each),
which is the sound player of before the fix: it lists the piles that player made on the same asks.
Exit code 1 when a CUT or PILE line exists.
"""
import os
import re
import sys

GAP, MARGIN, FADE_AFTER = 0.08, 0.001, 0.6
BANK = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Assets', 'Data', 'Config', 'SoundBank_Default.asset')


def bank_text():
    try:
        return open(BANK, encoding='utf-8').read()
    except OSError:
        return ''


def voice_cap():
    """The cap of one-shots at once: voiceCap of the sound bank (8 when it is not written there)."""
    m = re.search(r'^  voiceCap: (\d+)$', bank_text(), re.M)
    return int(m.group(1)) if m else 8


def never_drop():
    """The ids of the cues with rank 1 in the sound bank (empty when the bank is not found)."""
    text = bank_text()
    return {m.group(1) for m in re.finditer(r'- id: (\w+)\n(?:    .*\n)*?    rank: 1\n', text)}


def load(folder):
    rows = []
    for ln in open(os.path.join(folder, 'cues.tsv'), encoding='utf-8').read().splitlines()[1:]:
        t, kind, cue, length, voice, played = ln.split('\t')
        rows.append((float(t), kind, cue, float(length), int(voice), float(played)))
    return rows


def lists(rows, replay_old):
    maxv = voice_cap()
    cuts, piles, sounding, last = [], [], [], {}
    for t, kind, cue, length, voice, played in rows:
        if not replay_old and ((kind == 'end' and played < 0.9 * length - 0.1) or (kind == 'fade' and played < FADE_AFTER * length - 0.01)):
            cuts.append(f'{t:.3f} CUT {cue} stopped at {played:.3f} of {length:.3f} s (voice {voice})')
        if kind == 'start' or (replay_old and kind in ('gap', 'drop')):
            if cue in last and t - last[cue] < GAP:
                piles.append(f'{t:.3f} PILE {cue} again after {1000 * (t - last[cue]):.0f} ms')
            last[cue] = t
            sounding = [e for e in sounding if e - t > MARGIN] + [t + 0.9 * length]
            if len(sounding) > maxv:
                piles.append(f'{t:.3f} PILE {len(sounding)} one-shot voices at once (new: {cue})')
    return cuts, piles


def main(argv):
    rows = load(argv[1])
    replay = '--replay-old' in argv
    cuts, piles = lists(rows, replay)
    starts = sum(1 for r in rows if r[1] == 'start')
    asks = starts + sum(1 for r in rows if r[1] in ('gap', 'drop'))
    print(f'{argv[1]}: {len(rows)} rows, {asks} asks, {starts} starts, {sum(1 for r in rows if r[1]=="gap")} gap refusals, '
          f'{sum(1 for r in rows if r[1]=="fade")} fades, {sum(1 for r in rows if r[1]=="drop")} drops')
    for line in cuts + piles:
        print(line)
    keep = never_drop()
    lost = [f'{r[0]:.4f} DROPPED NEVER-DROP {r[2]}' for r in rows if r[1] == 'drop' and r[2] in keep]
    for line in lost:
        print(line)
    drops = sum(1 for r in rows if r[1] == 'drop')
    print(f'{len(cuts)} CUT, {len(piles)} PILE, {len(lost)} dropped never-drop, {drops} of {asks} asks dropped ({100.0 * drops / max(1, asks):.1f} %)' + (' (replay of the old rules)' if replay else ''))
    return 1 if cuts or piles or lost else 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
