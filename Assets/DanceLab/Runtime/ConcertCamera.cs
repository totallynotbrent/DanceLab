using System;
using System.Collections.Generic;
using UnityEngine;

namespace DanceLab.Runtime
{
    /// <summary>
    /// One authored camera key for the concert's own shot.
    /// </summary>
    [Serializable]
    public sealed class ConcertCamKey
    {
        public float frame;
        public float time;
        public float x;
        public float y;
        public float z;
        public int interp;
        public int easing;
    }

    /// <summary>
    /// The concert's authored camera track.
    /// </summary>
    [Serializable]
    public sealed class ConcertCamBlob
    {
        public float timelineHz = 60f;
        public string source;
        public ConcertCamKey[] pos;
        public ConcertCamKey[] look;
    }

    /// <summary>
    /// Reads the concert's own camera track. The concert films its dances from
    /// several angles, so stage left does not always mean the same thing on
    /// screen; following the concert's shot is what keeps a rehearsal matching
    /// the footage a dancer would learn from.
    /// </summary>
    public sealed class ConcertCamera
    {
        private List<ConcertCamKey> pos = new List<ConcertCamKey>();
        private List<ConcertCamKey> look = new List<ConcertCamKey>();

        public bool Loaded { get { return pos.Count > 0 && look.Count > 0; } }

        public void Load(ConcertCamBlob blob)
        {
            pos.Clear();
            look.Clear();
            if (blob == null)
            {
                return;
            }

            if (blob.pos != null)
            {
                pos.AddRange(blob.pos);
                pos.Sort(delegate(ConcertCamKey a, ConcertCamKey b) { return a.time.CompareTo(b.time); });
            }

            if (blob.look != null)
            {
                look.AddRange(blob.look);
                look.Sort(delegate(ConcertCamKey a, ConcertCamKey b) { return a.time.CompareTo(b.time); });
            }
        }

        /// <summary>
        /// Returns the concert's camera place and the point it looks at.
        /// </summary>
        public bool Evaluate(float time, out Vector3 position, out Vector3 target)
        {
            position = Vector3.zero;
            target = Vector3.zero;
            if (!Loaded)
            {
                return false;
            }

            var p = Sample(pos, time);
            var l = Sample(look, time);
            position = p;
            target = l;
            return true;
        }

        /// <summary>
        /// Reads one track at a time, easing between the authored keys.
        /// </summary>
        private static Vector3 Sample(List<ConcertCamKey> keys, float time)
        {
            if (keys.Count == 0)
            {
                return Vector3.zero;
            }

            var current = keys[0];
            for (var i = 0; i < keys.Count; i++)
            {
                if (keys[i].time <= time)
                {
                    current = keys[i];
                }
                else
                {
                    break;
                }
            }

            var index = keys.IndexOf(current);
            var next = index + 1 < keys.Count ? keys[index + 1] : null;
            var here = new Vector3(current.x, current.y, current.z);
            if (next == null)
            {
                return here;
            }

            var span = next.time - current.time;
            var raw = span <= 0f ? 0f : (time - current.time) / span;
            var eased = raw * raw * (3f - 2f * raw);
            var there = new Vector3(next.x, next.y, next.z);
            return Vector3.Lerp(here, there, eased);
        }
    }
}
