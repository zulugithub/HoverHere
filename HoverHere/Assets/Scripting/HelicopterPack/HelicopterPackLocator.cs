using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace HoverHere.HelicopterPack
{
    // ##################################################################################
    // Where packs are: built-in packs in StreamingAssets/Helicopters/<id>/, downloaded packs in <persistentDataPath>/Helicopters/<id>/
    // (HELICOPTER_PACK_SPEC.md, chapter 3). If both exist, the one with the newer manifest version wins (the downloaded one on a tie): a pack
    // downloaded once does not hide a newer pack of a later game version. The helicopter selection lists the information and preview of the
    // packs (Enumerate_Packs).
    // ##################################################################################
    public static class HelicopterPackLocator
    {
        public const string folder_name = "Helicopters";

        public static string Built_In_Root => Path.Combine(Application.streamingAssetsPath, folder_name);
        public static string Downloaded_Root => Path.Combine(Application.persistentDataPath, folder_name);
        // downloads, staging and trash folders of the installer and cached catalog previews (same drive as Downloaded_Root: folders are renamed)
        public static string Download_Work_Root => Path.Combine(Application.persistentDataPath, "HelicopterDownloads");

        public static string Manifest_File_Name(string id)
        {
            return id + "_pack.xml";
        }

        public static string Manifest_Path(string pack_folder)
        {
            return Path.Combine(pack_folder, Manifest_File_Name(Path.GetFileName(pack_folder.TrimEnd('/', '\\'))));
        }

        /// <summary>The folder of the pack with this id, null if there is none.</summary>
        public static string Find_Pack_Folder(string id)
        {
            string downloaded = Path.Combine(Downloaded_Root, id);
            string built_in = Path.Combine(Built_In_Root, id);
            bool has_downloaded = File.Exists(Path.Combine(downloaded, Manifest_File_Name(id)));
            bool has_built_in = File.Exists(Path.Combine(built_in, Manifest_File_Name(id)));
            if (has_downloaded && has_built_in)
                return Newer(downloaded, built_in);
            return has_downloaded ? downloaded : has_built_in ? built_in : null;
        }

        /// <summary>Every pack, id -> folder (sorted by id); of a downloaded and a built-in pack with the same id the newer one (Find_Pack_Folder). Folders without a manifest are skipped.</summary>
        public static SortedDictionary<string, string> Enumerate_Packs()
        {
            var packs = new SortedDictionary<string, string>(System.StringComparer.Ordinal);
            foreach (string root in new[] { Built_In_Root, Downloaded_Root })
            {
                if (!Directory.Exists(root))
                    continue;
                foreach (string folder in Directory.GetDirectories(root))
                {
                    if (!File.Exists(Manifest_Path(folder)))
                        continue;
                    string id = Path.GetFileName(folder);
                    packs[id] = packs.TryGetValue(id, out string built_in) ? Newer(folder, built_in) : folder;
                }
            }
            return packs;
        }

        // the downloaded pack, unless the built-in one has a newer manifest version
        static string Newer(string downloaded, string built_in)
        {
            return HelicopterPackCatalog.Compare_Versions(Manifest_Version(built_in), Manifest_Version(downloaded)) > 0 ? built_in : downloaded;
        }

        /// <summary>The &lt;version&gt; of the pack's manifest, "" if it cannot be read (only the beginning of the manifest is read).</summary>
        public static string Manifest_Version(string pack_folder)
        {
            try
            {
                using (var reader = System.Xml.XmlReader.Create(Manifest_Path(pack_folder)))
                {
                    reader.MoveToContent();
                    int depth = reader.Depth;
                    while (reader.Read())
                    {
                        if (reader.NodeType == System.Xml.XmlNodeType.Element && reader.Depth == depth + 1 && reader.Name == "version")
                            return reader.ReadElementContentAsString().Trim();
                    }
                }
            }
            catch (System.Exception) { }
            return "";
        }
    }
    // ##################################################################################
}
