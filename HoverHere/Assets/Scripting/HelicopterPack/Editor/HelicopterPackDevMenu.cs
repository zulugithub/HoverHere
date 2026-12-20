using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using HoverHere.HelicopterPack;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

// ##################################################################################
// Development menu for helicopter packs (until the loader is part of the helicopter selection):
// - copy a pack from the data repository into StreamingAssets/Helicopters/<id> (git-ignored until the pack is final)
// - Play Mode: load the pack next to the scene model of the same helicopter and compare both (check V1 of HELICOPTER_PACK_SPEC.md)
// - Play Mode: placeholder materials that keep the glTFast shader variants of the shown packs in player builds (V10)
// ##################################################################################
public static class HelicopterPackDevMenu
{
    private const string menu = "HoverHere/Helicopter Packs/";
    private const string dev_id = "Logo600SE_V3";

    public static LoadedHelicopterPack Preview { get; private set; }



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
    // Play Mode: load the pack next to the scene model and log the comparison
    // ##################################################################################
    [MenuItem(menu + "Load " + dev_id + " Pack Next To Scene Model")]
    private static void Load_Dev_Pack()
    {
        Load_Next_To_Scene_Model(dev_id);
    }

    [MenuItem(menu + "Load " + dev_id + " Pack Next To Scene Model", true)]
    [MenuItem(menu + "Unload Pack Preview", true)]
    private static bool Is_Playing()
    {
        return Application.isPlaying;
    }

    [MenuItem(menu + "Unload Pack Preview")]
    public static void Unload_Preview()
    {
        if (Preview != null)
        {
            Preview.Dispose();
            Preview = null;
        }
    }

    [InitializeOnLoadMethod]
    private static void Register_Play_Mode_Cleanup()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.ExitingPlayMode)
                Unload_Preview();
        };
    }

    public static async void Load_Next_To_Scene_Model(string id)
    {
        if (!Application.isPlaying)
        {
            Debug.LogError("[HelicopterPack] only in Play Mode");
            return;
        }
        string folder = HelicopterPackLocator.Find_Pack_Folder(id);
        if (folder == null)
        {
            Debug.LogError("[HelicopterPack] no pack " + id + " in " + HelicopterPackLocator.Downloaded_Root + " or " + HelicopterPackLocator.Built_In_Root + " (menu " + menu + "Copy ...)");
            return;
        }

        Unload_Preview();
        Stopwatch watch = Stopwatch.StartNew();
        LoadedHelicopterPack pack;
        try
        {
            pack = await HelicopterPackLoader.Load_Async(folder, null);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            return;
        }
        watch.Stop();
        if (!Application.isPlaying)
        {
            pack.Dispose();
            return;
        }
        Preview = pack;
        pack.Root.name = id + " (pack preview)";

        // look of the scene model at rest: setup 000, no blur geometry
        pack.Show_Setup("000");
        foreach (string role in new[] { "mainrotor_blur", "tailrotor_blur", "propeller_blur" })
        {
            PackGroup group = pack.Manifest.Group(role);
            if (group != null)
            {
                foreach (string root_name in group.roots)
                {
                    Transform node = pack.Node(root_name);
                    if (node != null)
                        node.gameObject.SetActive(false);
                }
            }
        }

        // 1.6 m beside the scene model (rotor radius 0.675 m), across the view of the camera, same orientation
        GameObject scene_model = GameObject.Find("Helicopters_Available/" + id);
        if (scene_model != null)
        {
            Vector3 side = Camera.main != null ? Vector3.ProjectOnPlane(Camera.main.transform.right, Vector3.up).normalized : scene_model.transform.forward;
            pack.Root.transform.SetPositionAndRotation(scene_model.transform.position + side * 1.6f, scene_model.transform.rotation);
        }

        List<string> missing = pack.Missing_Nodes();
        Debug.Log(string.Format(CultureInfo.InvariantCulture, "[HelicopterPack] {0} loaded in {1} ms: {2} nodes, missing manifest nodes: {3}",
            id, watch.ElapsedMilliseconds, pack.Node_Count, missing.Count == 0 ? "none" : string.Join(", ", missing)));
        if (scene_model != null)
            Debug.Log(V1_Report(scene_model.transform, pack));
    }
    // ##################################################################################



    // ##################################################################################
    // V1: positions and shaft axes of the pack's empties against the compatibility objects of the scene model, both in the frame of
    // their helicopter root (mm, deg). The scripts place the scene objects from posLH / oriLH, so these are the physics values.
    // ##################################################################################
    private static readonly string[,] v1_pairs =
    {
        { "Empty_Mainrotor", "Mainrotor_Model" },
        { "Empty_Tailrotor", "Tailrotor_Model" },
        { "Empty_Mainrotor_Blur", "Mainrotor_Blur" },
        { "Empty_Tailrotor_Blur", "Tailrotor_Blur" },
        { "MR_Empty_O", "Mainrotor_Mechanics_Model" },
        { "TR_Empty_O", "Tailrotor_Mechanics_Model" },
        { "Empty_Motor", "Motor_Model" },
        { "Empty_Maingear", "Maingear_Model" },
    };

    private static readonly (string name, Vector3 axis)[] signed_axes =
    {
        ("+X", Vector3.right), ("-X", Vector3.left), ("+Y", Vector3.up), ("-Y", Vector3.down), ("+Z", Vector3.forward), ("-Z", Vector3.back),
    };

    public static string V1_Report(Transform scene_root, LoadedHelicopterPack pack)
    {
        Transform pack_root = pack.Root.transform;
        var report = new StringBuilder("[HelicopterPack] V1 axis check (pack empty vs scene object, frame of the helicopter root):\n");
        for (int i = 0; i < v1_pairs.GetLength(0); i++)
        {
            Transform node = pack.Node(v1_pairs[i, 0]);
            Transform scene = scene_root.Find(v1_pairs[i, 1]);
            if (node == null || scene == null)
            {
                report.AppendFormat("  {0,-22} {1,-26} missing ({2})\n", v1_pairs[i, 0], v1_pairs[i, 1], node == null ? "pack" : "scene");
                continue;
            }
            Vector3 pack_position = pack_root.InverseTransformPoint(node.position);
            Vector3 scene_position = scene_root.InverseTransformPoint(scene.position);
            Vector3 scene_shaft = scene_root.InverseTransformDirection(scene.up);

            // the local axis of the empty that points along the shaft of the scene object
            string best_axis = "";
            float best_angle = float.MaxValue;
            foreach ((string name, Vector3 axis) in signed_axes)
            {
                float angle = Vector3.Angle(pack_root.InverseTransformDirection(node.TransformDirection(axis)), scene_shaft);
                if (angle < best_angle)
                {
                    best_angle = angle;
                    best_axis = name;
                }
            }
            report.AppendFormat(CultureInfo.InvariantCulture,
                "  {0,-22} {1,-26} pack ({2,9:0.000000} {3,9:0.000000} {4,9:0.000000})  scene ({5,9:0.000000} {6,9:0.000000} {7,9:0.000000})  |d| {8,8:0.000} mm   shaft = empty {9} ({10:0.000} deg)\n",
                v1_pairs[i, 0], v1_pairs[i, 1], pack_position.x, pack_position.y, pack_position.z, scene_position.x, scene_position.y, scene_position.z,
                (pack_position - scene_position).magnitude * 1000f, best_axis, best_angle);
        }

        // whole fuselage: bounds of the visible renderers, centre and size in the frame of the root
        Bounds scene_bounds = Local_Bounds(scene_root, scene_root.Find("Helicopter_Model"));
        var fuselage_roots = new List<Transform>();
        PackGroup fuselage = pack.Manifest.Group("fuselage");
        if (fuselage != null)
        {
            foreach (string root_name in fuselage.roots)
            {
                Transform node = pack.Node(root_name);
                if (node != null)
                    fuselage_roots.Add(node);
            }
        }
        Bounds pack_bounds = Local_Bounds(pack_root, fuselage_roots.ToArray());
        report.AppendFormat(CultureInfo.InvariantCulture, "  fuselage bounds  pack centre {0} size {1}   scene centre {2} size {3}\n",
            pack_bounds.center.ToString("F4"), pack_bounds.size.ToString("F4"), scene_bounds.center.ToString("F4"), scene_bounds.size.ToString("F4"));
        return report.ToString();
    }

    private static Bounds Local_Bounds(Transform frame, params Transform[] parts)
    {
        return Local_Bounds(frame, false, Matrix4x4.identity, parts);
    }

    // bounds of the meshes below parts in the frame `frame`, then transformed by `to_frame` (vertices if the mesh is readable, else the
    // corners of the mesh bounds)
    private static Bounds Local_Bounds(Transform frame, bool include_inactive, Matrix4x4 to_frame, params Transform[] parts)
    {
        bool any = false;
        Bounds bounds = new Bounds();
        void Add(Vector3 point)
        {
            point = to_frame.MultiplyPoint3x4(point);
            if (!any)
            {
                bounds = new Bounds(point, Vector3.zero);
                any = true;
            }
            else
            {
                bounds.Encapsulate(point);
            }
        }
        foreach (Transform part in parts)
        {
            if (part == null)
                continue;
            foreach (MeshFilter filter in part.GetComponentsInChildren<MeshFilter>(include_inactive))
            {
                Mesh mesh = filter.sharedMesh;
                if (mesh == null)
                    continue;
                if (mesh.isReadable)
                {
                    foreach (Vector3 vertex in mesh.vertices)
                        Add(frame.InverseTransformPoint(filter.transform.TransformPoint(vertex)));
                    continue;
                }
                Bounds mesh_bounds = mesh.bounds;
                Vector3 min = mesh_bounds.min, max = mesh_bounds.max;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 local = new Vector3((corner & 1) == 0 ? min.x : max.x, (corner & 2) == 0 ? min.y : max.y, (corner & 4) == 0 ? min.z : max.z);
                    Add(frame.InverseTransformPoint(filter.transform.TransformPoint(local)));
                }
            }
        }
        return bounds;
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
               (added.Count > 0 ? ", added: " + string.Join("; ", added) : ", nothing new") + (used == 0 ? " (no pack shown - switch simulation/gameplay/helicopter_packs on)" : "");
    }
    // ##################################################################################



    // ##################################################################################
    // V3 (pack shown in the scene slot, switch simulation/gameplay/helicopter_packs on): the geometry of each pack part in the frame of the
    // node the scripts move, against the old part of the scene model (now in the holder) in its frame. Equal bounds mean that the part
    // frames of the pack fit the kinematics of the scripts. Rotor, motor and main gear: in the frame of their container; blur meshes: in
    // the frame of the blur root. Also lists the objects the scene model hides and whether the pack shows them.
    // ##################################################################################
    [MenuItem(menu + "V3 Report (Pack In Scene Slot)")]
    private static void V3_Menu()
    {
        Debug.Log(V3_Report(dev_id));
    }

    public static string V3_Report(string id)
    {
        GameObject slot_object = GameObject.Find("Helicopters_Available/" + id);
        Transform slot = slot_object != null ? slot_object.transform : null;
        Transform holder = slot != null ? slot.Find(HelicopterPackSlot.holder_name) : null;
        if (holder == null)
            return "[HelicopterPack] V3: no pack in the slot of " + id + " (switch simulation/gameplay/helicopter_packs off or not loaded yet)";

        var report = new StringBuilder("[HelicopterPack] V3 (pack part vs old part, mm: |centre difference|, |size difference|):\n");
        void Compare(string label, Transform pack_node, Transform old_node, bool in_parent_frame)
        {
            if (old_node == null)
            {
                report.AppendFormat("  {0,-50} no old part\n", label);
                return;
            }
            Matrix4x4 pack_to = in_parent_frame ? Matrix4x4.TRS(pack_node.localPosition, pack_node.localRotation, pack_node.localScale) : Matrix4x4.identity;
            Matrix4x4 old_to = in_parent_frame ? Matrix4x4.TRS(old_node.localPosition, old_node.localRotation, old_node.localScale) : Matrix4x4.identity;
            Bounds pack_bounds = Local_Bounds(pack_node, true, pack_to, pack_node);
            Bounds old_bounds = Local_Bounds(old_node, true, old_to, old_node);
            report.AppendFormat(CultureInfo.InvariantCulture, "  {0,-50} {1,8:0.000} {2,8:0.000}   pack size {3}  old size {4}\n", label,
                (pack_bounds.center - old_bounds.center).magnitude * 1000f, (pack_bounds.size - old_bounds.size).magnitude * 1000f,
                pack_bounds.size.ToString("F4"), old_bounds.size.ToString("F4"));
        }

        foreach (string container_name in new[] { "Mainrotor_Mechanics_Model", "Tailrotor_Mechanics_Model" })
        {
            Transform container = slot.Find(container_name);
            if (container == null)
                continue;
            foreach (Transform part in container)
            {
                // the fixed parts do not move: compared in the frame of the container
                Compare(part.name, part, holder.Find(part.name), part.name.EndsWith("_Mechanics_Fixed"));
            }
        }
        foreach (string container_name in new[] { "Mainrotor_Model", "Tailrotor_Model", "Motor_Model", "Maingear_Model" })
        {
            Transform container = slot.Find(container_name);
            if (container == null || container.childCount == 0)
                continue;
            Transform wrapper = container.GetChild(0);
            Compare(container_name + "/" + wrapper.name, wrapper, holder.Find(wrapper.name), true);
        }
        foreach (string blur_name in new[] { "Mainrotor_Blur", "Tailrotor_Blur", "Propeller_Blur" })
        {
            // blur meshes in the frame of the blur root (the old <Rotor>_Blur waits in the holder)
            Transform blur = slot.Find(blur_name);
            Transform old_blur = holder.Find(blur_name);
            if (blur == null || old_blur == null)
                continue;
            foreach (Transform child in blur)
                Compare(blur_name + "/" + child.name, child, old_blur.Find(child.name), true);
        }

        // objects the scene model hides by hand (e.g. the simple rotor of a helicopter with mechanics) must not be shown by the pack;
        // the low-rpm objects of the old blur are switched at runtime and are skipped
        var switched = new HashSet<Transform>();
        foreach (HoverHere.RotorBlur.RotorBlurController old_controller in holder.GetComponentsInChildren<HoverHere.RotorBlur.RotorBlurController>(true))
        {
            SerializedProperty list = new SerializedObject(old_controller).FindProperty("lowRpmObjects");
            for (int i = 0; i < list.arraySize; i++)
            {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue is GameObject switched_object)
                    switched.Add(switched_object.transform);
            }
        }
        foreach (Transform node in holder.GetComponentsInChildren<Transform>(true))
        {
            if (node == holder || node.gameObject.activeSelf || switched.Contains(node) || node.GetComponentsInChildren<Renderer>(true).Length == 0)
                continue;
            Transform counterpart = Pack_Counterpart(slot, holder, node.name);
            int shown = 0;
            if (counterpart != null)
            {
                foreach (Renderer renderer in counterpart.GetComponentsInChildren<Renderer>(false))
                    shown += renderer.enabled ? 1 : 0;
            }
            report.AppendFormat("  hidden in the scene model: {0} -> {1}\n", node.name,
                counterpart == null ? "no pack node of this name (part of a pack mesh?)" :
                shown > 0 ? "SHOWN BY THE PACK (" + shown + " renderers)" : "the pack shows nothing");
        }
        return report.ToString();
    }

    private static Transform Pack_Counterpart(Transform slot, Transform holder, string node_name)
    {
        foreach (Transform node in slot.GetComponentsInChildren<Transform>(true))
        {
            if (node.name == node_name && !node.IsChildOf(holder))
                return node;
        }
        return null;
    }
    // ##################################################################################
}
