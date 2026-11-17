"""Generate the song descriptor json the runtime reads.

Reads an exported concert worksheet and writes the four data files the runtime
loads: the routine descriptor, the cast descriptor, the stage formation track and
the camera track.

The stage formation and camera tracks carry coordinates taken from the game, so
those two files are generated rather than committed. The routine and cast
descriptors name assets and carry only configuration, so they are committed.

usage:
    python tools/generate_song_data.py --concert 1004 --sheet path/to/son1004_full_data.json
"""

import argparse
import json
import os
from pathlib import Path

TIMELINE_HZ = 60.0

FORMATION_GROUPS = (
    ('center', 'centerKeys'),
    ('left1', 'left1Keys'),
    ('right1', 'right1Keys'),
    ('left2', 'left2Keys'),
    ('right2', 'right2Keys'),
)


def load_sheet(path, concert):
    """Return the worksheet and data objects for one concert."""
    doc = json.loads(Path(path).read_text())
    ws_prefix = 'cutt/cutt_son%s/son%s_camera::LiveTimelineWorkSheet' % (concert, concert)
    data_prefix = 'cutt/cutt_son%s/data::LiveTimelineData' % concert
    for key in doc:
        if key.startswith(ws_prefix):
            worksheet = doc[key]
            break
    else:
        raise SystemExit('no worksheet found for concert %s in %s' % (concert, path))

    data = {}
    for key in doc:
        if key.startswith(data_prefix):
            data = doc[key]
            break
    return worksheet, data


def write_json(dest, payload, committed=False):
    """Write one descriptor and report where it went."""
    dest.parent.mkdir(parents=True, exist_ok=True)
    dest.write_text(json.dumps(payload, indent=1))
    print('%-9s %8d bytes  %s' % (
        'written' if not committed else 'kept',
        dest.stat().st_size,
        dest))


def formation_payload(worksheet, concert):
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
            curve = entry.get('curve') or {}
            curve_keys = curve.get('m_Curve') or []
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
                          for c in curve_keys],
            })
        groups.append({'name': name, 'slot': len(groups) + 1, 'keys': keys})

    return {
        'timelineHz': TIMELINE_HZ,
        'source': 'son%s LiveTimelineWorkSheet.formationOffsetSet' % concert,
        'groupSlots': slots,
        'groups': groups,
    }


def camera_payload(worksheet, concert):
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

    return {
        'source': 'son%s LiveTimelineWorkSheet.cameraPosKeys+cameraLookAtKeys' % concert,
        'timelineHz': TIMELINE_HZ,
        'pos': track('cameraPosKeys'),
        'look': track('cameraLookAtKeys'),
    }


def motion_sequences(worksheet):
    """Return the per performer motion sequence list."""
    sequences = []
    for sequence in worksheet.get('charaMotSeqList') or []:
        entries = []
        for entry in sequence['keys']['thisList']:
            entries.append({
                'frame': int(entry.get('frame', 0)),
                'motionName': entry.get('motionName'),
                'motionHeadFrame': int(entry.get('motionHeadFrame', 0)),
                'playFrameLength': int(entry.get('playFrameLength', 0)),
                'playSpeed': float(entry.get('playSpeed', 1.0)),
                'useSecondMotion': int(entry.get('UseSecondMotion', 0)),
                'loop': int(entry.get('loop', 0)),
            })
        sequences.append(entries)
    return sequences


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--concert', required=True, help='concert id, for example 1004')
    parser.add_argument('--sheet', required=True, help='exported worksheet json')
    parser.add_argument('--out', default='Assets/DanceLab/Resources/dance',
                        help='descriptor output directory')
    parser.add_argument('--catalog', default='',
                        help='json with the cast roster, see docs/setup.md')
    args = parser.parse_args()

    worksheet, data = load_sheet(args.sheet, args.concert)
    out = Path(args.out)

    write_json(out / ('formation_%s.json' % args.concert),
               formation_payload(worksheet, args.concert))
    write_json(out / ('camera_%s.json' % args.concert),
               camera_payload(worksheet, args.concert))

    sequences = motion_sequences(worksheet)
    print('motion sequences: %d' % len(sequences))
    for index, entries in enumerate(sequences[:6]):
        names = ','.join(str(e['motionName']).rsplit('/', 1)[-1] for e in entries)
        print('  seq %d: %s' % (index, names))

    if args.catalog:
        catalog = json.loads(Path(args.catalog).read_text())
        write_json(out / ('cast_%s.json' % args.concert), catalog)
        write_json(out / ('routine_%s.json' % args.concert),
                   catalog['routineDescriptor'])
    else:
        print('no catalog supplied, cast and routine descriptors left as they are')


if __name__ == '__main__':
    main()
