using System;
using System.Collections.Generic;
using System.IO;
using System.Xml.Serialization;
using HoverHere.Native;

namespace HoverHere.HelicopterPack
{
    // ##################################################################################
    // Catalog of the downloadable helicopter packs (HELICOPTER_PACK_SPEC.md, chapter 10): StreamingAssets/Helicopters/catalog.xml in the
    // game repository, written by HelperFiles/HelicopterPack/create_releases.py. Every entry points to the pack zip of a GitHub release.
    // The game reads the built-in copy, the copy cached from the last download and the copy on GitHub; the newest one (attribute updated) wins.
    // ##################################################################################
    [XmlRoot("stru_helicopter_catalog")]
    public class HelicopterPackCatalog
    {
        public const int supported_format_version = 1;
        public const string file_name = "catalog.xml";

        [XmlAttribute("format_version")] public int format_version;
        [XmlAttribute("updated")] public string updated; // UTC, ISO 8601 (yyyy-MM-ddTHH:mm:ssZ): comparable as text

        [XmlElement("helicopter")]
        public List<HelicopterPackCatalogEntry> helicopters = new List<HelicopterPackCatalogEntry>();

        public static HelicopterPackCatalog Parse(string xml)
        {
            HelicopterPackCatalog catalog;
            using (var reader = new StringReader(xml))
            {
                catalog = (HelicopterPackCatalog)new XmlSerializer(typeof(HelicopterPackCatalog)).Deserialize(reader);
            }
            if (catalog.format_version != supported_format_version)
                throw new InvalidDataException("catalog format_version " + catalog.format_version + " is not supported (expected " + supported_format_version + "), please update HoverHere");
            catalog.helicopters.RemoveAll(h => h == null || string.IsNullOrEmpty(h.id));
            return catalog;
        }

        /// <summary>The catalog in this file, null if there is none or it cannot be read (reason in error).</summary>
        public static HelicopterPackCatalog Load(string path, out string error)
        {
            error = null;
            if (!File.Exists(path))
                return null;
            try
            {
                return Parse(File.ReadAllText(path));
            }
            catch (Exception e)
            {
                error = path + ": " + (e.InnerException != null ? e.InnerException.Message : e.Message);
                return null;
            }
        }

        /// <summary>The newer of both catalogs (attribute updated; a on a tie), null if both are null.</summary>
        public static HelicopterPackCatalog Newer(HelicopterPackCatalog a, HelicopterPackCatalog b)
        {
            if (a == null) return b;
            if (b == null) return a;
            return string.CompareOrdinal(b.updated ?? "", a.updated ?? "") > 0 ? b : a;
        }

        public HelicopterPackCatalogEntry Entry(string id)
        {
            return helicopters.Find(h => h.id == id);
        }

        /// <summary>
        /// Compares two version texts part by part ("1.10" &gt; "1.9", "v1.0" == "1.0", "1.0" == "1.0.0"); parts that are no numbers are
        /// compared as text. Empty versions are the oldest.
        /// </summary>
        public static int Compare_Versions(string a, string b)
        {
            string[] Parts(string v)
            {
                v = (v ?? "").Trim();
                if (v.StartsWith("v", StringComparison.OrdinalIgnoreCase))
                    v = v.Substring(1);
                return v.Length == 0 ? new string[0] : v.Split('.', '-', '_', ' ');
            }
            string[] pa = Parts(a), pb = Parts(b);
            for (int i = 0; i < Math.Max(pa.Length, pb.Length); i++)
            {
                string x = i < pa.Length ? pa[i] : "0";
                string y = i < pb.Length ? pb[i] : "0";
                int result = long.TryParse(x, out long nx) && long.TryParse(y, out long ny) ? nx.CompareTo(ny) : string.CompareOrdinal(x, y);
                if (result != 0)
                    return Math.Sign(result);
            }
            return 0;
        }
    }

    public class HelicopterPackCatalogEntry
    {
        public string id;
        public string name;
        public string author;
        public string version;
        public string date;
        public string info;
        public string license;
        public string homepagelink;
        public int format_version;
        public int parameter_schema_version;
        public string min_game_version; // optional
        public string zip_url;
        public long zip_size;
        public string zip_sha256;
        public string preview_url; // optional

        /// <summary>Null if this HoverHere can download and load the pack, else the reason.</summary>
        public string Incompatibility(string game_version)
        {
            if (string.IsNullOrEmpty(zip_url) || zip_size <= 0 || string.IsNullOrEmpty(zip_sha256) || zip_sha256.Length != 64)
                return "the catalog entry has no zip_url, zip_size or zip_sha256";
            if (!zip_url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && !zip_url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !zip_url.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
                return "zip_url " + zip_url + " is no http(s) address";
            if (format_version != HelicopterPackManifest.supported_format_version)
                return "pack format " + format_version + " is not supported (expected " + HelicopterPackManifest.supported_format_version + ")";
            if (parameter_schema_version > ModelParamsMeta.SchemaVersion)
                return "parameter schema " + parameter_schema_version + " is newer than this HoverHere (" + ModelParamsMeta.SchemaVersion + ")";
            if (!string.IsNullOrEmpty(min_game_version) && HelicopterPackCatalog.Compare_Versions(game_version, min_game_version) < 0)
                return "needs HoverHere " + min_game_version + " or newer";
            return null;
        }

        public string Size_Text()
        {
            return (zip_size / 1048576.0).ToString(zip_size < 10 * 1048576 ? "0.0" : "0", System.Globalization.CultureInfo.InvariantCulture) + " MB";
        }
    }
    // ##################################################################################
}
