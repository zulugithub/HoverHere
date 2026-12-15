// ############################################################################
// Free RC helicopter Simulator
// PlayerPrefs adapter of the physics parameter set: the per user settings of the physics (timescale, V_h, U_max, stiction_factor) are stored
// as floats under "__simulation_<name>", exactly like the C# parameter classes did before.
// ############################################################################

using System.Globalization;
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
                // stored as float: the double of its shortest text (0.3f -> 0.3, not 0.30000001192), like the UI hands edited values over
                // (NativeParameterShadow.ToDouble), so a value is the same after a restart as in the session it was set in
                float stored = PlayerPrefs.GetFloat(key);
                value = double.Parse(stored.ToString("R", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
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
