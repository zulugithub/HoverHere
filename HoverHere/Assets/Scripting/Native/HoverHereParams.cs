// ############################################################################
// Free RC helicopter Simulator
// Parameter sets of the C++ physics library hoverhere.dll: the complete physics parameters as one blittable struct (ModelParams.g.cs, generated
// from HoverHerePhysics/schema/parameters.yaml) in the units of the parameter files (deg, rpm, mm, ...).
//
// The library owns everything that is no UI: defaults, reading and writing the XML parameter files, the calculated parameters (gear ratios, motor
// constants, rotor axes, ...) and the check against the bounds of the schema. These functions are stateless; the struct lives in the caller.
//
// Compiles without UnityEngine (C# 9).
// ############################################################################

using System;
using System.Runtime.InteropServices;
using System.Text;

namespace HoverHere.Native
{
    public static class HoverHereParams
    {
        private const int MessageCapacity = 32 * 1024;
        private const int InitialXmlCapacity = 64 * 1024;

        /// <summary>Size of the parameter struct in the library.</summary>
        public static int LibraryStructSize
        {
            get { return (int)NativeMethods.hh_params_struct_size(); }
        }

        /// <summary>Fingerprint of the schema the library was built from.</summary>
        public static string LibrarySchemaFingerprint
        {
            get { return Marshal.PtrToStringAnsi(NativeMethods.hh_params_schema_fingerprint()); }
        }

        /// <summary>
        /// Checks that the generated C# structs and the library come from the same schema (same fingerprint and struct size).
        /// A stale hoverhere.dll would otherwise read the parameters with the wrong layout.
        /// </summary>
        public static void EnsureCompatible()
        {
            if (LibrarySchemaFingerprint != ModelParamsMeta.SchemaFingerprint || LibraryStructSize != Marshal.SizeOf<ModelParams>())
            {
                throw new InvalidOperationException("hoverhere library was built from another parameter schema (" + LibrarySchemaFingerprint + ", " + LibraryStructSize +
                                                    " bytes) than the C# structs (" + ModelParamsMeta.SchemaFingerprint + ", " + Marshal.SizeOf<ModelParams>() +
                                                    " bytes): rebuild hoverhere.dll or run schema/tools/generate_params.py");
            }
        }

        private static uint Size
        {
            get { return (uint)Marshal.SizeOf<ModelParams>(); }
        }

        private static byte[] Utf8(string text)
        {
            return Encoding.UTF8.GetBytes(text + "\0");
        }

        // `length`: the full length of the text the library produced; a text that did not fit into the buffer is marked as truncated
        private static string Text(byte[] buffer, int length)
        {
            int count = Math.Max(0, Math.Min(length, buffer.Length - 1));
            string text = Encoding.UTF8.GetString(buffer, 0, count);
            return length > buffer.Length - 1 ? text + TruncatedNote : text;
        }

        private const string TruncatedNote = "\n... (truncated)";

        /// <summary>The default values of all parameters, calculated parameters filled in.</summary>
        public static ModelParams Defaults()
        {
            ModelParams parameters = default;
            Throw(NativeMethods.hh_params_init_defaults(ref parameters, Size), nameof(NativeMethods.hh_params_init_defaults), null);
            return parameters;
        }

        /// <summary>
        /// Applies a parameter file as an overlay on the values in `parameters` and refreshes the calculated parameters. Returns the warnings
        /// (unknown elements, out of range values; empty when there are none). Throws HoverHereException(Parse) with the diagnostics when the file is
        /// malformed or has a wrong value; `parameters` is unchanged then.
        /// </summary>
        public static string LoadXml(ref ModelParams parameters, string xml, string sourceName, HoverHereXmlKind kind = HoverHereXmlKind.Auto)
        {
            byte[] message = new byte[MessageCapacity];
            HoverHereResult result = NativeMethods.hh_params_load_xml_text(ref parameters, Size, Utf8(xml), Utf8(sourceName ?? "xml"), (int)kind, message,
                                                                            message.Length, out int length);
            string text = Text(message, length);
            Throw(result, nameof(NativeMethods.hh_params_load_xml_text), text);
            return text;
        }

        /// <summary>
        /// The parameters of one document kind (Helicopter, Scenery or Simulation) as XML text. `baseXml`: an existing document of the same kind
        /// (for example the elements the application writes itself): its other elements stay, the physics parameters are inserted or updated.
        /// `reduced`: only the values that differ from the defaults.
        /// </summary>
        public static string ToXml(in ModelParams parameters, HoverHereXmlKind kind, string baseXml = null, bool reduced = false)
        {
            byte[] baseBytes = baseXml == null ? null : Utf8(baseXml);
            uint flags = reduced ? 1u : 0u;
            byte[] buffer = new byte[InitialXmlCapacity];
            HoverHereResult result = NativeMethods.hh_params_to_xml_text(in parameters, Size, (int)kind, baseBytes, flags, buffer, buffer.Length, out int length);
            if (result == HoverHereResult.BufferTooSmall)
            {
                buffer = new byte[length + 1];
                result = NativeMethods.hh_params_to_xml_text(in parameters, Size, (int)kind, baseBytes, flags, buffer, buffer.Length, out length);
            }
            string text = Text(buffer, length);
            Throw(result, nameof(NativeMethods.hh_params_to_xml_text), text);  // on errors the buffer holds the error text
            return text;
        }

        /// <summary>Recomputes the calculated parameters; call after every change of an input parameter.</summary>
        public static void UpdateCalculated(ref ModelParams parameters)
        {
            Throw(NativeMethods.hh_params_update_calculated(ref parameters, Size), nameof(NativeMethods.hh_params_update_calculated), null);
        }

        /// <summary>
        /// Checks the parameters against the bounds of the schema. Out of range values are allowed (and the simulation may fail with them), this
        /// only reports them: the result is the number of violations, `report` lists one per line.
        /// </summary>
        public static int Validate(in ModelParams parameters, out string report)
        {
            byte[] message = new byte[MessageCapacity];
            Throw(NativeMethods.hh_params_validate(in parameters, Size, message, message.Length, out int violations), nameof(NativeMethods.hh_params_validate), null);
            // the library writes a zero terminated text and no length: a missing terminator or a full buffer means the report may be cut
            int end = Array.IndexOf(message, (byte)0);
            report = Text(message, end < 0 || end >= message.Length - 1 ? message.Length : end);
            return violations;
        }

        private static void Throw(HoverHereResult result, string function, string message)
        {
            if (result != HoverHereResult.Ok)
            {
                throw new HoverHereException(result, function, message);
            }
        }
    }
}
