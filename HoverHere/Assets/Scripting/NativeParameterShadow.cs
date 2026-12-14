// ############################################################################
// Free RC helicopter Simulator
// Bridge between the parameter UI (which works with the stru_float / stru_int / ... items of Helicopter_Parameter.cs) and the physics parameters,
// which live in the NativeParameterSet (generated from HoverHerePhysics/schema/parameters.yaml).
//
//   Build(set, par)   one "shadow" stru_* item per physics parameter, filled from the set; the UI draws and edits these items
//   Push(set, prefs)  hands the values the user changed in the shadow items to the set (and the per user settings to the PlayerPrefs)
//
// The pins (show_in_sim: shown in the overlay while flying) of the physics parameters are a list of parameter paths in the Unity only part of the
// files (see ParameterPins): pinned_parameters of the helicopter (tabs helicopter, tuning) and of the scenery (tabs scenery, simulation).
// ############################################################################

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HoverHere.Native;
using Parameter;
using UnityEngine;

public sealed class NativeShadowItem
{
    public ParamMeta meta;
    /// <summary>stru_float, stru_int, stru_bool, stru_list, stru_Vector3 or stru_Vector3_list</summary>
    public stru_hint item;
    /// <summary>The values as shown (float precision, like the UI items), to find out what the user changed</summary>
    public double[] baseline;
    public bool baseline_show_in_sim;
}

public sealed class NativeParameterShadow
{
    private static readonly HashSet<string> NativePaths = BuildPaths();

    public readonly List<NativeShadowItem> Items = new List<NativeShadowItem>();

    private static HashSet<string> BuildPaths()
    {
        HashSet<string> paths = new HashSet<string>();
        foreach (ParamMeta meta in ModelParamsMeta.Leaves)
        {
            paths.Add(meta.Path);
        }
        return paths;
    }

    /// <summary>
    /// Parameters whose element name in the old C# classes (and so in the parameter files) is misspelled; the schema keeps the file name as XmlPath
    /// but names the parameter correctly. old path -> path of the schema.
    /// </summary>
    private static readonly Dictionary<string, string> LegacyAlias = new Dictionary<string, string>
    {
        { "helicopter/gyro/direct_feadtrough_gyroscope", "helicopter/gyro/direct_feedthrough_gyroscope" },
        { "helicopter/flybarless/direct_feadtrough_flybarless", "helicopter/flybarless/direct_feedthrough_flybarless" },
        { "tuning/vortex_ring_state/stength_rising_speed_factor", "tuning/vortex_ring_state/strength_rising_speed_factor" },
    };

    private static string ToNativePath(string legacyPath)
    {
        return LegacyAlias.TryGetValue(legacyPath, out string path) ? path : legacyPath;
    }

    /// <summary>One row of the parameter UI of a tab: a physics parameter (native != null) or a Unity only parameter of the old C# classes.</summary>
    public sealed class LayoutEntry
    {
        /// <summary>group/sub group/.../name: the headlines of the row are the elements between the first and the last one</summary>
        public string path;
        public string name;
        /// <summary>The item the UI shows and edits (a shadow item for a physics parameter, the old C# item otherwise)</summary>
        public stru_hint item;
        public NativeShadowItem native;
    }

    /// <summary>The rows of the tab of this group, in the order of the parameter UI.</summary>
    public readonly Dictionary<string, List<LayoutEntry>> Layouts = new Dictionary<string, List<LayoutEntry>>();

    private static void CollectLegacy(object obj, string path, List<KeyValuePair<string, stru_hint>> list)
    {
        if (obj == null)
        {
            return;
        }
        Type type = obj.GetType();
        foreach (PropertyInfo prop in type.GetProperties())
        {
            if (prop.GetIndexParameters().Length != 0 || prop.Name == "ExtensionData")
            {
                continue;
            }
            object value = prop.GetValue(obj);
            if (value is IList)
            {
                continue;
            }
            string child = path + "/" + prop.Name;
            if (value is stru_hint hint)
            {
                list.Add(new KeyValuePair<string, stru_hint>(child, hint));
            }
            else if (value != null && prop.PropertyType.Assembly == type.Assembly)
            {
                CollectLegacy(value, child, list);
            }
        }
    }

    // ------------------------------------------------------------------------------------------------------------------------------
    // set -> items
    // ------------------------------------------------------------------------------------------------------------------------------
    private static double AsFloat(double value)
    {
        return (float)value;
    }

    /// <summary>The list of pinned paths the pin of this parameter is stored in.</summary>
    private static List<string> PinnedList(Parameter.Parameter par, ParamMeta meta)
    {
        return ParameterPins.IsHelicopterFileGroup(meta.Group) ? par.transmitter_and_helicopter.helicopter.pinned_parameters : par.scenery.pinned_parameters;
    }

    /// <summary>
    /// Rebuilds all items from the current values of the set and the pins of `par`. `set` null (hoverhere.dll cannot be used): only the Unity only
    /// rows of the tabs are built.
    /// </summary>
    public void Build(NativeParameterSet set, Parameter.Parameter par)
    {
        Items.Clear();

        Layouts.Clear();
        Dictionary<string, List<KeyValuePair<string, stru_hint>>> legacyOrder = new Dictionary<string, List<KeyValuePair<string, stru_hint>>>();
        legacyOrder["simulation"] = new List<KeyValuePair<string, stru_hint>>();
        legacyOrder["scenery"] = new List<KeyValuePair<string, stru_hint>>();
        legacyOrder["helicopter"] = new List<KeyValuePair<string, stru_hint>>();
        legacyOrder["tuning"] = new List<KeyValuePair<string, stru_hint>>();
        CollectLegacy(par.simulation, "simulation", legacyOrder["simulation"]);
        CollectLegacy(par.scenery, "scenery", legacyOrder["scenery"]);
        CollectLegacy(par.transmitter_and_helicopter.helicopter, "helicopter", legacyOrder["helicopter"]);

        foreach (ParamMeta meta in set != null ? ModelParamsMeta.Leaves : new ParamMeta[0])
        {
            NativeShadowItem entry = new NativeShadowItem();
            entry.meta = meta;

            int components = set.ComponentCount(meta);
            entry.baseline = new double[components];
            for (int c = 0; c < components; c++)
            {
                entry.baseline[c] = meta.Kind == ParamKind.Real || meta.Kind == ParamKind.Vec3 || meta.Kind == ParamKind.Bank || meta.Kind == ParamKind.PointList
                                        ? AsFloat(set.Get(meta, c))
                                        : set.Get(meta, c);
            }

            stru_hint item;
            switch (meta.Kind)
            {
                case ParamKind.Real:
                    item = new stru_float { val = (float)entry.baseline[0], min = (float)Clamp(meta.Min), max = (float)Clamp(meta.Max) };
                    break;
                case ParamKind.Int:
                    item = new stru_int { val = (int)entry.baseline[0], min = (int)Math.Max(int.MinValue, Clamp(meta.Min)), max = (int)Math.Min(int.MaxValue, Clamp(meta.Max)) };
                    break;
                case ParamKind.Bool:
                    item = new stru_bool { val = entry.baseline[0] != 0.0 };
                    break;
                case ParamKind.Enum:
                    item = new stru_list { val = (int)entry.baseline[0], str = new List<string>(meta.Options) };
                    break;
                case ParamKind.Vec3:
                case ParamKind.Bank:
                    item = new stru_Vector3 { vect3 = new Vector3((float)entry.baseline[0], (float)entry.baseline[1], (float)entry.baseline[2]) };
                    break;
                case ParamKind.PointList:
                {
                    List<Vector3> points = new List<Vector3>(components / 3);
                    for (int i = 0; i + 2 < components; i += 3)
                    {
                        points.Add(new Vector3((float)entry.baseline[i], (float)entry.baseline[i + 1], (float)entry.baseline[i + 2]));
                    }
                    item = new stru_Vector3_list { vect3 = points };
                    break;
                }
                default:
                    continue;
            }
            item.hint = meta.Doc;
            item.comment = string.Empty;
            item.unit = meta.Unit;
            item.calculated = meta.Calculated;
            item.save_under_player_prefs = false;  // the per user settings are stored by Push
            item.show_in_sim = PinnedList(par, meta).Contains(meta.Path);
            entry.item = item;
            entry.baseline_show_in_sim = item.show_in_sim;
            Items.Add(entry);
        }

        foreach (KeyValuePair<string, List<KeyValuePair<string, stru_hint>>> group in legacyOrder)
        {
            Layouts[group.Key] = BuildLayout(group.Key, group.Value);
        }
    }

    /// <summary>
    /// The physics parameters in schema order, the Unity only parameters of the old classes put in behind the parameter that precedes them in the
    /// old class (so that every sub group stays in one piece and the old order of the tab is kept).
    /// </summary>
    // The Unity only rows of a tab come in chunks behind a physics parameter (the physics classes of Helicopter_Parameter.cs that used to anchor them
    // are gone): first row of a chunk -> the physics parameter it follows. The rows after the first one follow their predecessor in the C# class.
    private static readonly Dictionary<string, string> UnityOnlyAnchors = new Dictionary<string, string>
    {
        { "simulation/audio/master_sound_volume", "simulation/physics/timescale" },
        { "simulation/various/refreshRate_VR", "simulation/various/stiction_factor" },
        { "scenery/camera_height", "scenery/gravity" },
        { "scenery/animals/number_of_bird_flocks", "scenery/weather/wind_speed_vertical" },
        { "scenery/xr/canvas_position", "scenery/ground/bump_density_scale" },
        { "helicopter/visual_effects/mainrotor_idle_deformation", "helicopter/collision/collision_force_max" },
        { "helicopter/visual_effects/debug_force_arrow_scale", "helicopter/visual_effects/landing_gear_main_mechanism_tilted_forward" },
    };

    private List<LayoutEntry> BuildLayout(string group, List<KeyValuePair<string, stru_hint>> legacyOrder)
    {
        List<LayoutEntry> rows = new List<LayoutEntry>();
        Dictionary<string, LayoutEntry> byPath = new Dictionary<string, LayoutEntry>();
        foreach (NativeShadowItem native in Items)
        {
            if (native.meta.Group != group)
            {
                continue;
            }
            LayoutEntry row = new LayoutEntry { path = native.meta.Path, name = native.meta.Name, item = native.item, native = native };
            rows.Add(row);
            byPath[row.path] = row;
        }

        LayoutEntry previous = null;
        foreach (KeyValuePair<string, stru_hint> pair in legacyOrder)
        {
            string path = ToNativePath(pair.Key);
            if (NativePaths.Contains(path))
            {
                byPath.TryGetValue(path, out LayoutEntry nativeRow);
                if (nativeRow != null)
                {
                    previous = nativeRow;
                }
                continue;
            }
            if (UnityOnlyAnchors.TryGetValue(pair.Key, out string anchor))
            {
                byPath.TryGetValue(anchor, out previous);
            }
            LayoutEntry row = new LayoutEntry { path = pair.Key, name = pair.Key.Substring(pair.Key.LastIndexOf('/') + 1), item = pair.Value };
            rows.Insert(previous == null ? 0 : rows.IndexOf(previous) + 1, row);
            previous = row;
        }
        return rows;
    }

    private static double Clamp(double value)
    {
        return double.IsNegativeInfinity(value) ? float.MinValue : double.IsPositiveInfinity(value) ? float.MaxValue : value;
    }

    // ------------------------------------------------------------------------------------------------------------------------------
    // items -> set
    // ------------------------------------------------------------------------------------------------------------------------------
    private static double[] Read(NativeShadowItem entry)
    {
        switch (entry.item)
        {
            case stru_float f:
                return new double[] { f.val };
            case stru_int i:
                return new double[] { i.val };
            case stru_bool b:
                return new double[] { b.val ? 1.0 : 0.0 };
            case stru_list l:
                return new double[] { l.val };
            case stru_Vector3 v:
                return new double[] { v.vect3.x, v.vect3.y, v.vect3.z };
            case stru_Vector3_list list:
            {
                double[] values = new double[3 * list.vect3.Count];
                for (int k = 0; k < list.vect3.Count; k++)
                {
                    values[3 * k] = list.vect3[k].x;
                    values[3 * k + 1] = list.vect3[k].y;
                    values[3 * k + 2] = list.vect3[k].z;
                }
                return values;
            }
            default:
                return entry.baseline;
        }
    }

    /// <summary>The value the user typed: a float shown in the UI as 0.1 is the double 0.1, not 0.10000000149.</summary>
    private static double ToDouble(ParamMeta meta, double shown)
    {
        if (meta.Kind == ParamKind.Real || meta.Kind == ParamKind.Vec3 || meta.Kind == ParamKind.Bank || meta.Kind == ParamKind.PointList)
        {
            return double.Parse(((float)shown).ToString("R", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        }
        return shown;
    }

    private static bool Same(double[] a, double[] b)
    {
        if (a.Length != b.Length)
        {
            return false;
        }
        for (int i = 0; i < a.Length; i++)
        {
            if (a[i] != b[i])
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>
    /// Writes what the user changed in the items since Build into the set (and the per user settings into `prefs`) and the pinned flags back to
    /// the pinned_parameters lists of `par`. Returns true if a physics value changed; `point_list_changed` tells that a point list (gear, collision points)
    /// has another content.
    /// </summary>
    public bool Push(NativeParameterSet set, IParameterPrefs prefs, Parameter.Parameter par, out bool point_list_changed)
    {
        bool changed = false;
        point_list_changed = false;
        foreach (NativeShadowItem entry in Items)
        {
            if (entry.item.show_in_sim != entry.baseline_show_in_sim)
            {
                List<string> pins = PinnedList(par, entry.meta);
                if (!entry.item.show_in_sim)
                {
                    pins.Remove(entry.meta.Path);
                }
                else if (!pins.Contains(entry.meta.Path))
                {
                    pins.Add(entry.meta.Path);
                }
                entry.baseline_show_in_sim = entry.item.show_in_sim;
            }

            if (entry.meta.Calculated)
            {
                continue;
            }
            double[] current = Read(entry);
            if (Same(current, entry.baseline))
            {
                continue;
            }

            if (entry.meta.Kind == ParamKind.PointList)
            {
                int count = set.SetPointCount(entry.meta, current.Length / 3);
                point_list_changed = true;
                for (int c = 0; c < 3 * count; c++)
                {
                    set.Set(entry.meta, c, ToDouble(entry.meta, current[c]));
                }
            }
            else
            {
                for (int c = 0; c < current.Length; c++)
                {
                    if (current[c] != entry.baseline[c])
                    {
                        set.Set(entry.meta, c, ToDouble(entry.meta, current[c]));
                    }
                }
            }
            entry.baseline = current;
            changed = true;

            if (entry.meta.PlayerPref)
            {
                set.SavePref(entry.meta, prefs);
            }
        }
        return changed;
    }
}
