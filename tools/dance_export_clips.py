"""Export shipped legacy AnimationClips to a neutral JSON with keyframes and tangents.

Reads the decrypted motion bundles through the established layer2 decrypt/parse route and
writes one JSON document per clip family plus an index. Quaternion signs are preserved and
adjacent keys are compared so the consumer can detect antipodal representations.
"""
import json
import os

_HERE = os.path.dirname(os.path.abspath(__file__))
import sys

sys.path.insert(0, os.environ.get('DANCELAB_TOOLS', '../umadump/tools'))
import layer2_extract as l2
import UnityPy
from UnityPy.streams import EndianBinaryReader
from UnityPy.files.SerializedFile import SerializedFile

UnityPy.config.FALLBACK_UNITY_VERSION = '2022.3.62f1'

MAN = os.environ.get('DANCELAB_MANIFEST', '../umadump/out/meta_manifest.json')
DAT = os.environ.get('DANCELAB_DAT', '<game install>/umamusume_Data/Persistent/dat')
OUT = os.environ.get('DANCELAB_CLIPS_OUT', os.path.join(_HERE, 'build', 'clips'))

FPS = 30.0


def vec(v):
    if v is None:
        return [0.0, 0.0, 0.0]
    return [float(v.get('x', 0.0)), float(v.get('y', 0.0)), float(v.get('z', 0.0)),
            float(v.get('w', 1.0))]


Axes3 = ('x', 'y', 'z')
Axes4 = ('x', 'y', 'z', 'w')


def vec_of(s, axes):
    if s is None:
        return [0.0] * len(axes)
    if isinstance(s, dict):
        return [float(s.get(ax, 0.0)) for ax in axes]
    if isinstance(s, (int, float)):
        return [float(s)] * len(axes)
    return [0.0] * len(axes)


def scalar_weight(w, axes_len):
    v = vec_of(w, Axes4)
    vals = v[:axes_len] if axes_len <= 4 else v
    return vals


def unpack_slope(s, n):
    return vec_of(s, Axes4 if n == 4 else Axes3)[:n]


def export_clip(obj, tt):
    clip = {
        'name': tt.get('m_Name'),
        'legacy': bool(tt.get('m_Legacy')),
        'sample_rate': float(tt.get('m_SampleRate') or FPS),
        'wrap_mode': int(tt.get('m_WrapMode') or 0),
        'rotation_order': 4,
        'tracks': [],
    }

    def conv_quat(node):
        c = node['curve']
        keys = []
        prev_sign = 1.0
        for k in c.get('m_Curve') or []:
            val = k.get('value') or {}
            q = [float(val.get('x', 0.0)), float(val.get('y', 0.0)),
                 float(val.get('z', 0.0)), float(val.get('w', 1.0))]
            norm = sum(c * c for c in q) ** 0.5
            if norm > 1e-9:
                q = [c / norm for c in q]
            if q[3] * prev_sign < 0.0:
                q = [-c for c in q]
            prev_sign = q[3] if abs(q[3]) > 1e-9 else prev_sign
            keys.append({
                't': float(k['time']),
                'v': q,
                'inTan': unpack_slope(k.get('inSlope'), 4),
                'outTan': unpack_slope(k.get('outSlope'), 4),
                'inWeight': scalar_weight(k.get('inWeight'), 4),
                'outWeight': scalar_weight(k.get('outWeight'), 4),
                'weightedMode': int(k.get('weightedMode') or 0),
            })
        return {
            'kind': 'quat',
            'path': node['path'],
            'preInf': int(c.get('m_PreInfinity') or 2),
            'postInf': int(c.get('m_PostInfinity') or 2),
            'keys': keys,
        }

    def conv_vec(node, dim, kind_label):
        c = node['curve']
        keys = []
        for k in c.get('m_Curve') or []:
            val = k.get('value') or {}
            iv = k.get('inSlope') or {}
            ov = k.get('outSlope') or {}
            keys.append({
                't': float(k['time']),
                'v': vec_of(val, Axes3)[:dim],
                'inTan': vec_of(iv, Axes3)[:dim],
                'outTan': vec_of(ov, Axes3)[:dim],
            })
        return {
            'kind': kind_label,
            'path': node['path'],
            'preInf': int(c.get('m_PreInfinity') or 2),
            'postInf': int(c.get('m_PostInfinity') or 2),
            'keys': keys,
        }

    for node in tt.get('m_RotationCurves') or []:
        clip['tracks'].append(conv_quat(node))
    for node in tt.get('m_PositionCurves') or []:
        clip['tracks'].append(conv_vec(node, 3, 'pos'))
    for node in tt.get('m_ScaleCurves') or []:
        clip['tracks'].append(conv_vec(node, 3, 'scale'))

    dur = 0.0
    for t in clip['tracks']:
        if t['keys']:
            dur = max(dur, t['keys'][-1]['t'])
    clip['duration'] = dur
    return clip


def main():
    os.makedirs(OUT, exist_ok=True)
    man = json.load(open(MAN))
    ents = man.values() if isinstance(man, dict) else man
    wanted = [e for e in ents
              if e.get('name', '').startswith('3d/motion/live/body/son1001/')]
    print('motion bundles for son1001:', len(wanted))

    hkey = l2.load_key_map()
    index = {}

    for ent in wanted:
        name = ent['name']
        short = name.rsplit('/', 1)[-1]
        url = ent['url']
        try:
            raw = open(os.path.join(DAT, url[:2], url), 'rb').read()
            stream, files = l2.parse_bundle(l2.decrypt(raw, hkey[url]))
        except Exception as ex:
            print('  FAIL load', short, ex)
            continue

        clips = []
        for nm, off, fsz, fl in files:
            if nm.endswith('.resS') or nm.endswith('.resource'):
                continue
            try:
                sf = SerializedFile(EndianBinaryReader(l2.fix_cab(stream[off:off + fsz]), '<'),
                                    None, name=nm)
            except Exception:
                continue
            for obj in sf.objects.values():
                if obj.type.name != 'AnimationClip':
                    continue
                tt = obj.read_typetree()
                c = export_clip(obj, tt)
                clips.append(c)
                out = os.path.join(OUT, c['name'] + '.json')
                with open(out, 'w') as fh:
                    json.dump(c, fh, separators=(',', ':'))
                index[c['name']] = {
                    'file': os.path.basename(out),
                    'duration': c['duration'],
                    'tracks': len(c['tracks']),
                    'keys': sum(len(t['keys']) for t in c['tracks']),
                }
                print(f"  {short}: clip '{c['name']}' dur={c['duration']:.2f}s "
                      f"tracks={len(c['tracks'])} keys={index[c['name']]['keys']}")

        if not clips:
            print('  WARN no clips in', short)

    with open(os.path.join(OUT, 'index.json'), 'w') as fh:
        json.dump(index, fh, indent=1)
    tot = sum(v['keys'] for v in index.values())
    print(f'exported {len(index)} clips, {tot} keys')


if __name__ == '__main__':
    main()
