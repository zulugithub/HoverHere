using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using HoverHere.Native;

namespace HoverHere.Interop.Check
{
    // usage: HoverHere.Interop.Check <path to hoverhere.dll|libhoverhere.so> [directory with Logo600SE_V3_parameter_file.xml and the mechanics files]
    public static class Program
    {
        private static int failures;

        private static void Check(bool ok, string message)
        {
            if (!ok)
            {
                Console.Error.WriteLine("FAIL: " + message);
                failures++;
            }
        }

        public static int Main(string[] args)
        {
            if (args.Length < 1)
            {
                Console.Error.WriteLine("usage: HoverHere.Interop.Check <hoverhere library> [directory with the Logo600SE_V3 files]");
                return 2;
            }
            string library = Path.GetFullPath(args[0]);
            NativeLibrary.SetDllImportResolver(typeof(HoverHereSim).Assembly, (name, assembly, path) =>
                name == NativeMethods.Library ? NativeLibrary.Load(library) : IntPtr.Zero);

            CheckAbi();
            CheckLayout();
            CheckConversions();
            CheckParameters(args.Length > 1 && Directory.Exists(args[1]) ? args[1] : null);
            if (args.Length > 1 && Directory.Exists(args[1]))
            {
                CheckSimulation(args[1]);
            }
            else
            {
                Console.WriteLine("(no Logo600SE_V3 directory given: simulation part skipped)");
            }

            if (failures == 0)
            {
                Console.WriteLine("C# interop ok");
            }
            return failures == 0 ? 0 : 1;
        }

        private static void CheckAbi()
        {
            Check(NativeMethods.hh_get_abi_version() == HoverHereSim.ExpectedAbiVersion, "ABI version of the library differs from the wrapper");
        }

        // "hh_sim_options" -> NativeSimOptions, the same rule as csharp_name() of tools/gen_layout_table.py
        private static string CSharpName(string cName)
        {
            string name = cName.StartsWith("hh_", StringComparison.Ordinal) ? cName.Substring(3) : cName;
            string result = "Native";
            foreach (string part in name.Split('_'))
            {
                result += char.ToUpperInvariant(part[0]) + part.Substring(1).ToLowerInvariant();
            }
            return result;
        }

        private static void CheckLayout()
        {
            Dictionary<string, ulong> table = new Dictionary<string, ulong>();
            int count = NativeMethods.hh_get_layout_count();
            Check(count > 100, "layout table of the library is too small: " + count);
            for (int i = 0; i < count; i++)
            {
                Check(NativeMethods.hh_get_layout_entry(i, out IntPtr namePointer, out ulong value) == HoverHereResult.Ok, "layout entry " + i);
                table[Marshal.PtrToStringAnsi(namePointer)] = value;
            }

            // every struct of the table has a C# mirror with the same size, and every member the same offset
            HashSet<string> cStructs = new HashSet<string>();
            foreach (string key in table.Keys)
            {
                if (key.StartsWith("sizeof:", StringComparison.Ordinal))
                {
                    cStructs.Add(key.Substring("sizeof:".Length));
                }
            }
            int members = 0;
            foreach (string cStruct in cStructs)
            {
                Type type = typeof(HoverHereSim).Assembly.GetType("HoverHere.Native." + CSharpName(cStruct));
                if (type == null)
                {
                    Check(false, "no C# struct for " + cStruct);
                    continue;
                }
                Check((ulong)Marshal.SizeOf(type) == table["sizeof:" + cStruct], "size of " + type.Name + " is " + Marshal.SizeOf(type) + " but the C struct has " + table["sizeof:" + cStruct]);
                foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    string cMember = field.Name.EndsWith("__raw", StringComparison.Ordinal) ? field.Name.Substring(0, field.Name.Length - 5) : field.Name;
                    string key = "offsetof:" + cStruct + "." + cMember;
                    if (!table.TryGetValue(key, out ulong offset))
                    {
                        Check(false, "the C struct " + cStruct + " has no member " + cMember + " (C# field " + field.Name + ")");
                        continue;
                    }
                    Check((ulong)Marshal.OffsetOf(type, field.Name) == offset, "offset of " + type.Name + "." + field.Name + " is " + Marshal.OffsetOf(type, field.Name) + " but the C member is at " + offset);
                    members++;
                }
                foreach (string key in table.Keys)
                {
                    if (key.StartsWith("offsetof:" + cStruct + ".", StringComparison.Ordinal))
                    {
                        string cMember = key.Substring(("offsetof:" + cStruct + ".").Length);
                        bool found = type.GetField(cMember) != null || type.GetField(cMember + "__raw") != null;
                        Check(found, "the C member " + cStruct + "." + cMember + " is missing in " + type.Name);
                    }
                }
            }
            Console.WriteLine("layout: " + cStructs.Count + " structs, " + members + " members match the C compiler");
        }

        private static void Near(double actual, double expected, double tolerance, string name)
        {
            Check(Math.Abs(actual - expected) <= tolerance, name + ": " + actual + " instead of " + expected);
        }

        // quaternion (w, x, y, z) rotates a vector
        private static void Rotate(double w, double x, double y, double z, double vx, double vy, double vz, out double rx, out double ry, out double rz)
        {
            // v' = v + 2 w (q x v) + 2 q x (q x v)
            double cx = y * vz - z * vy;
            double cy = z * vx - x * vz;
            double cz = x * vy - y * vx;
            double dx = y * cz - z * cy;
            double dy = z * cx - x * cz;
            double dz = x * cy - y * cx;
            rx = vx + 2 * (w * cx + dx);
            ry = vy + 2 * (w * cy + dy);
            rz = vz + 2 * (w * cz + dz);
        }

        private static void CheckConversions()
        {
            // vectors: its own inverse
            HoverHereCoordinates.Vector(1, 2, 3, out double a, out double b, out double c);
            HoverHereCoordinates.Vector(a, b, c, out double d, out double e, out double f);
            Check(a == 1 && b == 2 && c == -3 && d == 1 && e == 2 && f == 3, "vector conversion");

            // rotating a vector and converting the result is the same as converting both and rotating with the converted quaternion
            double angle = 0.7;
            double s = Math.Sin(angle / 2);
            double qw = Math.Cos(angle / 2);
            double qx = s * 0.36;
            double qy = s * 0.48;
            double qz = s * 0.8;
            Rotate(qw, qx, qy, qz, 0.3, -1.2, 2.0, out double rx, out double ry, out double rz);
            HoverHereCoordinates.Vector(rx, ry, rz, out double crx, out double cry, out double crz);
            HoverHereCoordinates.Quaternion(qw, qx, qy, qz, out double cw, out double cqx, out double cqy, out double cqz);
            HoverHereCoordinates.Vector(0.3, -1.2, 2.0, out double cvx, out double cvy, out double cvz);
            Rotate(cw, cqx, cqy, cqz, cvx, cvy, cvz, out double lx, out double ly, out double lz);
            Near(lx, crx, 1e-12, "rotated vector x");
            Near(ly, cry, 1e-12, "rotated vector y");
            Near(lz, crz, 1e-12, "rotated vector z");

            // mesh: the geometric normal of every triangle is the mirrored normal
            float[] vertices = { 0, 0, 0, 1, 0, 0, 0, 0, 1 };
            int[] triangles = { 0, 2, 1 };  // Unity (clockwise seen from above): normal points up
            float[] converted = HoverHereCoordinates.MeshToPhysics(vertices, triangles, out uint[] indices);
            double[] n = Normal(converted, indices);
            Near(n[1], 1.0, 1e-12, "normal of the converted mesh points up");

            // with the normals of the mesh the winding is corrected where it disagrees (a mesh whose triangles are not wound like its normals)
            float[] normals = { 0, 1, 0, 0, 1, 0, 0, 1, 0 };
            int[] wrongWinding = { 0, 1, 2 };  // clockwise seen from below
            HoverHereCoordinates.MeshToPhysics(vertices, wrongWinding, normals, out uint[] fixedIndices);
            double[] fixedNormal = Normal(HoverHereCoordinates.MeshToPhysics(vertices, wrongWinding, normals, out fixedIndices), fixedIndices);
            Near(fixedNormal[1], 1.0, 1e-12, "the normals of the mesh decide the winding");
            Check(converted[8] == -1f && converted[5] == 0f, "z of the vertices is negated");
        }

        private static double[] Normal(float[] v, uint[] i)
        {
            double[] e0 = { v[3 * i[1]] - v[3 * i[0]], v[3 * i[1] + 1] - v[3 * i[0] + 1], v[3 * i[1] + 2] - v[3 * i[0] + 2] };
            double[] e1 = { v[3 * i[2]] - v[3 * i[0]], v[3 * i[2] + 1] - v[3 * i[0] + 1], v[3 * i[2] + 2] - v[3 * i[0] + 2] };
            double[] n = { e0[1] * e1[2] - e0[2] * e1[1], e0[2] * e1[0] - e0[0] * e1[2], e0[0] * e1[1] - e0[1] * e1[0] };
            double length = Math.Sqrt(n[0] * n[0] + n[1] * n[1] + n[2] * n[2]);
            return new[] { n[0] / length, n[1] / length, n[2] / length };
        }

        // ------------------------------------------------------------------------------------------------------------------------------
        // parameter sets
        // ------------------------------------------------------------------------------------------------------------------------------
        private sealed class DictionaryPrefs : IParameterPrefs
        {
            public readonly Dictionary<string, double> Values = new Dictionary<string, double>();

            public bool TryGet(string key, out double value)
            {
                return Values.TryGetValue(key, out value);
            }

            public void Set(string key, double value)
            {
                Values[key] = value;
            }
        }

        // every parameter, component by component (lists with their count)
        private static string FirstDifference(ref ModelParams a, ref ModelParams b)
        {
            foreach (ParamMeta meta in ModelParamsMeta.Leaves)
            {
                int count = ModelParamsAccess.ComponentCount(ref a, meta);
                if (count != ModelParamsAccess.ComponentCount(ref b, meta))
                {
                    return meta.Path + " (count)";
                }
                for (int c = 0; c < count; c++)
                {
                    if (ModelParamsAccess.Get(ref a, meta, c) != ModelParamsAccess.Get(ref b, meta, c))
                    {
                        return meta.Path + "[" + c + "]";
                    }
                }
            }
            return null;
        }

        private static bool Throws(HoverHereResult expected, Action action)
        {
            try
            {
                action();
            }
            catch (HoverHereException exception)
            {
                return exception.Result == expected;
            }
            return false;
        }

        private const string HeliOverlay = "<?xml version=\"1.0\"?><stru_transmitter_and_helicopter><helicopter>" +
                                           "<mass_total><val>3.9</val></mass_total>" +
                                           "<accumulator><cell_count><val>12</val></cell_count></accumulator>" +
                                           "<governor><target_rpm><vect3><x>1500</x><y>1900</y><z>2300</z></vect3></target_rpm></governor>" +
                                           "<collision><positions_left><vect3><Vector3><x>0.25</x><y>-0.3</y><z>0.1</z></Vector3>" +
                                           "<Vector3><x>-0.1</x><y>-0.3</y><z>0.1</z></Vector3></vect3></positions_left></collision>" +
                                           "</helicopter></stru_transmitter_and_helicopter>";

        private static void CheckParameters(string directory)
        {
            HoverHereParams.EnsureCompatible();
            Check(HoverHereParams.LibraryStructSize == Marshal.SizeOf<ModelParams>(), "struct size of the library");

            // defaults, with the calculated parameters filled in
            ModelParams defaults = HoverHereParams.Defaults();
            Near(defaults.helicopter.mass_total, 3.6, 1e-12, "default mass");
            Near(defaults.helicopter.accumulator.voltage, defaults.helicopter.accumulator.voltage_per_cell * defaults.helicopter.accumulator.cell_count, 1e-12, "calculated voltage");

            // overlay: only what the file contains changes, the calculated parameters follow
            ModelParams p = defaults;
            string warnings = HoverHereParams.LoadXml(ref p, HeliOverlay, "overlay.xml");
            Check(warnings.Length == 0, "no warnings for the overlay: " + warnings);
            Near(p.helicopter.mass_total, 3.9, 0, "overlay mass");
            Check(p.helicopter.accumulator.cell_count == 12, "overlay cells");
            Near(p.helicopter.governor.target_rpm[1], 1900, 0, "overlay target rpm bank 2");
            Near(p.helicopter.mainrotor.R, defaults.helicopter.mainrotor.R, 0, "untouched value");
            Near(p.helicopter.accumulator.voltage, 12 * p.helicopter.accumulator.voltage_per_cell, 1e-12, "calculated voltage follows the cell count");
            Check(p.helicopter.collision.positions_left.count == 2 && p.helicopter.collision.positions_left[1].x == -0.1, "point list");

            // a malformed value is an error and leaves the struct alone; out of range values only warn
            ModelParams untouched = p;
            Check(Throws(HoverHereResult.Parse, () => { ModelParams q = untouched; HoverHereParams.LoadXml(ref q, "<stru_transmitter_and_helicopter><helicopter><mass_total><val>x</val></mass_total></helicopter></stru_transmitter_and_helicopter>", "bad.xml"); }),
                  "a malformed value throws HoverHereException(Parse)");
            ModelParams copy = p;
            try { HoverHereParams.LoadXml(ref copy, "<stru_scenery><gravity><val>x</val></gravity></stru_scenery>", "bad.xml"); } catch (HoverHereException) { }
            Check(FirstDifference(ref copy, ref p) == null, "a failed load leaves the parameters unchanged");
            ModelParams warned = defaults;
            string rangeWarning = HoverHereParams.LoadXml(ref warned, "<stru_scenery><gravity><val>99</val></gravity></stru_scenery>", "range.xml", HoverHereXmlKind.Scenery);
            Check(rangeWarning.Contains("gravity") && warned.scenery.gravity == 99, "out of range value: warning and the value is taken (" + rangeWarning + ")");
            Check(HoverHereParams.Validate(in warned, out string report) == 1 && report.Contains("gravity"), "validation reports the value: " + report);
            Check(HoverHereParams.Validate(in defaults, out report) == 0 && report.Length == 0, "defaults are in range");

            // typed access by metadata
            ModelParams t = defaults;
            ParamMeta mass = ModelParamsAccess.Find("helicopter/mass_total");
            ModelParamsAccess.Set(ref t, mass, 0, 5.5);
            Near(t.helicopter.mass_total, 5.5, 0, "Set real");
            Near(ModelParamsAccess.GetReal(ref t, "helicopter/mass_total"), 5.5, 0, "GetReal");
            ParamMeta cells = ModelParamsAccess.Find("helicopter/accumulator/cell_count");
            ModelParamsAccess.Set(ref t, cells, 0, 7.6);
            Check(t.helicopter.accumulator.cell_count == 8, "integers are rounded");
            ParamMeta bank = ModelParamsAccess.Find("helicopter/governor/target_rpm");
            ModelParamsAccess.Set(ref t, bank, 2, 2222);
            Near(t.helicopter.governor.target_rpm.bank3, 2222, 0, "Set bank component");
            ParamMeta flag = ModelParamsAccess.Find("helicopter/gyro/direct_feedthrough_gyroscope");
            ModelParamsAccess.Set(ref t, flag, 0, 1);
            Check(t.helicopter.gyro.direct_feedthrough_gyroscope == 1 && ModelParamsAccess.Get(ref t, flag) == 1, "Set bool");
            ParamMeta type = ModelParamsAccess.Find("helicopter/collision/positions_left_type");
            Check(type.Kind == ParamKind.Enum && type.Options.Length == 2 && type.Options[1] == "Gear", "enum options");
            ParamMeta points = ModelParamsAccess.Find("helicopter/collision/positions_usual");
            Check(ModelParamsAccess.ComponentCount(ref t, points) == 0, "an empty list has no components");
            Check(ModelParamsAccess.SetPointCount(ref t, points, 3) == 3 && ModelParamsAccess.ComponentCount(ref t, points) == 9, "point count");
            ModelParamsAccess.Set(ref t, points, 7, -0.5);
            Check(t.helicopter.collision.positions_usual[2].y == -0.5, "Set a point component");
            Check(ModelParamsAccess.SetPointCount(ref t, points, 99) == points.Capacity, "the point count is clamped to the capacity");
            bool outOfRange = false;
            try { ModelParamsAccess.Get(ref t, mass, 1); } catch (ArgumentOutOfRangeException) { outOfRange = true; }
            Check(outOfRange, "a scalar has one component");

            // written XML reads back exactly: full, reduced, and merged into a document with the application's own elements
            foreach (HoverHereXmlKind kind in new[] { HoverHereXmlKind.Helicopter, HoverHereXmlKind.Scenery, HoverHereXmlKind.Simulation })
            {
                string xml = HoverHereParams.ToXml(in t, kind);
                ModelParams back = defaults;
                Check(HoverHereParams.LoadXml(ref back, xml, "written.xml", kind).Length == 0, "written " + kind + " document loads without warnings");
                foreach (ParamMeta meta in ModelParamsMeta.Leaves)
                {
                    if ((int)meta.Document != (int)kind || meta.Calculated)
                    {
                        continue;
                    }
                    for (int c = 0; c < ModelParamsAccess.ComponentCount(ref t, meta); c++)
                    {
                        Check(ModelParamsAccess.Get(ref back, meta, c) == ModelParamsAccess.Get(ref t, meta, c), kind + " round trip of " + meta.Path + "[" + c + "]");
                    }
                }
            }
            string reduced = HoverHereParams.ToXml(in t, HoverHereXmlKind.Helicopter, null, true);
            Check(reduced.Contains("<mass_total>") && !reduced.Contains("<Kp>") && reduced.Length < 3000, "reduced document (" + reduced.Length + " characters)");
            string unityXml = "<?xml version=\"1.0\"?><stru_transmitter_and_helicopter><transmitter><countdown_minutes><val>7</val></countdown_minutes></transmitter>" +
                              "<helicopter><name>Test</name></helicopter></stru_transmitter_and_helicopter>";
            string merged = HoverHereParams.ToXml(in t, HoverHereXmlKind.Helicopter, unityXml);
            Check(merged.Contains("<countdown_minutes>") && merged.Contains("<name>Test</name>") && merged.Contains("<mass_total>"), "merged document keeps the application's elements");
            ModelParams fromMerged = defaults;
            Check(HoverHereParams.LoadXml(ref fromMerged, merged, "merged.xml").Length == 0, "the application's elements raise no warning");
            Check(Throws(HoverHereResult.Parse, () => HoverHereParams.ToXml(in t, HoverHereXmlKind.Helicopter, "<stru_scenery/>")), "a base document of the wrong kind is refused");
            ModelParams bad = t;
            bad.helicopter.mass_total = double.NaN;
            Check(Throws(HoverHereResult.Model, () => HoverHereParams.ToXml(in bad, HoverHereXmlKind.Helicopter)), "a value that is not finite is refused");

            CheckParameterSet();
            if (directory != null)
            {
                CheckParametersInSimulation(directory);
            }
        }

        private static void CheckParameterSet()
        {
            NativeParameterSet set = new NativeParameterSet();
            Check(NativeParameterSet.Groups.Count == 4 && NativeParameterSet.Groups[0] == "simulation" && NativeParameterSet.Groups[2] == "helicopter",
                  "groups: " + string.Join(",", NativeParameterSet.Groups));
            int total = 0;
            foreach (string group in NativeParameterSet.Groups)
            {
                total += set.Items(group).Count;
            }
            Check(total == ModelParamsMeta.Leaves.Length, "the groups cover all parameters");
            Check(set.Items("nonexistent").Count == 0, "unknown group is empty");

            int revision = set.Revision;
            ParamMeta cells = ModelParamsAccess.Find("helicopter/accumulator/cell_count");
            ParamMeta voltage = ModelParamsAccess.Find("helicopter/accumulator/voltage");
            double voltagePerCell = set.Values.helicopter.accumulator.voltage_per_cell;
            set.Set(cells, 0, 10);
            Check(set.Revision > revision, "a change increments the revision");
            Near(set.Get(voltage), 10 * voltagePerCell, 1e-12, "the calculated voltage is refreshed by the edit");
            bool refused = false;
            try { set.Set(voltage, 0, 1); } catch (InvalidOperationException) { refused = true; }
            Check(refused, "a calculated parameter cannot be edited");

            Check(set.Validate(out string report) == 0, "defaults validate: " + report);
            set.Set(ModelParamsAccess.Find("helicopter/mass_total"), 0, 1000);
            Check(set.Validate(out report) == 1 && report.Contains("mass_total"), "an out of range edit is reported: " + report);

            // per user settings
            DictionaryPrefs prefs = new DictionaryPrefs();
            ParamMeta timescale = ModelParamsAccess.Find("simulation/physics/timescale");
            set.Set(timescale, 0, 2.5);
            set.SavePref(timescale, prefs);
            set.SavePref(ModelParamsAccess.Find("helicopter/mass_total"), prefs);  // not a player pref: ignored
            Check(prefs.Values.Count == 1 && prefs.Values["__simulation_timescale"] == 2.5, "player pref key: " + string.Join(",", prefs.Values.Keys));
            NativeParameterSet other = new NativeParameterSet();
            other.LoadText("<stru_simulation><physics><timescale><val>1.5</val></timescale></physics></stru_simulation>", "sim.xml", HoverHereXmlKind.Simulation);
            Near(other.Get(timescale), 1.5, 0, "file value");
            other.LoadPrefs(prefs);
            Near(other.Get(timescale), 2.5, 0, "the user's stored value wins over the file");

            // reset
            other.ResetToDefaults();
            Near(other.Get(timescale), 1.0, 0, "reset to defaults");

            // a document is loaded over the defaults: the elements missing in the second file get the default, not the value of the first file
            NativeParameterSet loader = new NativeParameterSet();
            ParamMeta mass = ModelParamsAccess.Find("helicopter/mass_total");
            ParamMeta gravity = ModelParamsAccess.Find("scenery/gravity");
            double defaultMass = loader.Get(mass);
            loader.LoadTextOverDefaults("<stru_transmitter_and_helicopter><helicopter><mass_total><val>5.5</val></mass_total><accumulator><cell_count><val>10</val></cell_count></accumulator></helicopter></stru_transmitter_and_helicopter>", "a.xml", HoverHereXmlKind.Helicopter);
            loader.LoadTextOverDefaults("<stru_scenery><gravity><val>9.5</val></gravity></stru_scenery>", "scenery.xml", HoverHereXmlKind.Scenery);
            Near(loader.Get(mass), 5.5, 0, "document value");
            Near(loader.Get(gravity), 9.5, 0, "scenery value");
            loader.LoadTextOverDefaults("<stru_transmitter_and_helicopter><helicopter><accumulator><cell_count><val>8</val></cell_count></accumulator></helicopter></stru_transmitter_and_helicopter>", "b.xml", HoverHereXmlKind.Helicopter);
            Near(loader.Get(mass), defaultMass, 0, "a value missing in the second file is back at the default");
            Near(loader.Get(gravity), 9.5, 0, "loading a helicopter does not touch the scenery");
            loader.Set(timescale, 0, 3.0);
            loader.LoadTextOverDefaults("<stru_scenery/>", "empty.xml", HoverHereXmlKind.Scenery);
            Near(loader.Get(timescale), 3.0, 0, "per user settings of another document stay");
            Check(Throws(HoverHereResult.Parse, () => loader.LoadTextOverDefaults("<stru_scenery><gravity><val>x</val></gravity></stru_scenery>", "bad.xml", HoverHereXmlKind.Scenery)), "a malformed file is refused");
            Near(loader.Get(gravity), new NativeParameterSet().Get(gravity), 0, "after the empty scenery file and a refused one the scenery is at the default");
        }

        private static unsafe void CheckParametersInSimulation(string directory)
        {
            string heliPath = Path.Combine(directory, "Logo600SE_V3_parameter_file.xml");
            string mainMechanics = Path.Combine(directory, "Logo600SE_V3_mainrotor_mechanics.xml");
            string tailMechanics = Path.Combine(directory, "Logo600SE_V3_tailrotor_mechanics.xml");
            if (!File.Exists(heliPath) || !File.Exists(mainMechanics) || !File.Exists(tailMechanics))
            {
                Console.WriteLine("(Logo600SE_V3 files not found: parameter part of the simulation skipped)");
                return;
            }

            // the library's view of the file (hh_sim_load_xml) and the struct filled by the parameter API are the same values
            NativeParameterSet set = new NativeParameterSet();
            string warnings = set.LoadFile(heliPath, HoverHereXmlKind.Helicopter);
            Check(warnings.Length == 0, "the shipped file loads without warnings: " + warnings);
            using (HoverHereSim viaFile = new HoverHereSim())
            using (HoverHereSim viaStruct = new HoverHereSim())
            {
                viaFile.LoadXml(heliPath, HoverHereXmlKind.Helicopter);
                ModelParams fileView = viaFile.GetParameters();
                string difference = FirstDifference(ref fileView, ref set.Values);
                Check(difference == null, "struct filled by the parameter API equals the parameters of hh_sim_load_xml (" + difference + ")");

                // both routes give the same flight, bit for bit
                foreach (HoverHereSim sim in new[] { viaFile, viaStruct })
                {
                    sim.LoadXml(mainMechanics, HoverHereXmlKind.MainrotorMechanics);
                    sim.LoadXml(tailMechanics, HoverHereXmlKind.TailrotorMechanics);
                }
                viaStruct.SetParameters(in set.Values);
                NativeResetParams reset = HoverHereSim.DefaultResetParams();
                reset.position_O[1] = 0.5;
                viaFile.Reset(reset);
                viaStruct.Reset(reset);
                NativeSimInputs inputs = HoverHereSim.DefaultInputs();
                inputs.collective = 0.1;
                NativeSimOutputs a = HoverHereSim.NewOutputs();
                NativeSimOutputs b = HoverHereSim.NewOutputs();
                for (int i = 0; i < 60; i++)
                {
                    viaFile.StepFixed(ref inputs, ref a);
                    viaStruct.StepFixed(ref inputs, ref b);
                }
                Check(a.position_O[1] == b.position_O[1] && a.mainrotor_speed == b.mainrotor_speed && a.motor_speed == b.motor_speed, "the same flight from the file and from the struct");

                // live tuning from the parameter set: heavier helicopter, nothing is reset
                set.Set(ModelParamsAccess.Find("helicopter/mass_total"), 0, set.Values.helicopter.mass_total + 0.3);
                Check(set.ApplyLive(viaStruct, out string message), "live tuning is accepted: " + message);
                ulong before = b.step_count;
                for (int i = 0; i < 60; i++)
                {
                    viaStruct.StepFixed(ref inputs, ref b);
                    viaFile.StepFixed(ref inputs, ref a);
                }
                Check(b.step_count == before + 60 && a.position_O[1] != b.position_O[1], "the new mass acts on the running simulation");

                // a change of the rotor system (single or tandem rotor, main rotor exists, BEMT) needs a new model: reported, not applied
                // (the tail rotor, in contrast, can be removed while the simulation runs)
                set.Set(ModelParamsAccess.Find("helicopter/tailrotor/rotor_exists"), 0, 0);
                Check(set.ApplyLive(viaStruct, out message), "removing the tail rotor is a live change (" + message + ")");
                set.Set(ModelParamsAccess.Find("helicopter/tailrotor/rotor_exists"), 0, 1);
                set.Set(ModelParamsAccess.Find("helicopter/rotor_systems_configuration"), 0, 1);
                Check(!set.ApplyLive(viaStruct, out message), "a tandem rotor needs a reset (" + message + ")");
                set.Set(ModelParamsAccess.Find("helicopter/rotor_systems_configuration"), 0, 0);
                set.ApplyLive(viaStruct, out message);
                viaStruct.Reset(reset);
                viaStruct.StepFixed(ref inputs, ref b);
                Check((b.flags & (uint)HoverHereFlags.Diverged) == 0 && b.step_count == 1, "after the reset the model runs again");
            }
        }

        private static unsafe void CheckSimulation(string directory)
        {
            string heli = Path.Combine(directory, "Logo600SE_V3_parameter_file.xml");
            if (!File.Exists(heli))
            {
                Console.WriteLine("(" + heli + " not found: simulation part skipped)");
                return;
            }
            using (HoverHereSim sim = new HoverHereSim())
            {
                sim.LoadXml(heli, HoverHereXmlKind.Helicopter);
                sim.LoadXml(Path.Combine(directory, "Logo600SE_V3_mainrotor_mechanics.xml"), HoverHereXmlKind.MainrotorMechanics);
                sim.LoadXml(Path.Combine(directory, "Logo600SE_V3_tailrotor_mechanics.xml"));  // auto detected

                // a bad file is reported, not thrown away silently
                bool threw = false;
                try { sim.LoadXml(Path.Combine(directory, "does_not_exist.xml")); }
                catch (HoverHereException exception) { threw = exception.Result == HoverHereResult.Io; }
                Check(threw, "loading a missing file throws HoverHereException(Io)");

                NativeSimOptions options = HoverHereSim.DefaultOptions();
                options.rotor_model = (int)HoverHereRotorModel.Classic;
                sim.SetOptions(options);

                // ground plane in Unity coordinates (clockwise seen from above in the left handed system)
                float[] quad = { -50, 0, -50, 50, 0, -50, 50, 0, 50, -50, 0, 50 };
                int[] unityTriangles = { 0, 3, 2, 0, 2, 1 };  // clockwise seen from above: the visible side points up
                float[] converted = HoverHereCoordinates.MeshToPhysics(quad, unityTriangles, out uint[] indices);
                sim.SetGroundMesh(converted, indices);

                NativeResetParams reset = HoverHereSim.DefaultResetParams();
                reset.position_O[1] = 0.25;
                sim.Reset(reset);

                NativeSimInputs inputs = HoverHereSim.DefaultInputs();
                inputs.collective = -0.5;
                NativeSimOutputs outputs = HoverHereSim.NewOutputs();
                int steps = sim.Step(0.1005, ref inputs, ref outputs);
                Check(steps == 100, "0.1005 s are 100 steps of 1 ms, got " + steps);
                Check(outputs.step_count == 100, "step_count " + outputs.step_count);
                Check(!double.IsNaN(outputs.position_O[1]) && outputs.position_O[1] > 0 && outputs.position_O[1] < 1, "height after 0.1 s: " + outputs.position_O[1]);
                Check(outputs.mainrotor_speed != 0, "main rotor turns");
                Check((outputs.flags & (uint)HoverHereFlags.Diverged) == 0, "no divergence");
                Check(outputs.contact_count > 0 && outputs.contact_count <= NativeConstants.HH_MAX_CONTACTS, "contact count " + outputs.contact_count);
                NativeContact contact = outputs.Get_contacts(0);
                Check(contact.type >= 0 && contact.type <= 7, "contact type " + contact.type);
                Check((outputs.flags & (uint)HoverHereFlags.MainrotorBemt) == 0, "classic rotor model selected");

                // the BEMT telemetry exists for the BEMT model only
                NativeBemtTelemetry telemetry = default;
                Check(!sim.TryGetBemtTelemetry(ref telemetry), "no BEMT telemetry for the classic rotor");
                options.rotor_model = (int)HoverHereRotorModel.Bemt;
                sim.SetOptions(options);
                sim.Reset(reset);
                sim.StepFixed(ref inputs, ref outputs);
                Check(sim.TryGetBemtTelemetry(ref telemetry), "BEMT telemetry");
                Check(telemetry.valid == 1 && telemetry.radius[NativeConstants.HH_BEMT_ELEMENTS - 1] > telemetry.radius[0], "BEMT grid radii");
                Check((outputs.flags & (uint)HoverHereFlags.MechanicsMainrotor) != 0 && outputs.mainrotor_mechanics.valid == 1, "mechanics visuals");

                // debug data of the BEMT grid and of the rotors for the debug display of Unity
                double hubDistance = Math.Sqrt(Math.Pow(telemetry.position_O[0] - outputs.mainrotor_debug.position_O[0], 2) +
                                               Math.Pow(telemetry.position_O[1] - outputs.mainrotor_debug.position_O[1], 2) +
                                               Math.Pow(telemetry.position_O[2] - outputs.mainrotor_debug.position_O[2], 2));
                Near(hubDistance, telemetry.radius[0], 1e-3, "BEMT element 0 lies on its radius around the hub");
                Check(outputs.mainrotor_debug.power_profile != 0 || outputs.mainrotor_speed != 0, "rotor debug values");

                // live tuning: new parameters for the running simulation, nothing is reset
                ulong stepsBefore = outputs.step_count;
                sim.LoadXml(heli, HoverHereXmlKind.Helicopter);
                sim.UpdateParameters();
                sim.StepFixed(ref inputs, ref outputs);
                Check(outputs.step_count == stepsBefore + 1, "UpdateParameters keeps the simulation running (step count " + outputs.step_count + ")");
                Check(!double.IsNaN(outputs.mainrotor_speed) && (outputs.flags & (uint)HoverHereFlags.Diverged) == 0, "no divergence after UpdateParameters");

                // steps without the output copy, the state is read afterwards
                int quiet = sim.StepNoOutputs(0.0025, ref inputs);
                Check(quiet == 2, "StepNoOutputs: 2.5 ms are two steps, got " + quiet);
                sim.GetOutputs(ref outputs);
                Check(outputs.step_count == stepsBefore + 3, "state after StepNoOutputs (step count " + outputs.step_count + ")");

                // physics thread: lock free hand over of inputs and outputs
                sim.Reset(reset);
                sim.PostInputs(ref inputs);
                sim.StartThread();
                NativeSimOutputs live = HoverHereSim.NewOutputs();
                bool got = false;
                for (int i = 0; i < 300 && !got; i++)
                {
                    got = sim.TryReadOutputs(ref live) && live.step_count > 5;
                    System.Threading.Thread.Sleep(10);
                }
                sim.StopThread();
                Check(got, "the physics thread publishes states");
            }
        }
    }
}
