using System.IO;
using UnityEngine;

namespace HoverHere.HelicopterPack
{
    // ##################################################################################
    // Where packs are: built-in packs in StreamingAssets/Helicopters/<id>/, downloaded packs in <persistentDataPath>/Helicopters/<id>/
    // (HELICOPTER_PACK_SPEC.md, chapter 3). A downloaded pack wins over the built-in one (it may be newer).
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
    }
    // ##################################################################################
}
