using System.Collections.Generic;
using System.IO;
using Common;
using HoverHere.HelicopterPack;
using UnityEngine;

// ##################################################################################
// Helicopter packs (HELICOPTER_PACK_SPEC.md, chapter 9). Every helicopter comes from its pack: at start-up each pack (StreamingAssets/
// Helicopters, downloaded packs) gets an empty slot Helicopters_Available/<id>. The pack is loaded asynchronously when its helicopter is
// selected - meanwhile nothing is shown and the simulation is paused (gl_pause_flag) - and HelicopterPackSlot builds the hierarchy the
// scripts use in the slot; the helicopter is then loaded again, the same way as the helicopter selection does.
// Only the selected helicopter keeps its pack: selecting another helicopter releases it.
// ##################################################################################
public partial class Helicopter_Main : Helicopter_TimestepModel
{
    readonly Dictionary<string, HelicopterPackSlot> helicopter_pack_slots = new Dictionary<string, HelicopterPackSlot>();
    readonly HashSet<string> helicopter_packs_failed = new HashSet<string>();
    string helicopter_pack_loading_id = null;
    bool helicopter_pack_render_stats_checked = false;
    // the selected helicopter is built (pack applied, objects looked up): false while its pack loads or if no pack can be used
    bool helicopter_model_ready = false;
    // shown once the next helicopter is loaded (e.g. why the selected one was replaced)
    string helicopter_packs_pending_message = null;

    // the order of the helicopter selection: the helicopters of the former scene models (their index is the old PlayerPrefs value
    // active_helicopter_id), then every other pack alphabetically
    static readonly string[] helicopter_packs_order =
    {
        "TRex450L_Dominator_6S", "Tron5p5", "Logo600SE_V3", "SikorskyS48", "SikorskyS67", "Bell206", "OH-6", "BO105", "EC135",
        "SA315b_Lama", "SA342_Gazelle", "AgustaAW109", "Bell222", "AH-1W_Super_Cobra", "RAH66_Comanche", "AH56_Cheyenne", "SikorskyS61", "Bell61",
    };
    const string helicopter_packs_default_id = "Logo600SE_V3";

    /// <summary>The pack shown by the selected helicopter, null while it loads.</summary>
    HelicopterPackSlot Active_Helicopter_Pack()
    {
        return helicopter_name != null && helicopter_pack_slots.TryGetValue(helicopter_name, out HelicopterPackSlot slot) ? slot : null;
    }



    // ##################################################################################
    // start-up: one empty slot per pack in Helicopters_Available (before the default parameter files are prepared)
    // ##################################################################################
    void Helicopter_Packs_Create_Slots()
    {
        Transform root = helicopters_available.transform;
        if (root.childCount > 0)
        {
            // scene models of older versions of Main.unity: every helicopter comes from its pack
            UnityEngine.Debug.LogWarning("[HelicopterPack] Helicopters_Available contains " + root.childCount + " scene objects; they are not used and removed (every helicopter comes from its pack)");
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                GameObject child = root.GetChild(i).gameObject;
                child.transform.SetParent(null, false);
                child.SetActive(false);
                Destroy(child);
            }
        }

        SortedDictionary<string, string> packs = HelicopterPackLocator.Enumerate_Packs();
        var ids = new List<string>();
        foreach (string id in helicopter_packs_order)
        {
            if (packs.ContainsKey(id))
                ids.Add(id);
        }
        foreach (string id in packs.Keys)
        {
            if (!ids.Contains(id))
                ids.Add(id);
        }
        foreach (string id in ids)
        {
            var slot = new GameObject(id);
            slot.transform.SetParent(root, false);
            slot.SetActive(false);
        }
        if (ids.Count == 0)
            UnityEngine.Debug.LogError("[HelicopterPack] no helicopter pack in " + HelicopterPackLocator.Built_In_Root + " or " + HelicopterPackLocator.Downloaded_Root);
    }

    // the slot index of the helicopter selected last time: PlayerPrefs active_helicopter_name (older versions: the index active_helicopter_id
    // of the scene models), else the default helicopter, else the first one
    int Helicopter_Packs_Saved_Index()
    {
        string name = PlayerPrefs.GetString("active_helicopter_name", "");
        if (string.IsNullOrEmpty(name) && PlayerPrefs.HasKey("active_helicopter_id"))
        {
            int old_index = PlayerPrefs.GetInt("active_helicopter_id", 2);
            name = old_index >= 0 && old_index < helicopter_packs_order.Length ? helicopter_packs_order[old_index] : "";
            PlayerPrefs.DeleteKey("active_helicopter_id");
        }
        int index = Helicopter_Packs_Index_Of(name);
        if (index < 0)
            index = Helicopter_Packs_Index_Of(helicopter_packs_default_id);
        return Mathf.Max(index, 0);
    }

    int Helicopter_Packs_Index_Of(string id)
    {
        Transform slot = string.IsNullOrEmpty(id) ? null : helicopters_available.transform.Find(id);
        return slot != null ? slot.GetSiblingIndex() : -1;
    }

    // a slot whose pack has not failed: the requested one, else the default helicopter, else the next one; -1 if every pack failed
    int Helicopter_Packs_Usable_Index(int requested)
    {
        Transform root = helicopters_available.transform;
        if (root.childCount == 0)
            return -1;
        if (!helicopter_packs_failed.Contains(root.GetChild(requested).name))
            return requested;
        int fallback = Helicopter_Packs_Index_Of(helicopter_packs_default_id);
        if (fallback >= 0 && !helicopter_packs_failed.Contains(helicopter_packs_default_id))
            return fallback;
        for (int i = 1; i < root.childCount; i++)
        {
            int index = (requested + i) % root.childCount;
            if (!helicopter_packs_failed.Contains(root.GetChild(index).name))
                return index;
        }
        return -1;
    }



    // ##################################################################################
    // called by Load_Helicopter for the selected helicopter after its parameters are loaded, before its objects are looked up.
    // True: its pack is applied. False: the pack is loading (Helicopter_Packs_Load loads the helicopter again once it is applied).
    // ##################################################################################
    bool Helicopter_Packs_Prepare_Slot(Transform slot)
    {
        // the packs of the other helicopters (GLB meshes, textures, sounds) are released
        Helicopter_Packs_Release(slot.name);
        if (helicopter_pack_slots.ContainsKey(slot.name))
            return true;
        if (native_parameters == null)
            return false; // without hoverhere.dll there are no rest poses (the message about the dll is shown)
        if (helicopter_pack_loading_id != null)
            return false; // the running load selects the helicopter of the slot when it ends
        string folder = HelicopterPackLocator.Find_Pack_Folder(slot.name);
        if (folder == null)
        {
            helicopter_packs_failed.Add(slot.name);
            helicopter_packs_pending_message = "The helicopter pack " + slot.name + " was removed.";
            Helicopter_Packs_Select_Other(slot.name);
            return false;
        }
        Helicopter_Packs_Load(slot.name, folder);
        return false;
    }

    // the pack of helicopter id cannot be used: another helicopter is loaded (Load_Helicopter skips the failed ones)
    void Helicopter_Packs_Select_Other(string id)
    {
        Native_Show_Message(helicopter_packs_pending_message, 10);
        if (Helicopter_Packs_Usable_Index(active_helicopter_id) < 0)
        {
            helicopter_packs_pending_message = null;
            Native_Show_Message("No helicopter pack can be loaded (see the log). Please reinstall the simulator or download the helicopters again.", 0);
            return;
        }
        // after the current call of Load_Helicopter has returned
        StartCoroutine(Helicopter_Packs_Reload_Next_Frame());
    }

    System.Collections.IEnumerator Helicopter_Packs_Reload_Next_Frame()
    {
        yield return null;
        Helicopter_Packs_Reload_Helicopter();
    }

    // restores and releases every applied pack except the one of helicopter keep (null: all)
    void Helicopter_Packs_Release(string keep)
    {
        var released = new List<string>();
        foreach (KeyValuePair<string, HelicopterPackSlot> applied in helicopter_pack_slots)
        {
            if (applied.Key != keep)
            {
                applied.Value.Restore();
                released.Add(applied.Key);
            }
        }
        foreach (string id in released)
            helicopter_pack_slots.Remove(id);
    }

    async void Helicopter_Packs_Load(string id, string folder)
    {
        // pauses the simulation (gl_pause_flag) until the pack is applied or failed
        helicopter_pack_loading_id = id;
        Native_Show_Message("Loading helicopter " + id + " ... (the simulation is paused)", 600);
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        long allocated_before = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
        LoadedHelicopterPack pack = null;
        try
        {
            pack = await HelicopterPackLoader.Load_Async(folder, null);
        }
        catch (System.Exception e)
        {
            UnityEngine.Debug.LogException(e);
            if (this == null)
                return;
            helicopter_packs_failed.Add(id);
            helicopter_packs_pending_message = "The helicopter pack " + id + " could not be loaded: " + e.Message;
            if (helicopter_name == id)
                Helicopter_Packs_Select_Other(id);
            else
                Helicopter_Packs_Reload_Helicopter();
            return;
        }
        finally
        {
            helicopter_pack_loading_id = null;
        }

        // the rest poses come from the parameters of the selected helicopter: a pack of another helicopter is loaded again when it is selected
        Transform slot = helicopters_available != null ? helicopters_available.transform.Find(id) : null;
        if (this == null)
        {
            pack.Dispose();
            return;
        }
        if (slot == null || helicopter_name != id)
        {
            pack.Dispose();
            Native_Clear_Message();
            // only one pack loads at a time: a helicopter selected meanwhile has not started its pack yet
            if (helicopter_name != id)
                Helicopter_Packs_Reload_Helicopter();
            return;
        }
        double loaded_seconds = stopwatch.Elapsed.TotalSeconds;
        try
        {
            helicopter_pack_slots[id] = HelicopterPackSlot.Apply(pack, slot, Helicopter_Packs_Rest_Poses(pack));
        }
        catch (System.Exception e)
        {
            UnityEngine.Debug.LogException(e);
            helicopter_packs_failed.Add(id);
            pack.Dispose();
            helicopter_packs_pending_message = "The helicopter pack " + id + " could not be used: " + e.Message;
            Helicopter_Packs_Select_Other(id);
            return;
        }
        UnityEngine.Debug.Log(HelicopterPackDiagnostics.Load_Report(pack, stopwatch.Elapsed.TotalSeconds - loaded_seconds, stopwatch.Elapsed.TotalSeconds, allocated_before));
        if (!pack.Manifest.anchors.Exists(a => a.Property("hh_collider") == "fuselage_strike" || a.Property("hh_collider") == "rotor_strike"))
            UnityEngine.Debug.LogWarning("[HelicopterPack] " + id + ": the pack has no strike boxes (hh_collider), rotor and fuselage strikes are not detected");
        if (HelicopterPackDiagnostics.Check_Materials(pack) > 0)
            Native_Show_Message("Parts of the helicopter pack " + id + " have no usable shader and are shown magenta (see the log).", 10);
        else if (helicopter_packs_pending_message != null)
            Native_Show_Message(helicopter_packs_pending_message, 10);
        else
            Native_Clear_Message();
        helicopter_packs_pending_message = null;
        native_physics_setup_helicopter = null; // physics with the mechanics files of the pack
        Helicopter_Packs_Reload_Helicopter();
    }

    // the same sequence as the helicopter selection (H key)
    void Helicopter_Packs_Reload_Helicopter()
    {
        if (this == null)
            return;
        bool pause = gl_pause_flag;
        gl_pause_flag = true;
        try
        {
            Load_Helicopter(ref active_helicopter_id);
            UI_Update_Parameter_Settings_UI();
            Reset_Simulation_States();
        }
        finally
        {
            // a failed reload must not leave the simulation paused for good
            gl_pause_flag = pause;
        }
        Reset_Animation_Wheels(Wheels_Status_Variants.lowered);
    }

    // the rest poses come from the pack's geometry over the current parameters: the scripts place the containers there once the parameters are
    // loaded again (the geometry overrides every set, Helicopter_Packs_Apply_Geometry_Parameter)
    HelicopterPackRestPoses Helicopter_Packs_Rest_Poses(LoadedHelicopterPack pack)
    {
        var parameters = new HoverHere.Native.NativeParameterSet();
        parameters.Values = native_parameters.Values;
        Helicopter_Packs_Load_Geometry_Parameter(pack, parameters);
        var helicopter = parameters.Values.helicopter;
        Pose Rotor(Vector3 posLH, Vector3 oriLH)
        {
            return new Pose(Helper.ConvertRightHandedToLeftHandedVector(posLH), Helper.ConvertRightHandedToLeftHandedQuaternion(Helper.S123toQuat(oriLH)));
        }
        Pose mainrotor = Rotor(helicopter.mainrotor.posLH.ToVector3(), helicopter.mainrotor.oriLH.ToVector3());
        return new HelicopterPackRestPoses
        {
            mainrotor = mainrotor,
            tailrotor = Rotor(helicopter.tailrotor.posLH.ToVector3(), helicopter.tailrotor.oriLH.ToVector3()),
            propeller = Rotor(helicopter.propeller.posLH.ToVector3(), helicopter.propeller.oriLH.ToVector3()),
            motor_rotation = Helper.ConvertRightHandedToLeftHandedQuaternion(Helper.S123toQuat(new Vector3(0, 0, 180))), // as in the motor rotation of Update
            maingear_rotation = mainrotor.rotation,
        };
    }
    // ##################################################################################



    // ##################################################################################
    // every frame
    // ##################################################################################
    void Helicopter_Packs_Update()
    {
        if (!helicopter_pack_render_stats_checked)
        {
            helicopter_pack_render_stats_checked = true;
            if (HelicopterPackRenderStats.Requested())
            {
                HelicopterPackRenderStats stats = gameObject.AddComponent<HelicopterPackRenderStats>();
                stats.Describe = () => helicopter_name + (Active_Helicopter_Pack() != null ? " pack" : " loading") + (UnityEngine.XR.XRSettings.enabled ? ", VR" : "");
            }
        }
        if (helicopter_ODE == null || helicopter_pack_loading_id != null)
            return;
        Helicopter_Packs_Apply_Audio_Settings();
    }

    // 3D sound settings of the pack's audio sources from the helicopter parameters (every frame: changes in the parameter menu apply at once)
    void Helicopter_Packs_Apply_Audio_Settings()
    {
        HelicopterPackSlot slot = Active_Helicopter_Pack();
        if (slot == null || slot.Audio_Sources.Count == 0)
            return;
        Parameter.stru_audio_sources settings = helicopter_ODE.par.transmitter_and_helicopter.helicopter.audio_sources;
        foreach (KeyValuePair<string, AudioSource> entry in slot.Audio_Sources)
        {
            if (entry.Value == null)
                continue;
            // the booster sounds have the 3D settings of the motor (as the scene model's sources)
            Parameter.stru_audio_source source_settings = entry.Key == "motor" || entry.Key.StartsWith("booster") ? settings.motor :
                                                          entry.Key == "mainrotor" ? settings.mainrotor :
                                                          entry.Key == "tailrotor" ? settings.tailrotor :
                                                          entry.Key == "propeller" ? settings.propeller : settings.servo;
            entry.Value.minDistance = source_settings.min_distance.val;
            entry.Value.maxDistance = source_settings.max_distance.val;
            entry.Value.spatialBlend = source_settings.spatial_blend.val;
            entry.Value.spread = source_settings.spread.val;
        }
    }
    // ##################################################################################



    // ##################################################################################
    // setups of a pack (T key): the objects of the selected setup are shown; false for a scene model
    // ##################################################################################
    bool Helicopter_Packs_Load_Setup()
    {
        HelicopterPackSlot slot = Active_Helicopter_Pack();
        if (slot == null)
            return false;

        // setup prefabs of an earlier load of the scene model
        if (helicopter_setup_instance != null) Destroy(helicopter_setup_instance);
        if (helicopter_setup_doors_animation_instance != null) { Destroy(helicopter_setup_doors_animation_instance); animator_doors = null; }
        if (helicopter_setup_gear_or_skids_left_instance != null) { Destroy(helicopter_setup_gear_or_skids_left_instance); animator_wheels_left = null; }
        if (helicopter_setup_gear_or_skids_right_instance != null) { Destroy(helicopter_setup_gear_or_skids_right_instance); animator_wheels_right = null; }
        if (helicopter_setup_gear_or_skids_steering_center_instance != null) { Destroy(helicopter_setup_gear_or_skids_steering_center_instance); animator_wheels_steering_center = null; }
        if (helicopter_setup_special_animation_instance != null) Destroy(helicopter_setup_special_animation_instance);
        animator_special_animation = null;
        helicopter_setup_missile_gameobject = null;
        list_helicopter_setup_missile_pylon_localposition.Clear();

        List<PackSetup> setups = slot.Pack.Manifest.setups;
        PackSetup setup = null;
        if (setups.Count > 0)
        {
            helicopter_canopy_material_ID = Mathf.Clamp(helicopter_canopy_material_ID, 0, setups.Count - 1);
            setup = setups[helicopter_canopy_material_ID];
        }
        // a new setup appears together with its textures and then binds its channels; meanwhile the shown setup keeps its channels
        slot.Apply_Setup(setup, () => Helicopter_Packs_Bind_Animators(slot));
        Helicopter_Packs_Bind_Animators(slot);
        return true;
    }

    // the channels of the shown setup take the place of the scene model's Animators and get the current state of gear, doors and speed brake
    void Helicopter_Packs_Bind_Animators(HelicopterPackSlot slot)
    {
        animator_wheels_left = slot.Animator("gear_left");
        animator_wheels_right = slot.Animator("gear_right");
        animator_wheels_steering_center = slot.Animator("gear_steering_center");
        animator_wheels_steering_left = slot.Animator("gear_steering_left");
        animator_wheels_steering_right = slot.Animator("gear_steering_right");
        animator_pilot = slot.Animator("pilot");
        animator_doors = slot.Animator("doors");
        animator_speed_brake = slot.Animator("speed_brake");
        animator_special_animation = slot.Animator("special");

        if (animator_wheels_left != null && animator_wheels_right != null)
            Reset_Animation_Wheels(collision_positions_landing_gear_right_rising_offset_target == 0 ? Wheels_Status_Variants.lowered : Wheels_Status_Variants.raised);
        if (animator_doors != null)
        {
            if (doors_status == Doors_Status_Variants.opened) animator_doors.SetTrigger("DoorsStatus"); else animator_doors.ResetTrigger("DoorsStatus");
            if (doors_status_002 == Doors_Status_Variants.opened) animator_doors.SetTrigger("DoorsRearStatus"); else animator_doors.ResetTrigger("DoorsRearStatus");
            animator_doors.Play(null, -1, 0f);
        }
        if (animator_special_animation != null) // also follows doors_status_002
        {
            if (doors_status_002 == Doors_Status_Variants.opened) animator_special_animation.SetTrigger("Status"); else animator_special_animation.ResetTrigger("Status");
            animator_special_animation.Play(null, -1, 0f);
        }
        if (animator_speed_brake != null)
        {
            if (speed_brake_status == Animator_Speed_Brake_Status_Variants.opened) animator_speed_brake.SetTrigger("Speed_Brake_Status"); else animator_speed_brake.ResetTrigger("Speed_Brake_Status");
            animator_speed_brake.Play(null, -1, 0f);
        }
    }

    /// <summary>Number of setups of the selected pack, -1 for a scene model.</summary>
    int Helicopter_Packs_Setup_Count()
    {
        HelicopterPackSlot slot = Active_Helicopter_Pack();
        return slot != null ? slot.Pack.Manifest.setups.Count : -1;
    }
    // ##################################################################################



    // ##################################################################################
    // parameters of a pack (HELICOPTER_PACK_SPEC.md chapter 7): schema defaults -> the pack's default parameter file -> the selected set of
    // the user -> <Name>_geometry_parameter.xml. The default parameter files in folder_saved_parameter_for_transmitter_and_helicopter are made
    // from the pack's files (same names as from Resources); the geometry of the pack overrides every loaded set while the pack is shown.
    // ##################################################################################
    /// <summary>
    /// The default parameter files of a helicopter from its pack: the manifest's default file merged over the full default_parameter.xml gives
    /// &lt;Name&gt;_default_parameter.xml, every other parameter file merged over that one &lt;file name with _parameter_file -&gt;
    /// _default_parameter, without extension&gt; as the additional Resources files. False: no pack or no usable file (Resources are used).
    /// </summary>
    bool Helicopter_Packs_Prepare_Default_Parameter_Files(string helicopter, string fullpath_default_full_parameter_xml_file)
    {
        if (native_parameters == null)
            return false; // without hoverhere.dll the merged files would lack the physics values
        string folder = HelicopterPackLocator.Find_Pack_Folder(helicopter);
        if (folder == null)
            return false;
        HelicopterPackManifest manifest;
        try
        {
            manifest = HelicopterPackManifest.Load(HelicopterPackLocator.Manifest_Path(folder));
        }
        catch (System.Exception e)
        {
            UnityEngine.Debug.LogWarning("[HelicopterPack] " + helicopter + ": the parameter files of the pack cannot be used, the scene model's are: " + e.Message);
            return false;
        }

        string default_file = manifest.Default_Parameter_File();
        string fullpath_full_parameter_xml_file = Path.Combine(folder_saved_parameter_for_transmitter_and_helicopter, helicopter + "_default_parameter.xml");
        if (string.IsNullOrEmpty(default_file) ||
            !Helper.XmlMerging.TryMergeXmlFiles(Path.Combine(folder, default_file), fullpath_default_full_parameter_xml_file, fullpath_full_parameter_xml_file))
        {
            UnityEngine.Debug.LogWarning("[HelicopterPack] " + helicopter + ": the default parameter file " + default_file + " of the pack cannot be read, the scene model's is used");
            return false;
        }
        foreach (PackParameterFile file in manifest.parameter_files)
        {
            if (file.file == default_file || string.IsNullOrEmpty(file.file))
                continue;
            string target = Path.Combine(folder_saved_parameter_for_transmitter_and_helicopter, Path.GetFileNameWithoutExtension(file.file).Replace("_parameter_file", "_default_parameter"));
            if (!Helper.XmlMerging.TryMergeXmlFiles(Path.Combine(folder, file.file), fullpath_full_parameter_xml_file, target))
                UnityEngine.Debug.LogWarning("[HelicopterPack] " + helicopter + ": the parameter file " + file.file + " of the pack cannot be read");
        }
        return true;
    }

    // called after a helicopter parameter set is loaded: the geometry of the shown pack wins over the set (also over a saved set of the user)
    void Helicopter_Packs_Apply_Geometry_Parameter()
    {
        HelicopterPackSlot slot = Active_Helicopter_Pack();
        if (slot != null)
            Helicopter_Packs_Load_Geometry_Parameter(slot.Pack, native_parameters);
    }

    void Helicopter_Packs_Load_Geometry_Parameter(LoadedHelicopterPack pack, HoverHere.Native.NativeParameterSet parameters)
    {
        if (parameters == null || string.IsNullOrEmpty(pack.Manifest.geometry_parameter))
            return;
        string path = Path.Combine(pack.Folder, pack.Manifest.geometry_parameter);
        try
        {
            string warnings = parameters.LoadFile(path, HoverHere.Native.HoverHereXmlKind.Helicopter);
            if (warnings.Length > 0)
                UnityEngine.Debug.LogWarning("[HelicopterPack] " + path + ": " + warnings);
        }
        catch (System.Exception e)
        {
            UnityEngine.Debug.LogError("[HelicopterPack] geometry parameters " + path + " not applied: " + e.Message);
            Native_Show_Message("The geometry parameters of the helicopter pack could not be read, the rotor positions come from the parameter set: " + e.Message, 10);
        }
    }
    // ##################################################################################



    // ##################################################################################
    // mechanics files: from the pack of the selected helicopter, else from Resources (null if there is none)
    // ##################################################################################
    string Helicopter_Packs_Mechanics_File(string role)
    {
        HelicopterPackSlot slot = Active_Helicopter_Pack();
        return slot != null ? slot.Mechanics_File(role) : null;
    }

    string Helicopter_Mechanics_Xml(string role, string resource_name)
    {
        string file = Helicopter_Packs_Mechanics_File(role);
        if (file != null)
            return File.ReadAllText(file);
        TextAsset text = (TextAsset)Resources.Load(resource_name, typeof(TextAsset));
        return text != null ? text.text : null;
    }
    // ##################################################################################



    // ##################################################################################
    // helicopter selection (UI_Script_Selecting): name, author, date, version, info, links and preview image come from the helicopter's pack
    // whatever the switch, so the list needs no Resources files of a scene model. Cached per manifest file and its write time; the old
    // preview texture is destroyed when the pack has changed.
    // ##################################################################################
    sealed class Helicopter_Pack_Selection_Info
    {
        public string manifest_path;
        public System.DateTime manifest_time;
        public stru_selection_content content;
        public Texture2D preview;
    }
    readonly Dictionary<string, Helicopter_Pack_Selection_Info> helicopter_pack_selection_infos = new Dictionary<string, Helicopter_Pack_Selection_Info>();

    /// <summary>Selection content and preview (null if the pack has none) of the pack in this folder; false: no folder or no readable manifest.</summary>
    bool Helicopter_Packs_Selection_Info(string helicopter, string pack_folder, out stru_selection_content content, out Texture2D preview)
    {
        content = null;
        preview = null;
        if (pack_folder == null)
            return false;
        string manifest_path = HelicopterPackLocator.Manifest_Path(pack_folder);
        System.DateTime manifest_time = File.GetLastWriteTimeUtc(manifest_path);
        helicopter_pack_selection_infos.TryGetValue(helicopter, out Helicopter_Pack_Selection_Info cached);
        if (cached != null && cached.manifest_path == manifest_path && cached.manifest_time == manifest_time)
        {
            content = cached.content;
            preview = cached.preview;
            return true;
        }

        HelicopterPackManifest manifest;
        try
        {
            manifest = HelicopterPackManifest.Load(manifest_path);
        }
        catch (System.Exception e)
        {
            UnityEngine.Debug.LogWarning("[HelicopterPack] " + helicopter + ": the selection shows the scene model's information, the manifest cannot be read: " + e.Message);
            return false;
        }
        string Text(string value, string fallback)
        {
            return string.IsNullOrEmpty(value) ? fallback : value;
        }
        var defaults = new stru_selection_content();
        content = new stru_selection_content
        {
            name = Text(manifest.name, helicopter),
            author = Text(manifest.author, defaults.author),
            date = Text(manifest.date, defaults.date),
            version = Text(manifest.version, defaults.version),
            info = Text(manifest.info, defaults.info),
            homepagelink = Text(manifest.homepagelink, defaults.homepagelink),
            downloadlink = Text(manifest.downloadlink, defaults.downloadlink),
        };

        string preview_path = Path.Combine(pack_folder, Text(manifest.preview, helicopter + "_preview_image.jpg"));
        if (File.Exists(preview_path))
        {
            preview = new Texture2D(2, 2, TextureFormat.RGB24, false);
            preview.name = Path.GetFileNameWithoutExtension(preview_path);
            if (!preview.LoadImage(File.ReadAllBytes(preview_path), true))
            {
                UnityEngine.Debug.LogWarning("[HelicopterPack] " + helicopter + ": preview image " + preview_path + " cannot be read");
                Destroy(preview);
                preview = null;
            }
        }

        if (cached != null && cached.preview != null)
            Destroy(cached.preview);
        helicopter_pack_selection_infos[helicopter] = new Helicopter_Pack_Selection_Info
        {
            manifest_path = manifest_path,
            manifest_time = manifest_time,
            content = content,
            preview = preview,
        };
        return true;
    }
    // ##################################################################################



    void OnDestroy()
    {
        foreach (HelicopterPackSlot slot in helicopter_pack_slots.Values)
        {
            slot.Close();
            slot.Pack.Dispose();
        }
        helicopter_pack_slots.Clear();
        foreach (Helicopter_Pack_Selection_Info info in helicopter_pack_selection_infos.Values)
        {
            if (info.preview != null)
                Destroy(info.preview);
        }
        helicopter_pack_selection_infos.Clear();
    }
}
