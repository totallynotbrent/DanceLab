"""Emit native unity .anim yaml for the exported dance clips.

The shipped clip tree matches unity's own AnimationClip serialization field for field,
so the game's keyframes and quaternion tangents can be handed to unity's importer
unchanged and evaluated by unity's hermite path.
"""
import json
import os

_HERE = os.path.dirname(os.path.abspath(__file__))

SRC_JSON = os.environ.get('DANCELAB_CLIPS_OUT', os.path.join(_HERE, 'build', 'clips'))
DST = os.environ.get('DANCELAB_ANIM_OUT', os.path.join(_HERE, 'build', 'anim'))
GUID_BASE = 1000000000000000000


def num(v):
    if v == int(v) and abs(v) < 1e15:
        return '%d' % int(v)
    return repr(round(float(v), 9))


def fv(v):
    s = ('%.9g' % float(v))
    if 'e' not in s and '.' not in s:
        s += '.0'
    return s


def vec3(v):
    return '{x: %s, y: %s, z: %s}' % (fv(v[0]), fv(v[1]), fv(v[2]))


def vec4(v):
    return '{x: %s, y: %s, z: %s, w: %s}' % (fv(v[0]), fv(v[1]), fv(v[2]), fv(v[3]))


def rot_keys(keys):
    out = []
    for k in keys:
        v = k['v']
        it = k['inTan']
        ot = k['outTan']
        iw = k.get('inWeight') or [0.33333334] * 4
        ow = k.get('outWeight') or [0.33333334] * 4
        out.append('      - serializedVersion: 3\n'
                   '        time: %s\n'
                   '        value: %s\n'
                   '        inSlope: %s\n'
                   '        outSlope: %s\n'
                   '        tangentMode: 0\n'
                   '        weightedMode: %d\n'
                   '        inWeight: %s\n'
                   '        outWeight: %s' % (
                       fv(k['t']), vec4(v), vec4(it), vec4(ot),
                       int(k.get('weightedMode') or 0), vec4(iw), vec4(ow)))
    return '\n'.join(out)


def vec_keys(keys):
    out = []
    for k in keys:
        v = k['v']
        it = k['inTan']
        ot = k['outTan']
        out.append('      - serializedVersion: 3\n'
                   '        time: %s\n'
                   '        value: %s\n'
                   '        inSlope: %s\n'
                   '        outSlope: %s\n'
                   '        tangentMode: 0\n'
                   '        weightedMode: 0\n'
                   '        inWeight: {x: 0.33333334, y: 0.33333334, z: 0.33333334}\n'
                   '        outWeight: {x: 0.33333334, y: 0.33333334, z: 0.33333334}' % (
                       fv(k['t']), vec3(v), vec3(it), vec3(ot)))
    return '\n'.join(out)


HEADER = """%%YAML 1.1
%%TAG !u! tag:unity3d.com,2011:
--- !u!74 &%(fid)s
AnimationClip:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_Name: %(name)s
  serializedVersion: 7
  m_Legacy: 1
  m_Compressed: 0
  m_UseHighQualityCurve: 1
  m_RotationCurves:
"""

POSITION_HEADER = """  m_CompressedRotationCurves: []
  m_EulerCurves: []
  m_PositionCurves:
"""

SCALE_HEADER = """  m_ScaleCurves:
"""

TAIL = """  m_FloatCurves: []
  m_PPtrCurves: []
  m_SampleRate: %(fps)g
  m_WrapMode: 0
  m_Bounds:
    m_Center: {x: 0, y: 0, z: 0}
    m_Extent: {x: 0, y: 0, z: 0}
  m_MuscleClipSize: 0
  m_MuscleClip:
    m_ClipBindContract: []
    m_ExtraExposedReferences: []
    m_Events: []
    m_AnimationClipSettings:
      serializedVersion: 2
      m_AdditiveReferencePoseClip: {fileID: 0}
      m_AdditiveReferencePoseTime: 0
      m_StartTime: 0
      m_StopTime: %(stop)g
      m_OrientationOffsetY: 0
      m_Level: 0
      m_CycleOffset: 0
      m_HasAdditiveReferencePose: 0
      m_LoopTime: 0
      m_LoopBlend: 0
      m_LoopBlendOrientation: 0
      m_LoopBlendPositionY: 0
      m_LoopBlendPositionXZ: 0
      m_KeepOriginalOrientation: 0
      m_KeepOriginalPositionY: 1
      m_KeepOriginalPositionXZ: 0
      m_HeightFromFeet: 0
      m_Mirror: 0
  m_HasGenericRootTransform: 0
  m_HasMotionFloatCurves: 0
"""


def emit_track(kind, path, keys):
    if kind == 'quat':
        return ('  - curve:\n'
                '      serializedVersion: 2\n'
                '      m_Curve:\n'
                + rot_keys(keys) + '\n'
                '      m_PreInfinity: 2\n'
                '      m_PostInfinity: 2\n'
                '      m_RotationOrder: 4\n'
                '    path: %s\n' % path)
    return ('  - curve:\n'
            '      serializedVersion: 2\n'
            '      m_Curve:\n'
            + vec_keys(keys) + '\n'
            '      m_PreInfinity: 2\n'
            '      m_PostInfinity: 2\n'
            '      m_RotationOrder: 4\n'
            '    path: %s\n' % path)


def main():
    os.makedirs(DST, exist_ok=True)
    index = json.load(open(os.path.join(SRC_JSON, 'index.json')))

    fid = GUID_BASE
    made = 0
    for name in sorted(index.keys()):
        src = json.load(open(os.path.join(SRC_JSON, index[name]['file'])))
        rots = [t for t in src['tracks'] if t['kind'] == 'quat']
        pos_tracks = [t for t in src['tracks'] if t['kind'] == 'pos']
        scale_tracks = [t for t in src['tracks'] if t['kind'] == 'scale']

        stop = src['duration']
        text = HEADER % {'fid': fid, 'name': src['name']}
        if rots:
            for t in rots:
                text += emit_track('quat', t['path'], t['keys'])
        else:
            text += '  []\n'
        text += POSITION_HEADER
        if pos_tracks:
            for t in pos_tracks:
                text += emit_track('vec3', t['path'], t['keys'])
        else:
            text += '  []\n'
        text += SCALE_HEADER
        if scale_tracks:
            for t in scale_tracks:
                text += emit_track('vec3', t['path'], t['keys'])
        else:
            text += '  []\n'
        text += TAIL % {'fps': src['sample_rate'], 'stop': stop}

        with open(os.path.join(DST, src['name'] + '.anim'), 'w') as fh:
            fh.write(text)
        fid += 1
        made += 1

    print('emitted', made, 'anim files to', DST)


if __name__ == '__main__':
    main()
