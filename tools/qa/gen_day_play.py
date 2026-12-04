"""Writes tools/qa/scenarios/day_play_*.json: every day of the game played from its briefing to the next day's briefing.

qa-all-days (2026-12-01): one scenario per part of a day, at most PART travellers each (about 6 minutes of play).
Each part starts from the title (New Run, the day jump), skips the travellers of the earlier parts by the cheat
menu's correct decision, plays its own travellers by real input, closes the shift, plays Home through Sleep and
waits for the next day's briefing (the last day: the ending). Day counts and queues come from world_source.json.

Run: python tools/qa/gen_day_play.py (from the project root). The ops are checked by test_seqlib.py ScenarioTests.
"""
import json
import math
import os

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.join(HERE, '..', '..')
OUT = os.path.join(HERE, 'scenarios')
PART = 5  # the most travellers played by real input in one scenario

# The day a desk machine comes (world_source days[].introduces); machinePress presses it on the part's first traveller.
MACHINES = [(5, 'scanner'), (9, 'torch'), (17, 'reader')]


def s(op, **kw):
    step = {'op': op}
    step.update(kw)
    return step


def res(w, h):
    return [s('res', w=w, h=h), s('wait', n=2)]


def still_both(name):
    """A still at 1920x1080 and the same at 1280x1024."""
    return [s('still', name=name)] + res(1280, 1024) + [s('still', name=name)] + res(1920, 1080)


def traveller_day1(d, k, first):
    """Day 1 with the tutorial on: the case read by real input as person_d1 reads it (destination, valid until, photo)."""
    t = f'd{d:02d}_t{k}'
    steps = [
        s('wait', f=2),
        s('counterDrag', name=f'{t}_passport', text='office'),
        s('wait', f=2),
        s('key', key='Space'),
        s('wait', f=1),
        s('personPick', text='Destination', name=f'{t}_dest'),
        s('wait', f=1.2),
        s('personRulebook', name=f'{t}_rule'),
        s('personReadout', text='destination vs rule', name=f'{t}_readout_destination'),
        s('personPick', text='Valid Until', name=f'{t}_exp'),
        s('wait', f=1.2),
        s('personCalendar', name=f'{t}_cal'),
        s('personReadout', text='valid until vs calendar', name=f'{t}_readout_expiry'),
        s('personFace', name=f'{t}_face'),
        s('personPick', text='Photo', name=f'{t}_photo'),
        s('personReadout', text='face vs photo', name=f'{t}_readout_photo'),
        s('key', key='Space'),
        s('wait', f=1),
        s('personDecide'),
        s('stampView', n=1),
        s('personSettle'),
    ]
    steps += still_both(f'{t}_desk') if first else [s('still', name=f'{t}_desk')]
    steps += [
        s('stampAim', text='readout', n=-1, x=0.5, y=0.73, name=f'{t}_stamp'),
        s('stampView', n=0),
        s('personSettle'),
        s('still', name=f'{t}_office'),
        s('stampHandBack', n=0, name=t),
        s('personVerdict', name=t),
    ]
    return steps


def traveller(d, k, first):
    """Day 2 on: every paper onto the mat (the passport last, on top), the correct verdict stamped, the papers handed back."""
    t = f'd{d:02d}_t{k}'
    steps = [s('stampStack', x2=0.6, y2=0.1, name=t), s('stampView', n=1)]
    steps += still_both(f'{t}_desk') if first else [s('still', name=f'{t}_desk')]
    if first:
        steps += [s('machinePress', text=m, n=1, name=t) for day, m in MACHINES if d >= day]
    steps += [
        s('stampAim', text='correct', n=-1, name=f'{t}_stamp'),
        s('stampView', n=0),
        s('still', name=f'{t}_office'),
    ]
    if first:
        # the PC (its apps from day 2), as e2e_run looks at it
        steps += [s('key', key='Q'), s('wait', f=1.5), s('still', name=f'{t}_pc'), s('key', key='Q'), s('wait', f=0.5),
                  s('call', target='OfficeViewController.FocusOffice'), s('wait', f=1)]
    steps += [s('stampHandBack', n=0, name=t)]
    return steps


def scenario(d, last_day, queue, part, parts, lo, hi):
    """Part `part` (0-based) of day d: travellers lo..hi (1-based) by real input."""
    letter = '' if parts == 1 else 'abcdefgh'[part]
    name = f'day_play_{d:02d}{letter}'
    D = f'd{d:02d}'
    final = hi == queue
    steps = [
        s('note', text=(f'{name} (qa-all-days): day {d} of {last_day}, travellers {lo} to {hi} of {queue} by real input'
                        f'{"" if lo == 1 else f"; travellers 1 to {lo - 1} are decided by the cheat menu (RIG HELP, their play is in the earlier parts)"}'
                        f'{"" if final else f"; End Shift after traveller {hi} (RIG HELP) closes the day early"}'
                        '. Then the shift report, Home through Sleep and the next briefing'
                        f'{" (the ending after the last day)" if d == last_day else ""}.'
                        f'{" Day 1 keeps the tutorial on and reads each case as person_d1 does." if d == 1 else " The tutorial is off; each case: every paper to the mat, the correct verdict stamped (stampAim correct), the papers handed back; a liar denied with no logged evidence is scored unproven (a known limit)."}')),
        s('title'),
    ] + res(1920, 1080) + [
        s('newRun', text='Biscuit'),
        s('waitOffice', n=1),
    ]
    if d > 1:
        steps += [s('jumpday', n=d), s('flowSettled', f=120)]
    steps += [
        s('dayGate', text='briefing', n=d, f=120, name=f'{D}_briefing_shown'),
        s('waitOffice', n=d, f=30),
    ] + still_both(f'{D}_briefing') + [
        s('startShift'),
        s('dayGate', text='shift', f=30, name=f'{D}_briefing_closed'),
    ]
    if d == 1:
        steps += [s('wait', f=1), s('personWatch')]
    else:
        # RIG HELP: the tutorial off, and the stability held up so an unproven denial never fires the clerk mid-day
        steps += [s('cheat', name='Tutorial', n=0), s('cheat', name='SetStability', f=100)]
    for k in range(1, hi + 1):
        real = k >= lo
        first = k == lo
        arrive = [s('dayGate', text='traveller', f=90, name=f'{D}_traveller_{k}_arrived')]
        if k == 1:
            arrive = [s('sign')] + arrive
        if first:
            # one frame sequence per scenario: its first played traveller walking in
            steps += [s('recStart', name=f'{D}_t{k}_arrive')] + arrive + [s('wait', f=3), s('recStop')]
        else:
            steps += arrive
        if real:
            steps += traveller_day1(d, k, first) if d == 1 else traveller(d, k, first)
        else:
            steps += [s('stampHandBack', n=1, name=f'{D}_t{k}_skip')]
        steps += [s('dayGate', text='caseDone', n=k, f=30, name=f'{D}_traveller_{k}_done')]
        # the last verdict of the day closes the shift: the report covers the board after the payoff, so a player cannot serve that last call (the day ends with it)
        if (real or k == lo - 1) and not (final and k == hi):
            steps += [s('boardServe', name=f'{D}_t{k}')]
    if not final:
        steps += [
            s('dayGate', text='traveller', f=90, name=f'{D}_traveller_{hi + 1}_arrived'),
            s('cheat', name='EndShift'),
            s('stampHandBack', n=1, name=f'{D}_t{hi + 1}_close'),
        ]
    steps += [
        s('dayGate', text='results', f=120, name=f'{D}_shift_ended'),
        s('wait', f=1),
        s('still', name=f'{D}_results'),
        s('goHomeClick', name=D, f=30),
        s('dayGate', text='home', f=120, name=f'{D}_home_reached'),
        s('wait', f=2),
    ] + res(1280, 1024) + [s('still', name=f'{D}_home_first')] + res(1920, 1080) + [
        s('qaHome', name=D, f=120),
    ]
    if d < last_day:
        steps += [
            s('flowSettled', f=120),
            s('dayGate', text='briefing', n=d + 1, f=120, name=f'{D}_next_day_reached'),
            s('wait', f=1),
            s('still', name=f'{D}_next_briefing'),
        ]
    else:
        steps += [
            s('dayGate', text='ending', f=120, name=f'{D}_ending_reached'),
            s('flowEdition', f=30),
            s('flowSettled', f=5),  # the edition is laid out behind the scene change's fade (the title scene loads under it): wait for the fade to clear before the stills and the click
        ] + still_both(f'{D}_ending_edition') + [
            s('click', target='EveningEdition/Page/Buttons/TitleButton'),
            s('wait', f=2),
            s('still', name=f'{D}_title_end'),
        ]
    return name, {'name': name, 'owner': 'qa-all-days', 'seed': 12345, 'steps': steps}


def split(queue):
    """The (lo, hi) ranges of a day's parts: at most PART travellers each, as even as they come."""
    parts = math.ceil(queue / PART)
    bounds, lo = [], 1
    for p in range(parts):
        size = queue // parts + (1 if p < queue % parts else 0)
        bounds.append((lo, lo + size - 1))
        lo += size
    return bounds


def build():
    with open(os.path.join(ROOT, 'Assets', 'Data', 'World', 'world_source.json'), encoding='utf-8') as f:
        days = json.load(f)['days']
    last = max(day['day'] for day in days)
    out = {}
    for day in days:
        ranges = split(day['queue'])
        for p, (lo, hi) in enumerate(ranges):
            name, sc = scenario(day['day'], last, day['queue'], p, len(ranges), lo, hi)
            out[name] = sc
    return out


def main():
    scenarios = build()
    # self-check: every day's parts cover its queue once, in order
    assert split(18) == [(1, 5), (6, 10), (11, 14), (15, 18)] and split(8) == [(1, 4), (5, 8)] and split(5) == [(1, 5)], split(18)
    for name, sc in scenarios.items():
        with open(os.path.join(OUT, name + '.json'), 'w', encoding='utf-8', newline='\n') as f:
            json.dump(sc, f, indent=2, ensure_ascii=False)
            f.write('\n')
    print(f'{len(scenarios)} scenarios: {", ".join(sorted(scenarios))}')


if __name__ == '__main__':
    main()
