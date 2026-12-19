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
        bool any = false;
        Bounds bounds = new Bounds();
        foreach (Transform part in parts)
        {
            if (part == null)
                continue;
            foreach (MeshFilter filter in part.GetComponentsInChildren<MeshFilter>(false))
            {
                if (filter.sharedMesh == null)
                    continue;
                Bounds mesh_bounds = filter.sharedMesh.bounds;
                Vector3 min = mesh_bounds.min, max = mesh_bounds.max;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 local = new Vector3((corner & 1) == 0 ? min.x : max.x, (corner & 2) == 0 ? min.y : max.y, (corner & 4) == 0 ? min.z : max.z);
                    Vector3 point = frame.InverseTransformPoint(filter.transform.TransformPoint(local));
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
            }
        }
        return bounds;
    }
    // ##################################################################################
}
