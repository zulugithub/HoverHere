using UnityEngine;
using UnityEngine.XR;

namespace HoverHere.HelicopterPack
{
    // ##################################################################################
    // Root of an effect prefab of the game (Resources/HelicopterPack/Effects/<hh_fx>, HELICOPTER_PACK_SPEC.md chapter 5.11). Screen-space
    // effects (heatwave: distortion of the camera's opaque texture) are wrong in stereo, so their renderers are hidden while XR is on, as
    // Helicopter_Main does with the particle systems of the scene models.
    // ##################################################################################
    public class HelicopterPackEffect : MonoBehaviour
    {
        [Tooltip("Hide the renderers below this object while XR is enabled.")]
        public bool hide_in_xr = true;

        private Renderer[] renderers;
        private bool hidden;

        private void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>(true);
        }

        private void LateUpdate()
        {
            bool hide = hide_in_xr && XRSettings.enabled;
            if (hide == hidden)
                return;
            hidden = hide;
            foreach (Renderer effect_renderer in renderers)
            {
                if (effect_renderer != null)
                    effect_renderer.enabled = !hide;
            }
        }
    }
}
