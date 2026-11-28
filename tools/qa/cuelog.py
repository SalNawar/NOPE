"""Lists the CUT and PILE lines of a run's cues.tsv (the sound mix's cue log, written by QaRunner).

usage: python tools/qa/cuelog.py <run folder> [--replay-old]

CUT  = a clip stopped before 90 percent of its length (an "end" row that played less, or a "fade" row).
PILE = the same cue started again within 80 ms, or more than 4 one-shot voices sounding at once (a clip sounds until 90 percent of its length).
--replay-old reads every ask (start and gap rows) as if the old rules played it (no gap, no cap, one voice each),
which is the sound player of before the fix: it lists the piles that player made on the same asks.
Exit code 1 when a CUT or PILE line exists.
"""
import os
import sys

GAP, MAXV = 0.08, 4


def load(folder):
    rows = []
    for ln in open(os.path.join(folder, 'cues.tsv'), encoding='utf-8').read().splitlines()[1:]:
        t, kind, cue, length, voice, played = ln.split('\t')
        rows.append((float(t), kind, cue, float(length), int(voice), float(played)))
    return rows


def lists(rows, replay_old):
    cuts, piles, sounding, last = [], [], [], {}
    for t, kind, cue, length, voice, played in rows:
        if not replay_old and kind in ('fade', 'end') and played < 0.9 * length - 0.1:
            cuts.append(f'{t:.3f} CUT {cue} stopped at {played:.3f} of {length:.3f} s (voice {voice})')
        if kind == 'start' or (replay_old and kind in ('gap', 'drop')):
            if cue in last and t - last[cue] < GAP:
                piles.append(f'{t:.3f} PILE {cue} again after {1000 * (t - last[cue]):.0f} ms')
            last[cue] = t
            sounding = [e for e in sounding if e > t] + [t + 0.9 * length]
            if len(sounding) > MAXV:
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
    print(f'{len(cuts)} CUT, {len(piles)} PILE' + (' (replay of the old rules)' if replay else ''))
    return 1 if cuts or piles else 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
