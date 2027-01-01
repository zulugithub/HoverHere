using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;

namespace HoverHere.HelicopterPack
{
    // ##################################################################################
    // Installs a downloaded pack zip (HELICOPTER_PACK_SPEC.md, chapter 10) into <persistentDataPath>/Helicopters/<id>/: checks size and SHA-256,
    // unpacks into a staging folder (entries that would leave it are refused), checks the manifest and then swaps the folders.
    // Pure file work without Unity API: Verify and Extract may run on a worker thread.
    // ##################################################################################
    public static class HelicopterPackInstaller
    {
        const long max_unpacked_bytes = 8L * 1024 * 1024 * 1024;
        const int max_entries = 20000;

        /// <summary>Null if the file has this size and SHA-256 (hex), else the reason.</summary>
        public static string Verify(string zip_path, long size, string sha256)
        {
            var info = new FileInfo(zip_path);
            if (!info.Exists)
                return "the download is missing";
            if (info.Length != size)
                return "the download has " + info.Length + " bytes instead of " + size;
            string actual;
            using (FileStream stream = File.OpenRead(zip_path))
            using (SHA256 hash = SHA256.Create())
            {
                actual = BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
            }
            if (!string.Equals(actual, sha256.Trim(), StringComparison.OrdinalIgnoreCase))
                return "the SHA-256 of the download does not match the catalog";
            return null;
        }

        /// <summary>
        /// Unpacks the zip into staging_folder (deleted first) and returns the pack folder: staging_folder/&lt;id&gt; (the layout written by
        /// create_releases.py) or staging_folder itself if the manifest is at the top of the zip. Throws if an entry would leave the folder,
        /// the zip is too big or the pack is not usable.
        /// </summary>
        public static string Extract(string zip_path, string id, string staging_folder)
        {
            if (Directory.Exists(staging_folder))
                Directory.Delete(staging_folder, true);
            Directory.CreateDirectory(staging_folder);
            string root = Path.GetFullPath(staging_folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;

            using (ZipArchive archive = ZipFile.OpenRead(zip_path))
            {
                if (archive.Entries.Count > max_entries)
                    throw new InvalidDataException("the zip has " + archive.Entries.Count + " entries");
                long total = 0;
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    total += entry.Length;
                    if (total > max_unpacked_bytes)
                        throw new InvalidDataException("the zip unpacks to more than " + (max_unpacked_bytes >> 30) + " GB");
                    string target = Path.GetFullPath(Path.Combine(root, entry.FullName));
                    if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("the zip entry " + entry.FullName + " leaves the pack folder");
                }
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    string target = Path.GetFullPath(Path.Combine(root, entry.FullName));
                    if (entry.FullName.EndsWith("/") || entry.FullName.EndsWith("\\"))
                    {
                        Directory.CreateDirectory(target);
                        continue;
                    }
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    entry.ExtractToFile(target, false);
                }
            }

            string pack_folder = Path.Combine(staging_folder, id);
            if (!File.Exists(Path.Combine(pack_folder, HelicopterPackLocator.Manifest_File_Name(id))))
                pack_folder = staging_folder;
            Check_Pack(pack_folder, id);
            return pack_folder;
        }

        /// <summary>Throws if the folder holds no usable pack of this id (manifest readable and supported, model present).</summary>
        public static void Check_Pack(string pack_folder, string id)
        {
            string manifest_path = Path.Combine(pack_folder, HelicopterPackLocator.Manifest_File_Name(id));
            if (!File.Exists(manifest_path))
                throw new InvalidDataException("the zip has no " + HelicopterPackLocator.Manifest_File_Name(id));
            HelicopterPackManifest manifest = HelicopterPackManifest.Load(manifest_path);
            if (manifest.id != id)
                throw new InvalidDataException("the manifest is of " + manifest.id + ", not of " + id);
            if (!File.Exists(Path.Combine(pack_folder, manifest.model)))
                throw new InvalidDataException("the model " + manifest.model + " is missing");
        }

        /// <summary>
        /// Replaces downloaded_root/&lt;id&gt; by pack_folder (both on the same drive: renames only). The former folder is moved to
        /// trash_folder and deleted; if it cannot be moved (a file is open), nothing is changed and the exception is thrown.
        /// </summary>
        public static void Swap(string pack_folder, string id, string downloaded_root, string trash_folder)
        {
            Directory.CreateDirectory(downloaded_root);
            string target = Path.Combine(downloaded_root, id);
            string old = null;
            if (Directory.Exists(target))
            {
                Directory.CreateDirectory(trash_folder);
                old = Path.Combine(trash_folder, id + "_" + DateTime.UtcNow.Ticks);
                Directory.Move(target, old);
            }
            try
            {
                Directory.Move(pack_folder, target);
            }
            catch
            {
                if (old != null && !Directory.Exists(target))
                    Directory.Move(old, target);
                throw;
            }
            if (old != null)
            {
                try { Directory.Delete(old, true); }
                catch (Exception) { /* deleted with the next install (Clean) */ }
            }
        }

        /// <summary>
        /// Deletes downloaded_root/&lt;id&gt; (a downloaded pack). The folder is moved to trash_folder first: if it cannot be moved (a file is
        /// open), nothing is deleted and the exception is thrown.
        /// </summary>
        public static void Remove(string id, string downloaded_root, string trash_folder)
        {
            if (string.IsNullOrEmpty(id) || id == "." || id == ".." || id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new ArgumentException("invalid helicopter id '" + id + "'");
            string target = Path.Combine(downloaded_root, id);
            if (!Directory.Exists(target))
                return;
            Directory.CreateDirectory(trash_folder);
            string old = Path.Combine(trash_folder, id + "_" + DateTime.UtcNow.Ticks);
            Directory.Move(target, old);
            try { Directory.Delete(old, true); }
            catch (Exception) { /* deleted with the next start (Clean) */ }
        }

        /// <summary>Deletes a folder, ignoring errors (staging and trash folders of earlier installs).</summary>
        public static void Clean(string folder)
        {
            try
            {
                if (Directory.Exists(folder))
                    Directory.Delete(folder, true);
            }
            catch (Exception) { }
        }
    }
    // ##################################################################################
}
