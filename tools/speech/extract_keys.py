"""Lists every lookup key of real speech (RealSpeech.Key) a traveller line can have.

    py tools/speech/extract_keys.py            writes tools/speech/keys.json
    py tools/speech/extract_keys.py --tables   also creates or updates the six
                                               tongue files in Assets/Resources/Speech

The key of a line is its canonical text with each English span replaced by
"{0}", "{1}", ... and each fill that does not stay English by "{value}",
"{other}", ... (see Assets/Scripts/Visuals/RealSpeech.cs). The rules here
repeat KeyWords.Spans, KeyWords.OpenSlots and TextMatch.Fold exactly. A fill
never changes a key: a listed slot's fill is one English span, any other
fill is one named part, so each template gives one key. The EditMode test
SpeechCoverageTests checks that against many fills drawn from the content.
tools/speech/runtime_extra_keys.json (written by that test when it finds a key
this script does not list) is merged in.
Run with PYTHONIOENCODING=utf-8 PYTHONUTF8=1.
"""
import json
import os
import re
import sys
import unicodedata

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SOURCE = os.path.join(ROOT, 'Assets', 'Data', 'World', 'world_source.json')
KEYS = os.path.join(ROOT, 'tools', 'speech', 'keys.json')
EXTRA = os.path.join(ROOT, 'tools', 'speech', 'runtime_extra_keys.json')
TABLES = os.path.join(ROOT, 'Assets', 'Resources', 'Speech')
LIVING = ['greek', 'arabic', 'italian', 'german', 'chinese', 'japanese']

# Symbolic fills: the text is only read by a human, the key never holds it.
PLACE, DOCUMENT, VALUE, OTHER = '<place>', '<document>', '<value>', '<other>'


def fold(text):
    """TextMatch.Fold: (folded text, map of each folded character to its index in text)."""
    out, mapping = [], []
    for i, c in enumerate(text):
        if unicodedata.category(c) in ('Mn', 'Mc', 'Me'):
            continue
        f = c
        if ord(c) > 0x7f:
            d = unicodedata.normalize('NFD', c)
            if d:
                f = d[0]
        f = f.lower()
        out.append(f if (unicodedata.category(f).startswith('L') or unicodedata.category(f) == 'Nd') else ' ')
        mapping.append(i)
    return ''.join(out), mapping


def fill_pass(template, fills, rule_slots, tongue_slot):
    """KeyWords.Fill: (text, spans, quiet, open slots)."""
    spans, quiet, open_slots = [], [], []
    if not fills:
        return template, spans, quiet, open_slots
    out = []
    length = 0
    i = 0
    while i < len(template):
        close = template.find('}', i + 1) if template[i] == '{' else -1
        slot = template[i + 1:close] if close > i else None
        if slot is None or slot not in fills:
            out.append(template[i])
            length += 1
            i += 1
            continue
        value = fills[slot] or ''
        if value and slot == tongue_slot:
            quiet.append((length, len(value)))
            open_slots.append((length, len(value), slot))
        elif value and slot in rule_slots:
            spans.append((length, len(value)))
        elif value:
            open_slots.append((length, len(value), slot))
        out.append(value)
        length += len(value)
        i = close + 1
    return ''.join(out), spans, quiet, open_slots


def merge(spans):
    spans = sorted(spans)
    merged = []
    for s, l in spans:
        if merged and s <= merged[-1][0] + merged[-1][1]:
            end = max(merged[-1][0] + merged[-1][1], s + l)
            merged[-1] = (merged[-1][0], end - merged[-1][0])
        else:
            merged.append((s, l))
    return merged


def cut(spans, quiet):
    for qs, ql in quiet:
        kept = []
        for s, l in spans:
            end, qend = s + l, qs + ql
            if end <= qs or s >= qend:
                kept.append((s, l))
                continue
            if s < qs:
                kept.append((s, qs - s))
            if end > qend:
                kept.append((qend, end - qend))
        spans = kept
    return spans


def analyse(template, fills, rule, tongue_slot=None):
    """(text, English spans, open slots) of a line: KeyWords.Spans and KeyWords.OpenSlots."""
    rule_slots = rule['slots']
    text, spans, quiet, open_slots = fill_pass(template, fills, rule_slots, tongue_slot)
    folded, mapping = fold(text)
    for word in rule['words']:
        if not word.strip():
            continue
        w, _ = fold(word)
        if not w:
            continue
        at = folded.find(w)
        while at >= 0:
            end = at + len(w)
            before = at == 0 or not (folded[at - 1].isalpha() or folded[at - 1].isdigit())
            after = end == len(folded) or not (folded[end].isalpha() or folded[end].isdigit())
            if before and after:
                start = mapping[at]
                spans.append((start, (mapping[end] if end < len(mapping) else len(text)) - start))
            at = folded.find(w, at + 1)
    if rule['digits']:
        i = 0
        while i < len(text):
            if '0' <= text[i] <= '9':
                start = i
                while i + 1 < len(text) and '0' <= text[i + 1] <= '9':
                    i += 1
                spans.append((start, i - start + 1))
            i += 1
    return text, cut(merge(spans), quiet), open_slots


def split(text, english, slots):
    """RealSpeech.Split: (key, en) where en shows each placeholder with what it stands for."""
    parts = [(s, l, n) for s, l, n in slots if s >= 0 and l > 0 and s + l <= len(text)]
    slot_count = len(parts)
    for s, l in english:
        if s < 0 or l <= 0 or s + l > len(text):
            continue
        if any(s < p[0] + p[1] and p[0] < s + l for p in parts[:slot_count]):
            continue
        parts.append((s, l, None))
    parts.sort(key=lambda p: p[0])
    key, en = [], []
    at, number = 0, 0
    for s, l, n in parts:
        if s < at:
            continue
        if n is None:
            name = str(number)
            number += 1
            shown = '[%s:%s]' % (name, text[s:s + l])
        else:
            name = n
            shown = '[%s]' % n
        key.append(text[at:s] + '{' + name + '}')
        en.append(text[at:s] + shown)
        at = s + l
    key.append(text[at:])
    en.append(text[at:])
    return ''.join(key), ''.join(en)


def templates(d):
    """(where, template, mode) of every line a traveller can say. Modes: claim, say_doc, say, answer, confront, plain."""
    iv = d['interview']
    out = []

    def rows(where, rows_, mode, *fields):
        for i, row in enumerate(rows_ or []):
            for f in fields:
                text = row.get(f)
                if text:
                    out.append(('%s[%d].%s' % (where, i + 1, f), text, mode))

    v = iv['voices']
    rows('interview.claims', iv['claims'], 'claim', 'text')
    rows('interview.voices.claims', v['claims'], 'claim', 'text')
    out.append(('interview.claims (no line: the place alone)', '{place}', 'claim'))
    if iv.get('requestReply'):
        out.append(('interview.requestReply', iv['requestReply'], 'say_doc'))
    rows('interview.voices.handOver', v['handOver'], 'say_doc', 'text')
    rows('interview.voices.missingForms', v['missingForms'], 'say_doc', 'text')
    rows('interview.missingFormReplies', iv['missingFormReplies'], 'say_doc', 'text')
    rows('interview.voices.spoken', v['spoken'], 'say', 'text')
    rows('interview.requests', iv['requests'], 'say', 'reply')
    rows('interview.voices.smallTalk', v['smallTalk'], 'say', 'text')
    rows('interview.kindSmallTalk', iv['kindSmallTalk'], 'say', 'text')
    for kind in ('places', 'eras'):
        for p in d[kind]:
            for i, s in enumerate(p.get('smallTalk', [])):
                out.append(('%s.%s.smallTalk[%d]' % (kind, p.get('id') or p.get('displayName'), i + 1), s, 'say'))
    rows('interview.voices.reactions', v['reactions'], 'say', 'text', 'then')
    rows('interview.reactions', iv['reactions'], 'say', 'text', 'then')
    rows('interview.voices.slips', v['slips'], 'say', 'text')
    rows('interview.slips', iv['slips'], 'say', 'text')
    rows('interview.voices.waiverPad', v['waiverPad'], 'say', 'text')
    rows('interview.waiverPad.replies', iv['waiverPad']['replies'], 'say', 'text')
    rows('interview.voices.confront', v['confront'], 'confront', 'text')
    rows('interview.confront.replies', iv['confront']['replies'], 'confront', 'text')
    for q in d['questions']:
        if q.get('answer'):
            out.append(('questions.%s.answer' % q['id'], q['answer'], 'answer'))
        for i, o in enumerate(q.get('overrides', [])):
            if o.get('answer'):
                out.append(('questions.%s.overrides[%d].answer' % (q['id'], i + 1), o['answer'], 'answer'))
    rows('interview.voices.answers', v['answers'], 'answer', 'text')
    for dlg in d['dialogs']:
        for node in dlg.get('nodes', []):
            lines = list(node.get('lines', []))
            for ch in node.get('choices', []):
                lines += ch.get('lines', [])
            for line in lines:
                if line.get('speaker') == 'Traveller' and line.get('text'):
                    out.append(('dialogs.%s.%s.%s' % (dlg['id'], node['id'], line.get('id', '')), line['text'], 'plain'))
    return out


FILLS = {
    'claim': ({'place': PLACE}, None),
    'say_doc': ({'place': PLACE, 'document': DOCUMENT}, None),
    'say': ({'place': PLACE, 'document': ''}, None),
    'answer': ({'value': VALUE, 'place': PLACE}, 'value'),
    'confront': ({'value': VALUE, 'other': OTHER, 'place': PLACE}, None),
    'plain': (None, None),
}


def extract():
    d = json.load(open(SOURCE, encoding='utf-8'))
    rule = d['translation']['keyWords']
    keys, order, problems = {}, [], []
    for where, template, mode in templates(d):
        fills, tongue_slot = FILLS[mode]
        text, english, open_slots = analyse(template, fills, rule, tongue_slot)
        key, en = split(text, english, open_slots)
        left = re.sub(r'\{(\d+|[a-z]+)\}', '', key)
        if '{' in left or '}' in left:
            problems.append('%s: a brace is left in the key %r' % (where, key))
        if key not in keys:
            keys[key] = {'key': key, 'en': en, 'where': where}
            order.append(key)
    if os.path.exists(EXTRA):
        for row in json.load(open(EXTRA, encoding='utf-8')):
            if row['key'] not in keys:
                keys[row['key']] = {'key': row['key'], 'en': row.get('en') or row['key'], 'where': row.get('where') or 'runtime'}
                order.append(row['key'])
    return [keys[k] for k in order], problems


def write_tables(rows):
    os.makedirs(TABLES, exist_ok=True)
    current = {r['key'] for r in rows}
    for tongue in LIVING:
        path = os.path.join(TABLES, tongue + '.json')
        old = {}
        if os.path.exists(path):
            for r in json.load(open(path, encoding='utf-8')):
                old[r['key']] = r
        stale = [k for k in old if k not in current]
        table = [{'key': r['key'], 'en': r['en'], 'text': old.get(r['key'], {}).get('text', '')} for r in rows]
        table += [old[k] for k in stale]  # an old translation is never dropped by this script
        with open(path, 'w', encoding='utf-8', newline='\n') as f:
            json.dump(table, f, ensure_ascii=False, indent=1)
            f.write('\n')
        print('%s: %d rows, %d translated, %d stale' % (path, len(table), sum(1 for r in table if r.get('text')), len(stale)))


def main():
    rows, problems = extract()
    with open(KEYS, 'w', encoding='utf-8', newline='\n') as f:
        json.dump(rows, f, ensure_ascii=False, indent=1)
        f.write('\n')
    print('%s: %d keys' % (KEYS, len(rows)))
    for p in problems:
        print('PROBLEM', p)
    if '--tables' in sys.argv:
        write_tables(rows)
    return 1 if problems else 0


if __name__ == '__main__':
    sys.exit(main())
