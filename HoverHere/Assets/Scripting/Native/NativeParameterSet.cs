// ############################################################################
// Free RC helicopter Simulator
// The editable physics parameters of the application: one ModelParams struct (user units) plus the operations a parameter UI needs. It replaces
// the hand written parameter classes of Helicopter_Parameter.cs for everything that is physics; the schema (HoverHerePhysics/schema) is the only
// definition of these parameters.
//
//   set.LoadText(xml)                 overlay of a helicopter / scenery / simulation file (reduced files are fine)
//   set.Items("helicopter")           the metadata of the parameters of a tab, in schema order (unit, documentation, bounds, options, ...)
//   set.Set(meta, component, value)   edit one value; calculated parameters are refreshed by the library
//   set.ApplyLive(sim)                hand the values to the running simulation (no reset)
//   set.ToXml(kind, unityXml)         file text: the physics parameters merged into the XML the application wrote for its own parameters
//
// Compiles without UnityEngine (C# 9). Not thread safe: use it from the main thread, the physics runs in the library.
// ############################################################################

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace HoverHere.Native
{
    /// <summary>Per user settings (Unity: PlayerPrefs). Kept out of the parameter files, see ParamMeta.PlayerPref.</summary>
    public interface IParameterPrefs
    {
        bool TryGet(string key, out double value);

        void Set(string key, double value);
    }

    public sealed class NativeParameterSet
    {
        /// <summary>The groups (tabs of the parameter UI) of the physics parameters, in schema order.</summary>
        public static readonly IReadOnlyList<string> Groups = BuildGroups();

        private static readonly Dictionary<string, List<ParamMeta>> ItemsByGroup = BuildItems();

        private ModelParams values;

        public NativeParameterSet()
        {
            values = HoverHereParams.Defaults();
        }

        /// <summary>The current values. Edit through Set; direct writes bypass Revision and the calculated parameters.</summary>
        public ref ModelParams Values
        {
            get { return ref values; }
        }

        /// <summary>Incremented by every change, so a UI or the physics bridge can tell that the values have to be handed over again.</summary>
        public int Revision { get; private set; }

        private static IReadOnlyList<string> BuildGroups()
        {
            List<string> groups = new List<string>();
            foreach (ParamMeta meta in ModelParamsMeta.Leaves)
            {
                if (!groups.Contains(meta.Group))
                {
                    groups.Add(meta.Group);
                }
            }
            return groups;
        }

        private static Dictionary<string, List<ParamMeta>> BuildItems()
        {
            Dictionary<string, List<ParamMeta>> items = new Dictionary<string, List<ParamMeta>>();
            foreach (ParamMeta meta in ModelParamsMeta.Leaves)
            {
                if (!items.TryGetValue(meta.Group, out List<ParamMeta> list))
                {
                    list = new List<ParamMeta>();
                    items.Add(meta.Group, list);
                }
                list.Add(meta);
            }
            return items;
        }

        /// <summary>The parameters of one group in schema order (the order of the sections in the parameter files).</summary>
        public IReadOnlyList<ParamMeta> Items(string group)
        {
            return ItemsByGroup.TryGetValue(group, out List<ParamMeta> list) ? list : new List<ParamMeta>();
        }

        // ------------------------------------------------------------------------------------------------------------------------------
        // files
        // ------------------------------------------------------------------------------------------------------------------------------
        public void ResetToDefaults()
        {
            values = HoverHereParams.Defaults();
            Revision++;
        }

        /// <summary>Overlay of a parameter file on the current values. Returns the warnings; throws HoverHereException on malformed files (values unchanged).</summary>
        public string LoadText(string xml, string sourceName, HoverHereXmlKind kind = HoverHereXmlKind.Auto)
        {
            string warnings = HoverHereParams.LoadXml(ref values, xml, sourceName, kind);
            Revision++;
            return warnings;
        }

        public string LoadFile(string path, HoverHereXmlKind kind = HoverHereXmlKind.Auto)
        {
            return LoadText(File.ReadAllText(path, Encoding.UTF8), path, kind);
        }

        /// <summary>
        /// Loads a Helicopter / Scenery / Simulation document the way the application always did: the parameters of that document start from the
        /// defaults (elements missing in the file get their default, not the value of the previously loaded file) and the file is applied on top.
        /// Parameters of the other documents and the per user settings (PlayerPref) are not touched. Returns the warnings; throws
        /// HoverHereException(Parse) for a malformed file (values unchanged).
        /// </summary>
        public string LoadTextOverDefaults(string xml, string sourceName, HoverHereXmlKind kind)
        {
            CheckDocumentKind(kind);
            ModelParams fresh = HoverHereParams.Defaults();
            string warnings = HoverHereParams.LoadXml(ref fresh, xml, sourceName, kind);  // throws before anything is changed
            ReplaceDocument(ref fresh, kind);
            return warnings;
        }

        /// <summary>
        /// The parameters of one Helicopter / Scenery / Simulation document get their defaults (e.g. after a file of that document was rejected).
        /// Parameters of the other documents and the per user settings (PlayerPref) are not touched.
        /// </summary>
        public void ResetDocumentToDefaults(HoverHereXmlKind kind)
        {
            CheckDocumentKind(kind);
            ModelParams fresh = HoverHereParams.Defaults();
            ReplaceDocument(ref fresh, kind);
        }

        private static void CheckDocumentKind(HoverHereXmlKind kind)
        {
            if (kind != HoverHereXmlKind.Helicopter && kind != HoverHereXmlKind.Scenery && kind != HoverHereXmlKind.Simulation)
            {
                throw new ArgumentException("only Helicopter, Scenery and Simulation documents hold ModelParams", nameof(kind));
            }
        }

        // copies the parameters of document `kind` (not the calculated and PlayerPref ones) from `fresh` into the values
        private void ReplaceDocument(ref ModelParams fresh, HoverHereXmlKind kind)
        {
            foreach (ParamMeta meta in ModelParamsMeta.Leaves)
            {
                if ((int)meta.Document != (int)kind || meta.Calculated || meta.PlayerPref)
                {
                    continue;
                }
                if (meta.Kind == ParamKind.PointList)
                {
                    ModelParamsAccess.SetPointCount(ref values, meta, ModelParamsAccess.GetPointCount(ref fresh, meta));
                }
                int components = ModelParamsAccess.ComponentCount(ref fresh, meta);
                for (int c = 0; c < components; c++)
                {
                    ModelParamsAccess.Set(ref values, meta, c, ModelParamsAccess.Get(ref fresh, meta, c));
                }
            }
            HoverHereParams.UpdateCalculated(ref values);
            Revision++;
        }

        public string LoadFileOverDefaults(string path, HoverHereXmlKind kind)
        {
            return LoadTextOverDefaults(File.ReadAllText(path, Encoding.UTF8), path, kind);
        }

        /// <summary>See HoverHereParams.ToXml.</summary>
        public string ToXml(HoverHereXmlKind kind, string baseXml = null, bool reduced = false)
        {
            return HoverHereParams.ToXml(in values, kind, baseXml, reduced);
        }

        public void SaveFile(string path, HoverHereXmlKind kind, string baseXml = null, bool reduced = false)
        {
            File.WriteAllText(path, ToXml(kind, baseXml, reduced), new UTF8Encoding(false));
        }

        // ------------------------------------------------------------------------------------------------------------------------------
        // editing
        // ------------------------------------------------------------------------------------------------------------------------------
        public double Get(ParamMeta meta, int component = 0)
        {
            return ModelParamsAccess.Get(ref values, meta, component);
        }

        public int ComponentCount(ParamMeta meta)
        {
            return ModelParamsAccess.ComponentCount(ref values, meta);
        }

        /// <summary>Changes one value (see ModelParamsAccess for the components) and refreshes the calculated parameters. Calculated parameters cannot be edited.</summary>
        public void Set(ParamMeta meta, int component, double value)
        {
            if (meta.Calculated)
            {
                throw new InvalidOperationException(meta.Path + " is calculated from other parameters");
            }
            ModelParamsAccess.Set(ref values, meta, component, value);
            HoverHereParams.UpdateCalculated(ref values);
            Revision++;
        }

        /// <summary>Resizes a point list parameter (clamped to its capacity) and returns the new count.</summary>
        public int SetPointCount(ParamMeta meta, int count)
        {
            int stored = ModelParamsAccess.SetPointCount(ref values, meta, count);
            Revision++;
            return stored;
        }

        /// <summary>Number of values outside the bounds of the schema; `report` lists them. Such values are allowed and only reported.</summary>
        public int Validate(out string report)
        {
            return HoverHereParams.Validate(in values, out report);
        }

        // ------------------------------------------------------------------------------------------------------------------------------
        // per user settings
        // ------------------------------------------------------------------------------------------------------------------------------
        private static string PrefKey(ParamMeta meta, int component)
        {
            string suffix = meta.Kind == ParamKind.Vec3 || meta.Kind == ParamKind.Bank ? "_" + "xyz"[component] : string.Empty;
            return "__simulation_" + meta.Name + suffix;
        }

        /// <summary>Overwrites the values of the parameters flagged PlayerPref with the ones the user stored.</summary>
        public void LoadPrefs(IParameterPrefs prefs)
        {
            foreach (ParamMeta meta in ModelParamsMeta.Leaves)
            {
                if (!meta.PlayerPref || meta.Calculated || meta.Kind == ParamKind.PointList)
                {
                    continue;
                }
                for (int c = 0; c < ComponentCount(meta); c++)
                {
                    if (prefs.TryGet(PrefKey(meta, c), out double stored))
                    {
                        ModelParamsAccess.Set(ref values, meta, c, stored);
                    }
                }
            }
            HoverHereParams.UpdateCalculated(ref values);
            Revision++;
        }

        /// <summary>Stores the current value of a PlayerPref parameter (call after the user changed it).</summary>
        public void SavePref(ParamMeta meta, IParameterPrefs prefs)
        {
            if (!meta.PlayerPref || meta.Kind == ParamKind.PointList)
            {
                return;
            }
            for (int c = 0; c < ComponentCount(meta); c++)
            {
                prefs.Set(PrefKey(meta, c), Get(meta, c));
            }
        }

        // ------------------------------------------------------------------------------------------------------------------------------
        // simulation
        // ------------------------------------------------------------------------------------------------------------------------------
        /// <summary>
        /// Hands the values to the RUNNING simulation: nothing is reset. Returns false (with the reason in `message`) when the change needs a new
        /// model (rotor system changed: tandem, BEMT, rotor exists), which the caller does with HoverHereSim.Reset. Throws on invalid parameters.
        /// </summary>
        public bool ApplyLive(HoverHereSim sim, out string message)
        {
            sim.SetParameters(in values);
            try
            {
                sim.UpdateParameters();
                message = sim.Message;
                return true;
            }
            catch (HoverHereException e) when (e.Result == HoverHereResult.InvalidState)
            {
                message = e.Message;
                return false;
            }
        }
    }
}
