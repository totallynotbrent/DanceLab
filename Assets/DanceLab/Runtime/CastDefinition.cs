using System;

namespace DanceLab.Runtime
{
    /// <summary>One performer of a live routine, as the game describes it.</summary>
    [Serializable]
    public class CastMemberDef
    {
        public int positionId;
        public int charaId;
        public string bodyBundle;

        /// <summary>The concert dress the game chose for this performer.</summary>
        public int dressId;
        public string color;
        public int sequenceIndex;
        public string clip;
        public string slotGroup;

        /// <summary>Where this performer stands before the concert's own track takes over.</summary>
        public float fallbackX;

        /// <summary>How far back this performer stands before the concert's own track takes over.</summary>
        public float fallbackZ;

        /// <summary>
        /// The scheduled segments this performer dances. A concert can switch a
        /// performer's motion clip many times, so every member carries its own list.
        /// </summary>
        public MotionSegment[] segments = new MotionSegment[0];
    }

    /// <summary>The cast of a live routine, recovered from the local install.</summary>
    [Serializable]
    public class CastBlob
    {
        public string routine;
        public float timelineHz = 60f;
        public int segmentFrames;
        public string formationResource;
        public CastMemberDef[] members = new CastMemberDef[0];
    }
}
