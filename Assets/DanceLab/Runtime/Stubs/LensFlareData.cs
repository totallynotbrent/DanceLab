using System;
using UnityEngine;

namespace Gallop.RenderPipeline
{
    // typetree-faithful stub for the game's lens flare atlas asset: field
    // names, types and order match the serialized LensFlareData, so the game's
    // flare bundles deserialize without an extraction step.
    public class LensFlareData : ScriptableObject
    {
        // one authored flare cell inside the atlas. the game's own type tree
        // stores the four trailing fields as one-byte values, each padded to
        // a four-byte slot; reading rotate and zoom as ints costs the same
        // bytes and holds the same 0/1 values in every shipped flare asset.
        [Serializable]
        public class Element
        {
            public int ImageIndex;
            public float Position;
            public float Size;
            public Color Color;
            public bool UseLightColor;
            public int Rotate;
            public int Zoom;
            public bool Fade;
        }

        public int TextureLayout;
        public Texture2D Texture;
        public Element[] ElementArray;
        public bool UseFog;
    }
}
