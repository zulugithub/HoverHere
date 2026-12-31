using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace HoverHere.HelicopterPack
{
    // ##################################################################################
    // Where packs are: built-in packs in StreamingAssets/Helicopters/<id>/, downloaded packs in <persistentDataPath>/Helicopters/<id>/
    // (HELICOPTER_PACK_SPEC.md, chapter 3). A downloaded pack wins over the built-in one (it may be newer). The helicopter selection lists the
    // information and preview of the packs (Enumerate_Packs), the scene model's Resources only for helicopters without a pack.
    // ##################################################################################
    public static class HelicopterPackLocator
    {
        public const string folder_name = "Helicopters";

        public static string Built_In_Root => Path.Combine(Application.streamingAssetsPath, folder_name);
        public static string Downloaded_Root => Path.Combine(Application.persistentDataPath, folder_name);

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
            foreach (string root in new[] { Downloaded_Root, Built_In_Root })
            {
                string folder = Path.Combine(root, id);
                if (File.Exists(Path.Combine(folder, Manifest_File_Name(id))))
                    return folder;
            }
            return null;
        }

        /// <summary>Every pack, id -> folder (sorted by id); a downloaded pack replaces the built-in one with the same id. Folders without a manifest are skipped.</summary>
        public static SortedDictionary<string, string> Enumerate_Packs()
        {
            var packs = new SortedDictionary<string, string>(System.StringComparer.Ordinal);
            foreach (string root in new[] { Built_In_Root, Downloaded_Root })
            {
                if (!Directory.Exists(root))
                    continue;
                foreach (string folder in Directory.GetDirectories(root))
                {
                    if (File.Exists(Manifest_Path(folder)))
                        packs[Path.GetFileName(folder)] = folder;
                }
            }
            return packs;
        }
    }
    // ##################################################################################
}
