using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using HoverHere.HelicopterPack;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

// ##################################################################################
// Development menu for helicopter packs:
// - copy a pack from the data repository into StreamingAssets/Helicopters/<id>
// - Play Mode: placeholder materials that keep the glTFast shader variants of the shown packs in player builds (V10)
// ##################################################################################
public static class HelicopterPackDevMenu
{
    private const string menu = "HoverHere/Helicopter Packs/";
    private const string dev_id = "Logo600SE_V3";



    // ##################################################################################
    // copy <data repositories>/HoverHere-Heli-<id>/004_Pack/<id> (HoverHere-data cloned next to this repository)
    // ##################################################################################
    [MenuItem(menu + "Copy " + dev_id + " Pack From HoverHere-data")]
    private static void Copy_Dev_Pack()
    {
        Copy_Pack(dev_id);
    }

    public static string Default_Source_Folder(string id)
    {
        return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "..", "HoverHere-data", "HoverHere-Heli-" + id, "004_Pack", id));
    }

    public static bool Copy_Pack(string id)
    {
        string manifest_name = HelicopterPackLocator.Manifest_File_Name(id);
        string source = Default_Source_Folder(id);
        if (!File.Exists(Path.Combine(source, manifest_name)))
        {
            source = EditorUtility.OpenFolderPanel("Pack folder of " + id + " (with " + manifest_name + ")", source, "");
            if (string.IsNullOrEmpty(source))
                return false;
            if (!File.Exists(Path.Combine(source, manifest_name)))
            {
                Debug.LogError("[HelicopterPack] " + source + " contains no " + manifest_name);
                return false;
            }
        }

        string target = Path.Combine(HelicopterPackLocator.Built_In_Root, id);
        string target_asset = "Assets/StreamingAssets/" + HelicopterPackLocator.folder_name + "/" + id;
        if (Directory.Exists(target))
        {
            // only a previous copy of the pack is replaced
            if (!File.Exists(Path.Combine(target, manifest_name)))
            {
                Debug.LogError("[HelicopterPack] " + target + " is no pack, it is not replaced");
                return false;
            }
            AssetDatabase.DeleteAsset(target_asset);
        }

        Directory.CreateDirectory(HelicopterPackLocator.Built_In_Root);
        FileUtil.CopyFileOrDirectory(source, target);
        AssetDatabase.Refresh();

        string[] files = Directory.GetFiles(target, "*", SearchOption.AllDirectories);
        long bytes = 0;
        int count = 0;
        foreach (string file in files)
        {
            if (file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                continue;
            bytes += new FileInfo(file).Length;
            count++;
        }
        Debug.Log(string.Format(CultureInfo.InvariantCulture, "[HelicopterPack] copied {0} -> {1}: {2} files, {3:0.0} MB", source, target, count, bytes / 1048576.0));
        return true;
    }
    // ##################################################################################



    // ##################################################################################
    // V10: glTFast finds its shaders with Shader.Find while it loads a pack; a player only contains the shaders and keyword variants that
    // assets of the build use. One placeholder material per glTFast shader, keyword set and render queue of the packs shown in Play Mode is
    // kept in Resources/HelicopterPack/glTFast_Variants, so the build includes them. Existing placeholders stay (other packs may need them).
    // The low-rpm dither copies that the rotor blur makes of pack materials count too (KTX2 textures add the texture transform keyword);
    // the variant of their template is in the build through the blur prefab.
    // ##################################################################################
    public const string variant_folder = "Assets/Resources/HelicopterPack/glTFast_Variants";

    [MenuItem(menu + "Update glTFast Variant Materials From Shown Packs")]
    private static void Update_Variant_Materials_Menu()
    {
        Debug.Log(Update_Variant_Materials());
    }

    [MenuItem(menu + "Update glTFast Variant Materials From Shown Packs", true)]
    private static bool Update_Variant_Materials_Validate()
    {
        return EditorApplication.isPlaying;
    }

    public static string Update_Variant_Materials()
    {
        static string Key(Material material)
        {
            var keywords = new List<string>();
            foreach (var keyword in material.enabledKeywords)
                keywords.Add(keyword.name);
            keywords.Sort(StringComparer.Ordinal);
            return material.shader.name + "|" + material.renderQueue + "|" + string.Join(" ", keywords);
        }

        if (!AssetDatabase.IsValidFolder(variant_folder))
            AssetDatabase.CreateFolder(Path.GetDirectoryName(variant_folder).Replace('\\', '/'), Path.GetFileName(variant_folder));
        var existing = new HashSet<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { variant_folder }))
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (material != null && material.shader != null)
                existing.Add(Key(material));
        }
        var blur = Resources.Load<GameObject>(HelicopterPackSlot.blur_template);
        var controller = blur != null ? blur.GetComponentInChildren<HoverHere.RotorBlur.RotorBlurController>(true) : null;
        var dither = controller != null ? new SerializedObject(controller).FindProperty("lowRpmDitherMaterial")?.objectReferenceValue as Material : null;
        if (dither != null && dither.shader != null)
            existing.Add(Key(dither));

        var added = new List<string>();
        int used = 0;
        foreach (Renderer renderer in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
        {
            foreach (Material material in renderer.sharedMaterials)
            {
                if (material == null || material.shader == null)
                    continue;
                if (!AssetDatabase.GetAssetPath(material.shader).StartsWith("Packages/com.unity.cloud.gltfast/", StringComparison.Ordinal) &&
                    (dither == null || material.shader != dither.shader))
                    continue;
                used++;
                string key = Key(material);
                if (!existing.Add(key))
                    continue;
                // a copy keeps the properties behind toggle keywords (a saved material gets its keywords from them); runtime textures are not saved
                var placeholder = new Material(material) { renderQueue = material.renderQueue };
                foreach (string texture in placeholder.GetTexturePropertyNames())
                    placeholder.SetTexture(texture, null);
                int number = AssetDatabase.FindAssets("t:Material", new[] { variant_folder }).Length + 1;
                string name = material.shader.name.Substring(material.shader.name.LastIndexOf('/') + 1) + "_" + material.renderQueue + "_" + number;
                string path = AssetDatabase.GenerateUniqueAssetPath(variant_folder + "/" + name + ".mat");
                AssetDatabase.CreateAsset(placeholder, path);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var saved = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (saved == null || Key(saved) != key)
                    Debug.LogError("[HelicopterPack] the saved variant material " + path + " has the keywords " + (saved != null ? Key(saved) : "-") + " instead of " + key);
                added.Add(key);
            }
        }
        // no AssetDatabase.SaveAssets(): in Play Mode it would also write the project settings the game changes at runtime (quality, time)
        int kept = AssetDatabase.FindAssets("t:Material", new[] { variant_folder }).Length;
        return "[HelicopterPack] glTFast variant materials: " + used + " pack materials shown (glTFast shaders, low-rpm dither copies), " + kept + " variants kept in " + variant_folder +
               (added.Count > 0 ? ", added: " + string.Join("; ", added) : ", nothing new") + (used == 0 ? " (no pack shown)" : "");
    }
    // ##################################################################################
}
