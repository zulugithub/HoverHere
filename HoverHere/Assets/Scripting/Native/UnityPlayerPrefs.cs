// ############################################################################
// Free RC helicopter Simulator
// PlayerPrefs adapter of the physics parameter set: the per user settings of the physics (timescale, V_h, U_max, stiction_factor) are stored
// as floats under "__simulation_<name>", exactly like the C# parameter classes did before.
// ############################################################################

using HoverHere.Native;
using UnityEngine;

namespace Helisimulator
{
    public sealed class UnityPlayerPrefs : IParameterPrefs
    {
        public bool TryGet(string key, out double value)
        {
            if (PlayerPrefs.HasKey(key))
            {
                value = PlayerPrefs.GetFloat(key);
                return true;
            }
            value = 0;
            return false;
        }

        public void Set(string key, double value)
        {
            PlayerPrefs.SetFloat(key, (float)value);
        }
    }
}
