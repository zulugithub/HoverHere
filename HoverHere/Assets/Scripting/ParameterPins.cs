// ############################################################################
// Free RC helicopter Simulator
// Pins ("show in sim": the parameter is also shown in the overlay while flying) of the physics parameters.
//
// The pins live in a list of parameter paths ("helicopter/mass_total", "tuning/...", "scenery/gravity", "simulation/physics/timescale") in the Unity
// only part of the files:  <helicopter><pinned_parameters><string>helicopter/mass_total</string>...  (helicopter file, stru_helicopter) and
// <pinned_parameters>...  (scenery file, stru_scenery). The tabs helicopter + tuning belong to the helicopter file, scenery + simulation to the
// scenery file (there is no simulation file). The element is always written, also when the list is empty.
//
// Files of older versions have one <show_in_sim> flag next to each parameter element instead. Such a file is migrated once on load: only when it has
// no pinned_parameters element (the native writer keeps the old flags of a file, so after the first save they must not be read again).
// The flags are mapped to the parameters through ParamMeta.XmlPath (the element names of the files, which keep the old misspellings), not through
// the names of the old C# classes.
// ############################################################################

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml.Linq;
using HoverHere.Native;

public static class ParameterPins
{
    public const string ElementName = "pinned_parameters";

    // the tabs (groups of the schema) whose pins are stored in the helicopter file; all other pins go to the scenery file
    public static bool IsHelicopterFileGroup(string group)
    {
        return group == "helicopter" || group == "tuning";
    }

    private static bool BelongsToFile(ParamMeta meta, HoverHereXmlKind kind)
    {
        return IsHelicopterFileGroup(meta.Group) == (kind == HoverHereXmlKind.Helicopter);
    }

    /// <summary>
    /// The pinned parameters of a helicopter or scenery file (text). Files with a pinned_parameters element: its content (unknown paths are dropped).
    /// Files without: the old show_in_sim flags (`migrated` is true). Never null.
    /// </summary>
    public static List<string> Read(string xml, HoverHereXmlKind kind, out bool migrated)
    {
        migrated = false;
        List<string> pins = new List<string>();
        if (kind != HoverHereXmlKind.Helicopter && kind != HoverHereXmlKind.Scenery)
        {
            return pins;
        }

        XElement root = XDocument.Parse(xml).Root;
        if (root == null)
        {
            return pins;
        }

        XElement container = kind == HoverHereXmlKind.Helicopter ? ChildElement(ChildElement(root, "helicopter"), ElementName) : ChildElement(root, ElementName);
        if (container != null)
        {
            HashSet<string> known = KnownPaths(kind);
            foreach (XElement entry in container.Elements())
            {
                string path = entry.Value.Trim();
                if (known.Contains(path) && !pins.Contains(path))
                {
                    pins.Add(path);
                }
            }
            return pins;
        }

        // old file: show_in_sim flags -> XmlPath of the parameter -> its path
        migrated = true;
        HashSet<string> flagged = new HashSet<string>();
        foreach (XElement flag in root.Descendants("show_in_sim"))
        {
            if (!string.Equals(flag.Value.Trim(), "true", StringComparison.OrdinalIgnoreCase) || flag.Parent == null || flag.Parent == root)
            {
                continue;
            }
            StringBuilder path = new StringBuilder();
            for (XElement element = flag.Parent; element != null && element != root; element = element.Parent)
            {
                path.Insert(0, path.Length == 0 ? element.Name.LocalName : element.Name.LocalName + "/");
            }
            flagged.Add(path.ToString());
        }
        if (flagged.Count > 0)
        {
            foreach (ParamMeta meta in ModelParamsMeta.Leaves)
            {
                if (BelongsToFile(meta, kind) && flagged.Contains(meta.XmlPath))
                {
                    pins.Add(meta.Path);
                }
            }
        }
        return pins;
    }

    /// <summary>The pins of a parameter file on disk (empty and an error in the console if the file cannot be read).</summary>
    public static List<string> ReadFile(string path, HoverHereXmlKind kind)
    {
        try
        {
            return Read(File.ReadAllText(path, Encoding.UTF8), kind, out bool migrated);
        }
        catch (Exception e)
        {
            UnityEngine.Debug.LogError("Pinned parameters of " + path + " not read: " + e.Message);
            return new List<string>();
        }
    }

    private static XElement ChildElement(XElement parent, string name)
    {
        return parent == null ? null : parent.Element(name);
    }

    private static readonly Dictionary<HoverHereXmlKind, HashSet<string>> KnownByKind = new Dictionary<HoverHereXmlKind, HashSet<string>>();

    private static HashSet<string> KnownPaths(HoverHereXmlKind kind)
    {
        if (!KnownByKind.TryGetValue(kind, out HashSet<string> known))
        {
            known = new HashSet<string>();
            foreach (ParamMeta meta in ModelParamsMeta.Leaves)
            {
                if (BelongsToFile(meta, kind))
                {
                    known.Add(meta.Path);
                }
            }
            KnownByKind[kind] = known;
        }
        return known;
    }
}
