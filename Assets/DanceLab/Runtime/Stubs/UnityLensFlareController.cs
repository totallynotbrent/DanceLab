using UnityEngine;

namespace Gallop.Live
{
    // animation driver paired with CustomLensFlare on every flare object;
    // only _enableAngleDegree is serialized by the game.
    public class UnityLensFlareController : MonoBehaviour
    {
        public float _enableAngleDegree;
    }
}
