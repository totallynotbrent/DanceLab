"""Generate the four song resource files the runtime reads for one concert.

reads the local install data (uv2 live timeline worksheets, the master db, the
song config matrix and the asset index) and writes routine_<id>.json,
cast_<id>.json, formation_<id>.json and camera_<id>.json into the output dir.

usage:
    python tools/generate_song_resources.py --concert 1048 \
        --out /tmp/dl_gen_check

paths can be overridden with the environment variables dancelab_timeline_dir,
dancelab_master_db, dancelab_matrix and dancelab_asset_index.
"""

import argparse
import json
import os
import re
import sqlite3
from pathlib import Path

TIMELINE_HZ = 60.0

FORMATION_GROUPS = (('center', 'centerKeys'), ('left1', 'left1Keys'),
                    ('right1', 'right1Keys'), ('left2', 'left2Keys'),
                    ('right2', 'right2Keys'))

SLOT_GROUP_NAMES = ('center', 'left1', 'right1', 'left2', 'right2')

SLOT_COLORS = ('FF2E88', '2E7BFF', 'FF9ECF', 'FF8A3D', '46FF6E')

# the standing spots the runtime uses before the authored formation track takes over.
FALLBACK_SPOTS = ((0.0, 0.0), (-1.6, 0.0), (1.6, 0.0), (-3.0, 0.0), (3.0, 0.0))

DEFAULT_TIMELINE_DIR = 'UmaViewer2 datapack/timeline'
DEFAULT_MASTER_DB = '<game install>/umamusume_Data/Persistent/master/master.mdb'
DEFAULT_MATRIX = 'umadump out/song_config_matrix.json'
DEFAULT_ASSET_INDEX = 'umadump out/meta_manifest.json'

BODY_PLAIN_RE = re.compile(
    r'^3d/chara/body/bdy(?P<key>[0-9]{4})_(?P<sub>[0-9]{2})/pfb_bdy(?P=key)_(?P=sub)$')

BODY_PARAM_RE = re.compile(
    r'^3d/chara/body/bdy(?P<key>[0-9]{4})_(?P<sub>[0-9]{2})/'
    r'pfb_bdy(?P=key)_(?P=sub)_(?P<packet>[0-9]{2})_(?P<dims>.+)$')


def env_path(name, default):
    """Return an override path from the environment."""
    return os.environ.get(name.upper(), default)


def load_timeline(concert, timeline_dir):
    """Read the live timeline worksheet for one concert."""
    path = Path(timeline_dir) / ('%s.json' % concert)
    if not path.exists():
        raise SystemExit('no timeline worksheet at %s' % path)
    return json.loads(path.read_text()), str(path)


def load_asset_names(asset_index):
    """Return the set of installed asset names."""
    doc = json.loads(Path(asset_index).read_text())
    rows = doc if isinstance(doc, list) else doc.values()
    return set(row['name'] for row in rows
               if isinstance(row, dict) and row.get('name'))


def open_master(master_db):
    """Open the master database read only."""
    return sqlite3.connect('file:%s?mode=ro' % master_db, uri=True)


def formation_payload(worksheet, source):
    """Build the stage track from the worksheet formation offsets."""
    offsets = worksheet['formationOffsetSet']
    groups = []
    slots = {}
    for name, key in FORMATION_GROUPS:
        if key not in offsets:
            print('warning: worksheet has no group %s' % key)
            continue
        slots[name] = len(groups) + 1
        keys = []
        for entry in offsets[key]['thisList']:
            position = entry['Position']
            curve = (entry.get('curve') or {}).get('m_Curve') or []
            keys.append({
                'frame': int(entry['frame']),
                'time': round(int(entry['frame']) / TIMELINE_HZ, 6),
                'x': float(position['x']),
                'y': float(position['y']),
                'z': float(position['z']),
                'rotY': float(entry.get('RotationY', 0)),
                'visible': int(entry.get('visible', 0)),
                'interp': int(entry.get('interpolateType', 0)),
                'easing': int(entry.get('easingType', 0)),
                'curve': [[float(c.get('time', 0)), float(c.get('value', 0))]
                          for c in curve],
            })
        groups.append({'name': name, 'slot': len(groups) + 1, 'keys': keys})
    return {'timelineHz': TIMELINE_HZ, 'source': source,
            'groupSlots': slots, 'groups': groups}


def camera_payload(worksheet, source):
    """Build the camera track from the worksheet camera keys."""

    def track(key):
        out = []
        for entry in worksheet[key]['thisList']:
            position = entry['position']
            out.append({
                'frame': int(entry['frame']),
                'time': round(int(entry['frame']) / TIMELINE_HZ, 6),
                'x': float(position['x']),
                'y': float(position['y']),
                'z': float(position['z']),
                'interp': int(entry.get('interpolateType', 0)),
                'easing': int(entry.get('easingType', 0)),
                # the camera track is blended as a straight lerp, so the curve is not kept
                'curve': [],
            })
        return out

    return {'source': source, 'timelineHz': TIMELINE_HZ,
            'pos': track('cameraPosKeys'), 'look': track('cameraLookAtKeys')}


def canonical_clip(clip, asset_names, concert):
    """Return the installed spelling of a motion clip name.

    the worksheets spell some clips differently from the shipped asset names
    (for example anm_liv_son1048_L versus anm_liv_son1048_l), so the installed
    spelling wins when the folder carries that clip.
    """
    lowered = '3d/motion/live/body/son%s/%s' % (concert, clip.lower())
    if lowered in asset_names:
        return lowered.rsplit('/', 1)[-1]
    return clip


def motion_sequences(worksheet, asset_names, concert):
    """Return every motion sequence as a list of played segments.

    a segment's start is the cumulative sum of the preceding play frame lengths
    in sheet order, counted in frames at the timeline rate of 60hz.
    """
    sequences = []
    for sequence in worksheet.get('charaMotSeqList') or []:
        segments = []
        cursor = 0
        for entry in sequence['keys']['thisList']:
            length = int(entry.get('playFrameLength', 0))
            name = (entry.get('motionName') or '').rsplit('/', 1)[-1]
            segments.append({
                'clip': canonical_clip(name, asset_names, concert),
                'start': cursor,
                'length': length,
                'head': int(entry.get('motionHeadFrame', 0)),
                'speed': float(entry.get('playSpeed', 1.0)),
                'loop': bool(entry.get('loop', 0)),
                'useSecondMotion': bool(entry.get('UseSecondMotion', 0)),
                'hasSecond': bool(entry.get('motionName2')),
                'hasThird': bool(entry.get('motionName3')),
            })
            cursor += length
        sequences.append(segments)
    return sequences


def roster_rows(connection, concert, limit=5):
    """Return the opening performers of a concert, in slot order."""
    rows = connection.execute(
        'SELECT position_id, chara_id, dress_id FROM live_recommend_formation '
        'WHERE music_id = ? ORDER BY position_id LIMIT ?', (concert, limit)).fetchall()
    if not rows:
        raise SystemExit('no live recommendation rows for concert %s' % concert)
    return rows


def dress_row(connection, dress_id):
    """Return the dress row that drives the body naming.

    a character owned dress names its own costume body folder, a shared dress
    names a body type folder that is parameterised on disk.
    """
    rows = connection.execute(
        'SELECT chara_id, body_type, body_type_sub, dress_color_main '
        'FROM dress_data WHERE id = ?',
        (dress_id,)).fetchall()
    if not rows:
        raise SystemExit('unknown dress id %s' % dress_id)
    return rows[0]


def race_dress_row(connection, chara_id):
    """Return the character's own race costume row, or None."""
    rows = connection.execute(
        'SELECT id, chara_id, body_type, body_type_sub, dress_color_main '
        'FROM dress_data WHERE chara_id = ? AND use_race = 1 ORDER BY id',
        (chara_id,)).fetchall()
    return rows[0] if rows else None


def index_body_packs(asset_names):
    """Return the installed body packs grouped by folder.

    the install ships a plain pack for a character owned body folder and a
    parameterised pack whose packet and dimensions vary on disk.
    """
    plain = {}
    packets = {}
    for name in sorted(asset_names):
        match = BODY_PLAIN_RE.match(name)
        if match:
            plain[(match.group('key'), match.group('sub'))] = name
            continue
        match = BODY_PARAM_RE.match(name)
        if match:
            folder = (match.group('key'), match.group('sub'))
            packets.setdefault(folder, []).append(name)
    return plain, packets


def performer_folder(chara_id):
    """Return the body folder key that belongs to a character.

    the numbered body folders count from one thousand, so character 1001 owns
    the folder bdy0001 and character 1013 owns bdy0013.
    """
    return '%04d' % ((chara_id - 1000) % 1000)


def body_pack_candidates(dress_chara, dress_type, dress_sub, chara_id, plain, packets):
    """Return the possible body bundle names for one performer, best first.

    a character owned dress gives the plain pack of the dressed character, a
    shared dress gives the parameterised packs of its body type folder, the
    performer own body folder comes next, and the character folder is the last
    resort.
    """
    candidates = []
    if dress_chara:
        folder = ('%04d' % dress_chara, '%02d' % dress_sub)
        if folder in plain:
            candidates.append(plain[folder])
        candidates.extend(packets.get(folder, []))
    elif dress_type:
        # a shared dress names the body type folder, parameterised on disk
        folder = ('%04d' % dress_type, '%02d' % dress_sub)
        if folder in plain:
            candidates.append(plain[folder])
        candidates.extend(packets.get(folder, []))
    own = (performer_folder(chara_id), '00')
    candidates.extend(packets.get(own, []))
    if own in plain:
        candidates.append(plain[own])
    wide = ('%04d' % chara_id, '00')
    if wide in plain:
        candidates.append(plain[wide])
    candidates.extend(packets.get(wide, []))
    seen = set()
    unique = []
    for candidate in candidates:
        if candidate not in seen:
            seen.add(candidate)
            unique.append(candidate)
    return unique


def resolve_body_bundle(dress_chara, dress_type, dress_sub, chara_id, plain, packets):
    """Return the body bundle that exists in the install for one performer."""
    candidates = body_pack_candidates(dress_chara, dress_type, dress_sub, chara_id, plain, packets)
    if candidates:
        return candidates[0]
    raise SystemExit('cannot resolve a body bundle for character %s: no body pack '
                     'exists for folder %s_00 or %s'
                     % (chara_id, performer_folder(chara_id), '%04d' % chara_id))


def cast_member(segment_list, sequence_index, position_id, chara_id, bundle,
                slot_group, slot, dress_id, colour=None):
    """Build one cast member with its own complete segment list."""
    fallback_x, fallback_z = FALLBACK_SPOTS[slot]
    return {
        'positionId': position_id,
        'charaId': chara_id,
        'bodyBundle': bundle,
        'dressId': dress_id,
        'color': colour or SLOT_COLORS[slot],
        'sequenceIndex': sequence_index,
        'clip': segment_list[0]['clip'],
        'slotGroup': slot_group,
        'fallbackX': fallback_x,
        'fallbackZ': fallback_z,
        'segments': [{
            'clip': segment['clip'],
            'start': segment['start'],
            'length': segment['length'],
            'head': segment['head'],
            'speed': segment['speed'],
            'loop': segment['loop'],
            'useSecondMotion': segment['useSecondMotion'],
        } for segment in segment_list],
    }


def cast_payload(concert, connection, matrix, sequences, plain, packets):
    """Build the cast descriptor with one full segment list per performer."""
    indices = (matrix.get(str(concert)) or {}).get('motionSequenceIndices') or []
    members = []
    total_frames = 0
    for position_id, chara_id, dress_id in roster_rows(connection, concert):
        slot = position_id - 1
        if slot >= len(SLOT_GROUP_NAMES):
            break
        if slot >= len(indices):
            raise SystemExit('no motion sequence for position %s of concert %s'
                             % (position_id, concert))
        sequence_index = int(indices[slot])
        if sequence_index >= len(sequences):
            raise SystemExit('concert %s has no motion sequence %s'
                             % (concert, sequence_index))
        dress_chara, dress_type, dress_sub, dress_colour = dress_row(connection, dress_id)
        # the race costume gives the whole cast one outfit style while keeping
        # each character's own colour, so prefer it when the install carries one
        worn = race_dress_row(connection, chara_id)
        if worn is not None:
            dress_id, dress_chara, dress_type, dress_sub, dress_colour = worn

        bundle = resolve_body_bundle(dress_chara, dress_type, dress_sub, chara_id,
                                     plain, packets)
        segment_list = sequences[sequence_index]
        members.append(cast_member(segment_list, sequence_index, position_id,
                                   chara_id, bundle, SLOT_GROUP_NAMES[slot], slot,
                                   dress_id, dress_colour))
        total_frames = max(total_frames, sum(s['length'] for s in segment_list))
    return {'routine': '%s_1st' % concert, 'timelineHz': TIMELINE_HZ,
            'segmentFrames': total_frames, 'members': members,
            'formationResource': 'formation_%s' % concert}


def routine_payload(concert, sequences):
    """Build the song level routine descriptor from the first motion sequence."""
    return {
        'id': '%s_1st' % concert,
        'timelineHz': TIMELINE_HZ,
        'castResource': 'cast_%s' % concert,
        'segments': [{
            'clip': segment['clip'],
            'start': segment['start'],
            'length': segment['length'],
            'head': segment['head'],
            'speed': segment['speed'],
            'loop': int(segment['loop']),
            'useSecondMotion': int(segment['useSecondMotion']),
            'hasSecond': segment['hasSecond'],
            'hasThird': segment['hasThird'],
        } for segment in sequences[0]],
        'formationResource': 'formation_%s' % concert,
    }


def write_json(dest, payload):
    """Write one descriptor and report where it went."""
    dest.parent.mkdir(parents=True, exist_ok=True)
    dest.write_text(json.dumps(payload, indent=1))
    print('%-9s %8d bytes  %s' % ('written', dest.stat().st_size, dest))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--concert', required=True, help='concert id, for example 1004')
    parser.add_argument('--out', default='Assets/DanceLab/Resources/dance',
                        help='descriptor output directory')
    parser.add_argument('--timeline-dir', default=env_path('DANCELAB_TIMELINE_DIR',
                                                           DEFAULT_TIMELINE_DIR),
                        help='directory holding the live timeline worksheets')
    parser.add_argument('--master-db', default=env_path('DANCELAB_MASTER_DB',
                                                         DEFAULT_MASTER_DB),
                        help='path of the master database')
    parser.add_argument('--matrix', default=env_path('DANCELAB_MATRIX', DEFAULT_MATRIX),
                        help='path of the song config matrix')
    parser.add_argument('--asset-index', default=env_path('DANCELAB_ASSET_INDEX',
                                                          DEFAULT_ASSET_INDEX),
                        help='path of the asset name index')
    args = parser.parse_args()

    concert = str(args.concert)
    worksheet, timeline_path = load_timeline(concert, args.timeline_dir)
    asset_names = load_asset_names(args.asset_index)
    matrix = json.loads(Path(args.matrix).read_text())
    sequences = motion_sequences(worksheet, asset_names, concert)
    connection = open_master(args.master_db)

    source = 'son%s LiveTimelineWorkSheet (%s)' % (concert, timeline_path)
    out = Path(args.out)

    write_json(out / ('formation_%s.json' % concert),
               formation_payload(worksheet, source))
    write_json(out / ('camera_%s.json' % concert),
               camera_payload(worksheet, source))

    plain, packets = index_body_packs(asset_names)
    cast = cast_payload(concert, connection, matrix, sequences, plain, packets)
    write_json(out / ('cast_%s.json' % concert), cast)
    write_json(out / ('routine_%s.json' % concert),
               routine_payload(concert, sequences))

    print('motion sequences: %s' % ','.join(str(len(seq)) for seq in sequences))
    for member in cast['members']:
        clips = ','.join(seg['clip'] for seg in member['segments'])
        print('  pos %d chara %d seq %d segments %d clips %s'
              % (member['positionId'], member['charaId'], member['sequenceIndex'],
                 len(member['segments']), clips))


if __name__ == '__main__':
    main()
