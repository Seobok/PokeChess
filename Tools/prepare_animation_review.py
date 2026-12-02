"""Generate a read-only sprite review gallery. Python 3, standard library only.

Run from any directory: python3 Tools/prepare_animation_review.py
Existing progress.csv is deliberately preserved. No Unity assets are changed.
"""
import csv
import json
import re
import struct
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
CONTENT = ROOT / 'Assets/_Project/Content'
OUT = ROOT / 'Documentation/AnimationReview'
PILOTS = {'cloyster', 'snorlax', 'charizard', 'wigglytuff', 'diglett', 'moltres'}


def visual_effects():
    """Read the catalog and Unity's authored sprite rectangles, not guessed grids."""
    catalog = (ROOT / 'Assets/_Project/Data/SkillVisualCatalog.asset').read_text(encoding='utf-8-sig')
    wanted = set(re.findall(r'guid: ([a-f0-9]{32})', catalog))
    sprites = {}
    for meta in (ROOT / 'Assets').rglob('*.png.meta'):
        text = meta.read_text(encoding='utf-8-sig')
        match = re.search(r'^guid: (\w+)', text, re.M)
        if not match or match[1] not in wanted:
            continue
        image = Path(str(meta)[:-5])
        width, height = struct.unpack('>II', image.read_bytes()[16:24])
        url = '../../' + image.relative_to(ROOT).as_posix()
        if re.search(r'^  spriteMode: 1$', text, re.M):
            sprites[(match[1], '21300000')] = dict(image=url, x=0, y=0, width=width, height=height)
        for block in re.split(r'\n    - serializedVersion:', text)[1:]:
            identity = re.search(r'\n      internalID: (-?\d+)', block)
            rect = re.search(r'\n      rect:.*?\n        x: ([\d.]+)\n        y: ([\d.]+)\n        width: ([\d.]+)\n        height: ([\d.]+)', block, re.S)
            if identity and rect:
                x, y, w, h = map(float, rect.groups())
                sprites[(match[1], identity[1])] = dict(image=url, x=x, y=height-y-h, width=w, height=h)
    entries = []
    for block in re.split(r'\n  - Name: ', catalog)[1:]:
        def field(key, default='0'):
            found = re.search(r'^    ' + key + r': (.*)$', block, re.M)
            return found[1].strip() if found else default
        def ids(key):
            found = re.search(r'^    '+key+r':\s*\n((?:    - .*\n)*)', block, re.M)
            return re.findall(r'^    - (.+)$', found[1], re.M) if found else []
        def frames(key):
            found = re.search(r'^    '+key+r':\s*\n((?:    - .*\n)*)', block, re.M)
            refs = re.findall(r'fileID: (-?\d+), guid: (\w+)', found[1]) if found else []
            return [sprites[(guid, identity)] for identity, guid in refs if (guid, identity) in sprites], len(refs)
        clip, count = frames('Frames')
        entry = dict(name=block.splitlines()[0], skills=ids('SkillIds'), statuses=ids('StatusIds'),
                     frames=clip, unresolved=count-len(clip))
        for key in ['Disabled', 'Trigger', 'Placement', 'Playback', 'FramesPerSecond', 'DelaySeconds', 'TravelSeconds',
                    'DurationSeconds', 'Opacity', 'Size', 'SizeMode', 'AlignToDirection', 'StepIndex', 'Iteration',
                    'SpriteAfterimage', 'HideUnitSprite', 'Lightning', 'StraightBeam', 'OverheadLightning']:
            entry[key] = float(field(key))
        entry['special'] = any(entry[k] for k in ['SpriteAfterimage', 'HideUnitSprite', 'Lightning', 'StraightBeam', 'OverheadLightning']) or bool(frames('IntroFrames')[1] or frames('OutroFrames')[1])
        entries.append(entry)
    return entries


def scalar(text, key, default=''):
    match = re.search(r'^  ' + re.escape(key) + r': (.*)$', text, re.M)
    if not match:
        return default
    value = match.group(1).strip()
    return json.loads(value) if value.startswith('"') else value


def main():
    effects = visual_effects()
    library = (ROOT / 'Assets/_Project/Resources/PokemonAnimations.asset').read_text(encoding='utf-8-sig')
    registered = set(re.findall(r'- PokemonId: (\S+)\s+Name: (\S+)', library))
    normalize = lambda value: re.sub(r'[^a-z0-9]', '', value.lower())
    folders = {normalize(p.parent.name): p.parent for p in (ROOT / 'Assets/_Project/Sprites/Pokemons').rglob('AnimData.xml')}
    units, warnings = [], []
    for visual in sorted((CONTENT / 'Visuals').glob('*.asset')):
        text = visual.read_text(encoding='utf-8-sig')
        unit_id = visual.stem
        pokemon_path = CONTENT / 'Pokemon' / (unit_id + '.asset')
        if not pokemon_path.exists():
            continue
        pokemon = pokemon_path.read_text(encoding='utf-8-sig')
        animation_id = scalar(text, 'AnimationId', unit_id)
        folder = folders.get(normalize(animation_id))
        if folder is None:
            raise ValueError('Missing sprite source: ' + animation_id)
        nodes = {n.findtext('Name'): n for n in ET.parse(folder / 'AnimData.xml').findall('./Anims/Anim')}
        clips, missing = [], []
        for name, node in nodes.items():
            resolved, seen = name, set()
            while nodes[resolved].findtext('CopyOf'):
                if resolved in seen:
                    raise ValueError('Animation alias cycle: ' + animation_id + '/' + name)
                seen.add(resolved)
                resolved = nodes[resolved].findtext('CopyOf')
            source = nodes[resolved]
            sheet = folder / (resolved + '-Anim.png')
            if not sheet.exists():
                warnings.append(animation_id + '/' + name + ': missing sheet')
                missing.append(name)
                continue
            width, height = struct.unpack('>II', sheet.read_bytes()[16:24])
            fw, fh = int(source.findtext('FrameWidth')), int(source.findtext('FrameHeight'))
            durations = [int(n.text) for n in source.findall('./Durations/Duration')]
            if not durations or min(durations) <= 0 or width != fw * len(durations) or height % fh:
                raise ValueError('Invalid sheet layout: ' + str(sheet))
            hit = int(source.findtext('HitFrame', '-1'))
            if hit < -1 or hit >= len(durations):
                raise ValueError('Invalid hit frame: ' + animation_id + '/' + name)
            clips.append(dict(name=name, source=resolved, alias=name != resolved,
                              image='../../' + sheet.relative_to(ROOT).as_posix(),
                              width=fw, height=fh, directions=height // fh,
                              durations=durations, hit=hit,
                              registered=(animation_id, name) in registered))
        skill_path = CONTENT / 'Skills' / ('skill-' + unit_id + '.asset')
        skill = skill_path.read_text(encoding='utf-8-sig') if skill_path.exists() else ''
        # Suggestions deliberately use source availability, never an automatic approval.
        preferred = {'snorlax': ['Sleep', 'Charge'], 'cloyster': ['Shoot', 'Attack', 'Charge'],
                     'charizard': ['Shoot', 'Charge'], 'wigglytuff': ['MultiStrike', 'Double', 'Attack'],
                     'diglett': ['Dig', 'Sink', 'Hop', 'Charge'], 'moltres': ['Fly', 'FlapAround', 'Attack']}
        names = {c['name'] for c in clips}
        suggestions = [n for n in preferred.get(unit_id, ['Shoot', 'Strike', 'Attack', 'Charge']) if n in names][:3]
        units.append(dict(id=unit_id, name=scalar(pokemon, 'LocalizedName', unit_id),
                          skill=scalar(skill, 'DisplayName', '미확인'), animationId=animation_id,
                          current=scalar(text, 'Skill', 'Charge'),
                          attack=scalar(text, 'Attack', 'Attack'),
                          currentHit=int(scalar(text, 'SkillHitFrame', '-1')),
                          repeatFrom=int(scalar(text, 'SkillRepeatFromFrame', '-1')),
                          restAnimation=scalar(text, 'RestAnimation', ''),
                          cast=float(scalar(skill, 'CastTime', '0.4')),
                          post=float(scalar(skill, 'PostCastTime', '0.4')),
                          pilot=unit_id in PILOTS, suggestions=suggestions, clips=clips, missing=missing,
                          effects=[e for e in effects if not e['Disabled'] and (any(re.match(r'^skill-'+re.escape(unit_id)+r'(?:-r[123])?$', s) for s in e['skills'])
                                   or any(s.startswith('status-'+unit_id+'-') for s in e['statuses']))]))
    OUT.mkdir(parents=True, exist_ok=True)
    data = dict(units=units, warnings=warnings,
                note='Source sprite preview only. Not a combat simulation; skill phases and ranked overrides require EffectLab verification.')
    (OUT / 'inventory.json').write_text(json.dumps(data, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    template = (Path(__file__).parent / 'animation_review.html').read_text(encoding='utf-8')
    payload = json.dumps(data, ensure_ascii=False).replace('<', '\\u003c')
    (OUT / 'index.html').write_text(template.replace('/*__DATA__*/null', payload), encoding='utf-8')
    tracker = OUT / 'progress.csv'
    if not tracker.exists():
        fields = ['id', '포켓몬', '기술', '우선순위', '상태', '현재모션', '후보_미확정', '선택모션',
                  '핵심프레임_0부터', '정렬이벤트', '유지_반복방침', '적용파일', '로컬검증', '온라인검증', '메모']
        with tracker.open('w', encoding='utf-8-sig', newline='') as handle:
            writer = csv.writer(handle)
            writer.writerow(fields)
            for u in units:
                writer.writerow([u['id'], u['name'], u['skill'], 'P0 대표검수' if u['pilot'] else 'P1',
                                 '미검수', u['current'], '/'.join(u['suggestions']), '', '', '', '', '', '미실행', '미실행', ''])
    print(json.dumps(dict(units=len(units), clips=sum(len(u['clips']) for u in units),
                          pilots=sum(u['pilot'] for u in units), missing_sheets=len(warnings),
                          output=str(OUT), progress='preserved (created only if absent)'), ensure_ascii=False))


if __name__ == '__main__':
    main()
