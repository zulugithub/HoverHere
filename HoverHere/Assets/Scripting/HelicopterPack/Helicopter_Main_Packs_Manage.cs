using System.Collections;
using System.Collections.Generic;
using System.IO;
using HoverHere.HelicopterPack;
using UnityEngine;
using UnityEngine.UI;

// ##################################################################################
// Managing the installed helicopter packs from the helicopter selection (HELICOPTER_PACK_SPEC.md, chapter 10):
// - when the selection opens, the pack folders are scanned again: new packs (copied by the Blender exporter or by hand) get a slot, removed
//   packs lose theirs and changed packs get new default parameter files (the shown helicopter is loaded again) - no restart needed;
// - "Remove" at every helicopter with a downloaded pack deletes <persistentDataPath>/Helicopters/<id>/ (the built-in pack or the catalog
//   entry is shown again; the parameter files of the user are kept);
// - the last entry "Helicopter folders" opens the folders of the downloaded and the built-in packs.
// ##################################################################################
public partial class Helicopter_Main : Helicopter_TimestepModel
{
    const string helicopter_packs_remove_text = "Remove";
    const string helicopter_packs_remove_confirm_text = "Confirm";
    const float helicopter_packs_remove_confirm_seconds = 4;
    // id -> folder, write time and size of the manifest when its default parameter files were prepared (Helicopter_Packs_Rescan)
    readonly Dictionary<string, string> helicopter_pack_stamps = new Dictionary<string, string>();

    static string Helicopter_Packs_Stamp(string pack_folder)
    {
        var manifest = new FileInfo(HelicopterPackLocator.Manifest_Path(pack_folder));
        return pack_folder + "|" + (manifest.Exists ? manifest.LastWriteTimeUtc.Ticks + "|" + manifest.Length : "-");
    }



    // ##################################################################################
    // scan the pack folders again (the selection opens, a pack was removed). reload: the shown helicopter is loaded again in any case
    // ##################################################################################
    void Helicopter_Packs_Rescan(bool reload = false)
    {
        if (helicopters_available == null)
            return;
        SortedDictionary<string, string> packs = HelicopterPackLocator.Enumerate_Packs();
        Transform root = helicopters_available.transform;
        var added = new List<string>();
        var removed = new List<string>();
        var changed = new List<string>();

        // slots without pack; the shown helicopter keeps its slot while its pack is applied (it is removed once another helicopter is shown)
        for (int i = root.childCount - 1; i >= 0; i--)
        {
            Transform slot = root.GetChild(i);
            string id = slot.name;
            if (packs.ContainsKey(id) || id == helicopter_pack_loading_id || (id == helicopter_name && helicopter_pack_slots.ContainsKey(id)))
                continue;
            if (helicopter_pack_slots.TryGetValue(id, out HelicopterPackSlot applied))
            {
                applied.Restore();
                helicopter_pack_slots.Remove(id);
            }
            slot.SetParent(null, false);
            slot.gameObject.SetActive(false);
            Destroy(slot.gameObject);
            helicopter_pack_stamps.Remove(id);
            helicopter_packs_failed.Remove(id);
            if (helicopter_pack_selection_infos.TryGetValue(id, out Helicopter_Pack_Selection_Info info))
            {
                if (info.preview != null)
                    Destroy(info.preview);
                helicopter_pack_selection_infos.Remove(id);
            }
            removed.Add(id);
        }

        // new packs at the end (the indices of the other slots stay), new default parameter files for new and changed packs
        string default_full_parameter_file = Path.Combine(folder_saved_parameter_for_transmitter_and_helicopter, "default_parameter.xml");
        foreach (KeyValuePair<string, string> pack in packs)
        {
            string id = pack.Key;
            if (id == helicopter_pack_loading_id)
                continue;
            if (root.Find(id) == null)
            {
                var slot = new GameObject(id);
                slot.transform.SetParent(root, false);
                slot.SetActive(false);
                added.Add(id);
            }
            else if (helicopter_pack_stamps.TryGetValue(id, out string stamp) && stamp == Helicopter_Packs_Stamp(pack.Value))
            {
                continue;
            }
            else
            {
                changed.Add(id);
            }
            helicopter_packs_failed.Remove(id);
            Helicopter_Packs_Prepare_Default_Parameter_Files(id, default_full_parameter_file);
            if (id == helicopter_name && helicopter_pack_slots.ContainsKey(id))
            {
                Helicopter_Packs_Release(null);
                reload = true;
            }
        }

        if (helicopter_name != null)
        {
            int index = Helicopter_Packs_Index_Of(helicopter_name);
            if (index >= 0)
            {
                active_helicopter_id = index;
            }
            else
            {
                // the shown helicopter has no slot any more
                active_helicopter_id = Mathf.Max(Helicopter_Packs_Index_Of(helicopter_packs_default_id), 0);
                reload = true;
            }
        }

        if (added.Count + removed.Count + changed.Count > 0)
            UnityEngine.Debug.Log("[HelicopterPack] packs scanned again: added " + Helicopter_Packs_List_Text(added) + ", removed " +
                Helicopter_Packs_List_Text(removed) + ", changed " + Helicopter_Packs_List_Text(changed));
        if (reload && helicopter_pack_loading_id == null)
            Helicopter_Packs_Reload_Helicopter();
    }

    static string Helicopter_Packs_List_Text(List<string> ids)
    {
        return ids.Count == 0 ? "-" : string.Join(", ", ids);
    }
    // ##################################################################################



    // ##################################################################################
    // "Remove" at helicopters with a downloaded pack (call before Helicopter_Packs_Catalog_Setup_Update_Button: it renames "Button Download")
    // ##################################################################################
    void Helicopter_Packs_Setup_Remove_Button(GameObject prefab_instance, string id)
    {
        if (!Directory.Exists(Path.Combine(HelicopterPackLocator.Downloaded_Root, id)))
            return;
        Transform template = prefab_instance.transform.Find("Button Download");
        if (template == null)
            return;
        GameObject copy = Instantiate(template.gameObject, prefab_instance.transform, false);
        copy.name = "Button Remove " + id;
        copy.SetActive(true);
        // between the "Download"/"Update" button and the "Favourite" label, in the row of the "Download"/"Update" button
        var rect = (RectTransform)copy.transform;
        rect.anchoredPosition = new Vector2(-294, rect.anchoredPosition.y);
        rect.sizeDelta = new Vector2(92, rect.sizeDelta.y);
        Text text = copy.GetComponentInChildren<Text>();
        text.resizeTextForBestFit = true;
        text.resizeTextMaxSize = text.fontSize;
        text.text = helicopter_packs_remove_text;
        Button button = copy.GetComponent<Button>();
        button.onClick.RemoveAllListeners();
        button.interactable = helicopter_pack_loading_id != id && !helicopter_pack_download_queue.Contains(id);
        float confirm_until = -1;
        button.onClick.AddListener(() =>
        {
            // two clicks: nothing is deleted by a single click
            if (Time.unscaledTime > confirm_until)
            {
                confirm_until = Time.unscaledTime + helicopter_packs_remove_confirm_seconds;
                text.text = helicopter_packs_remove_confirm_text;
                StartCoroutine(Helicopter_Packs_Remove_Confirm_Timeout(text));
                return;
            }
            Helicopter_Packs_Remove(id);
        });
    }

    IEnumerator Helicopter_Packs_Remove_Confirm_Timeout(Text text)
    {
        yield return new WaitForSecondsRealtime(helicopter_packs_remove_confirm_seconds);
        if (text != null && text.text == helicopter_packs_remove_confirm_text)
            text.text = helicopter_packs_remove_text;
    }

    void Helicopter_Packs_Remove(string id)
    {
        if (helicopter_pack_loading_id == id || helicopter_pack_download_queue.Contains(id))
            return;
        // the shown helicopter releases its pack first (its files may be open, e.g. setup textures)
        bool shown = helicopter_pack_slots.ContainsKey(id);
        if (shown)
            Helicopter_Packs_Release(null);
        string folder = Path.Combine(HelicopterPackLocator.Downloaded_Root, id);
        try
        {
            HelicopterPackInstaller.Remove(id, HelicopterPackLocator.Downloaded_Root, Path.Combine(HelicopterPackLocator.Download_Work_Root, "trash"));
        }
        catch (System.Exception e)
        {
            UnityEngine.Debug.LogWarning("[HelicopterPack] " + folder + " not removed: " + e.Message);
            Native_Show_Message("The helicopter " + id + " could not be removed: " + e.Message, 10);
            if (shown)
                Helicopter_Packs_Reload_Helicopter();
            return;
        }
        UnityEngine.Debug.Log("[HelicopterPack] " + folder + " removed");
        // a built-in pack of this id counts as changed: its default parameter files are prepared again
        helicopter_pack_stamps.Remove(id);
        Helicopter_Packs_Rescan(shown && helicopter_name == id);
        string built_in = HelicopterPackLocator.Find_Pack_Folder(id);
        Native_Show_Message("The downloaded helicopter " + id + " is removed" +
            (built_in != null ? ", the built-in version " + HelicopterPackLocator.Manifest_Version(built_in) + " is used again" : "") +
            ". Your parameter files are kept.", 8);
        if (ui_helicopter_selection_menu_flag)
            UI_Update_Helicopter_Or_Scenery_Selection_Panel_UI(Ui_Selection_Type.helicopter, ui_helicopter_selection);
    }
    // ##################################################################################



    // ##################################################################################
    // last entry of the helicopter selection: where the packs are
    // ##################################################################################
    void Helicopter_Packs_Add_Folders_Entry(UI_Helicopter_Or_Scenery_Selection ui_selection)
    {
        GameObject prefab_instance = Instantiate_Selection_Element_Prefab(ui_selection, ref helicopter__prefabs_vertical_position_on_scroll_view_ui);
        Image image = Helicopter_Packs_Catalog_Setup_Element(prefab_instance, new stru_selection_content
        {
            name = "Helicopter folders",
            author = "",
            date = "",
            version = "",
            info = "Downloaded helicopters: " + HelicopterPackLocator.Downloaded_Root + "\nBuilt-in helicopters: " + HelicopterPackLocator.Built_In_Root +
                "\nHelicopter packs copied into these folders appear when this list is opened again.",
        });
        image.gameObject.SetActive(false);
        Helicopter_Packs_Setup_Folder_Button(prefab_instance.transform.Find("Button Download"), "Open downloads folder", HelicopterPackLocator.Downloaded_Root);
        Helicopter_Packs_Setup_Folder_Button(prefab_instance.transform.Find("Button Open Link"), "Open built-in folder", HelicopterPackLocator.Built_In_Root);
    }

    void Helicopter_Packs_Setup_Folder_Button(Transform button_transform, string label, string folder)
    {
        if (button_transform == null)
            return;
        button_transform.gameObject.SetActive(true);
        Text text = button_transform.GetComponentInChildren<Text>();
        text.resizeTextForBestFit = true;
        text.resizeTextMaxSize = text.fontSize;
        text.text = label;
        Button button = button_transform.GetComponent<Button>();
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(() => Helicopter_Packs_Open_Folder(folder));
    }

    static void Helicopter_Packs_Open_Folder(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            Application.OpenURL(new System.Uri(folder).AbsoluteUri);
        }
        catch (System.Exception e)
        {
            UnityEngine.Debug.LogWarning("[HelicopterPack] folder " + folder + " not opened: " + e.Message);
        }
    }
    // ##################################################################################
}
