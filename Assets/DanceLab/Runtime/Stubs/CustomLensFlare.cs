using UnityEngine;

namespace Gallop.RenderPipeline
{
    // stage-side flare rig component: owns the authored flare asset and the
    // per-object brightness/fade envelope (serialized order verified against
    // the game's stage prefab typetree).
    public class CustomLensFlare : MonoBehaviour
    {
        public LensFlareData Flare;
        public float Brightness;
        public float FadeSpeed;
        public Color Color;
        public LayerMask IgnoreLayers;
        public bool IsDirectional;
    }
}
