using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using HoverHere.HelicopterPack;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

// ##################################################################################
// Downloadable helicopter packs (HELICOPTER_PACK_SPEC.md, chapter 10). The catalog (StreamingAssets/Helicopters/catalog.xml, the copy cached
// from the last download and the copy on GitHub; the newest wins) lists the pack zips of the GitHub releases. The helicopter selection shows
// "Download all", a "Download" button at every helicopter that is not installed and "Update" at installed helicopters with a newer version
// in the catalog. Downloads run one after another: zip -> size and SHA-256 check -> unpack into a staging folder (worker thread) -> swap into
// <persistentDataPath>/Helicopters/<id>/ -> new slot and default parameter files; the shown helicopter is loaded again if its pack changed.
// At start-up a message names the helicopters that can be downloaded (once per helicopter).
// ##################################################################################
public partial class Helicopter_Main : Helicopter_TimestepModel
{
    const string helicopter_catalog_url = "https://raw.githubusercontent.com/zulugithub/HoverHere/master/HoverHere/Assets/StreamingAssets/Helicopters/catalog.xml";
    // -helicopter-catalog <url>: another catalog (tests, e.g. file:///C:/temp/catalog.xml); -helicopter-catalog none: the catalog is not downloaded
    const string helicopter_catalog_command_line_flag = "-helicopter-catalog";
    const string helicopter_catalog_offered_key = "helicopter_catalog_offered_ids";
    const string helicopter_catalog_download_all = "__all__";

    HelicopterPackCatalog helicopter_pack_catalog = null;
    readonly List<string> helicopter_pack_download_queue = new List<string>();
    readonly Dictionary<string, string> helicopter_pack_download_status = new Dictionary<string, string>(); // id -> text of its download button
    bool helicopter_pack_download_running = false;
    readonly Dictionary<string, Texture2D> helicopter_pack_catalog_previews = new Dictionary<string, Texture2D>();
    readonly HashSet<string> helicopter_pack_catalog_previews_requested = new HashSet<string>();
    readonly HashSet<string> helicopter_pack_catalog_logged = new HashSet<string>();

    static string Helicopter_Packs_Catalog_Cache_Path => Path.Combine(HelicopterPackLocator.Download_Work_Root, HelicopterPackCatalog.file_name);



    // ##################################################################################
    // start-up (after the slots are created): local catalogs at once, the catalog on GitHub in the background
    // ##################################################################################
    void Helicopter_Packs_Catalog_Start()
    {
        HelicopterPackInstaller.Clean(Path.Combine(HelicopterPackLocator.Download_Work_Root, "staging"));
        HelicopterPackInstaller.Clean(Path.Combine(HelicopterPackLocator.Download_Work_Root, "trash"));

        HelicopterPackCatalog built_in = HelicopterPackCatalog.Load(Path.Combine(HelicopterPackLocator.Built_In_Root, HelicopterPackCatalog.file_name), out string error);
        if (error != null)
            UnityEngine.Debug.LogWarning("[HelicopterPack] catalog not used: " + error);
        HelicopterPackCatalog cached = HelicopterPackCatalog.Load(Helicopter_Packs_Catalog_Cache_Path, out error);
        if (error != null)
            UnityEngine.Debug.LogWarning("[HelicopterPack] catalog not used: " + error);
        helicopter_pack_catalog = HelicopterPackCatalog.Newer(built_in, cached);

        string url = Helicopter_Packs_Catalog_Url();
        if (url != null)
            StartCoroutine(Helicopter_Packs_Catalog_Fetch(url));
        else
            StartCoroutine(Helicopter_Packs_Catalog_Offer());
    }

    static string Helicopter_Packs_Catalog_Url()
    {
        string[] arguments = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < arguments.Length - 1; i++)
        {
            if (arguments[i] == helicopter_catalog_command_line_flag)
                return arguments[i + 1] == "none" ? null : arguments[i + 1];
        }
        return helicopter_catalog_url;
    }

    IEnumerator Helicopter_Packs_Catalog_Fetch(string url)
    {
        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            request.timeout = 20;
            yield return request.SendWebRequest();
            if (this == null)
                yield break;
            if (request.result != UnityWebRequest.Result.Success)
            {
                UnityEngine.Debug.Log("[HelicopterPack] catalog " + url + " not downloaded (" + request.error + "), the local catalog is used");
            }
            else
            {
                string text = request.downloadHandler.text;
                try
                {
                    HelicopterPackCatalog remote = HelicopterPackCatalog.Parse(text);
                    if (HelicopterPackCatalog.Newer(helicopter_pack_catalog, remote) == remote)
                    {
                        helicopter_pack_catalog = remote;
                        Directory.CreateDirectory(HelicopterPackLocator.Download_Work_Root);
                        File.WriteAllText(Helicopter_Packs_Catalog_Cache_Path, text);
                    }
                }
                catch (System.Exception e)
                {
                    UnityEngine.Debug.LogWarning("[HelicopterPack] catalog " + url + " not used: " + (e.InnerException != null ? e.InnerException.Message : e.Message));
                }
            }
        }
        if (ui_helicopter_selection_menu_flag)
            UI_Update_Helicopter_Or_Scenery_Selection_Panel_UI(Ui_Selection_Type.helicopter, ui_helicopter_selection);
        yield return Helicopter_Packs_Catalog_Offer();
    }

    // once the first helicopter is shown: the message names helicopters of the catalog that are not installed and were not named before
    IEnumerator Helicopter_Packs_Catalog_Offer()
    {
        float until = Time.unscaledTime + 120;
        while ((helicopter_pack_loading_id != null || !helicopter_model_ready) && Time.unscaledTime < until)
            yield return null;

        List<HelicopterPackCatalogEntry> installable = Helicopter_Packs_Catalog_Installable();
        var offered = new HashSet<string>(PlayerPrefs.GetString(helicopter_catalog_offered_key, "").Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries));
        if (!installable.Exists(entry => !offered.Contains(entry.id)))
            yield break;
        Native_Show_Message(installable.Count + (installable.Count == 1 ? " helicopter" : " helicopters") + " can be downloaded (about " +
            Helicopter_Packs_Catalog_Size_Text(installable) + "): open the helicopter selection (hold H) and press \"Download all\" or \"Download\".", 15);
        foreach (HelicopterPackCatalogEntry entry in installable)
            offered.Add(entry.id);
        PlayerPrefs.SetString(helicopter_catalog_offered_key, string.Join(",", offered));
        PlayerPrefs.Save();
    }
    // ##################################################################################



    // ##################################################################################
    // what the catalog offers
    // ##################################################################################
    bool Helicopter_Packs_Catalog_Usable(HelicopterPackCatalogEntry entry)
    {
        string reason = entry.Incompatibility(Application.version);
        if (reason == null)
            return true;
        if (helicopter_pack_catalog_logged.Add(entry.id + " " + entry.version))
            UnityEngine.Debug.Log("[HelicopterPack] catalog entry " + entry.id + " " + entry.version + " is not offered: " + reason);
        return false;
    }

    /// <summary>Helicopters of the catalog without a pack that this HoverHere can load.</summary>
    List<HelicopterPackCatalogEntry> Helicopter_Packs_Catalog_Installable()
    {
        var entries = new List<HelicopterPackCatalogEntry>();
        if (helicopter_pack_catalog == null)
            return entries;
        SortedDictionary<string, string> packs = HelicopterPackLocator.Enumerate_Packs();
        foreach (HelicopterPackCatalogEntry entry in helicopter_pack_catalog.helicopters)
        {
            if (!packs.ContainsKey(entry.id) && Helicopter_Packs_Catalog_Usable(entry))
                entries.Add(entry);
        }
        return entries;
    }

    /// <summary>The catalog entry with a newer version than the installed pack in pack_folder, else null.</summary>
    HelicopterPackCatalogEntry Helicopter_Packs_Catalog_Update(string id, string pack_folder)
    {
        HelicopterPackCatalogEntry entry = helicopter_pack_catalog?.Entry(id);
        if (entry == null || pack_folder == null ||
            HelicopterPackCatalog.Compare_Versions(entry.version, HelicopterPackLocator.Manifest_Version(pack_folder)) <= 0)
            return null;
        return Helicopter_Packs_Catalog_Usable(entry) ? entry : null;
    }

    static string Helicopter_Packs_Catalog_Size_Text(List<HelicopterPackCatalogEntry> entries)
    {
        long bytes = 0;
        foreach (HelicopterPackCatalogEntry entry in entries)
            bytes += entry.zip_size;
        return new HelicopterPackCatalogEntry { zip_size = bytes }.Size_Text();
    }
    // ##################################################################################



    // ##################################################################################
    // helicopter selection (UI_Update_Helicopter_Or_Scenery_Selection_Panel_UI): "Download all" first, "Update" at installed helicopters,
    // the helicopters that are not installed last (preview faded, no "Select")
    // ##################################################################################
    void Helicopter_Packs_Catalog_Add_Download_All_Entry(UI_Helicopter_Or_Scenery_Selection ui_selection)
    {
        List<HelicopterPackCatalogEntry> installable = Helicopter_Packs_Catalog_Installable();
        if (installable.Count < 2)
            return;
        GameObject prefab_instance = Instantiate_Selection_Element_Prefab(ui_selection, ref helicopter__prefabs_vertical_position_on_scroll_view_ui);
        Helicopter_Packs_Catalog_Setup_Element(prefab_instance, new stru_selection_content
        {
            name = "Download all helicopters",
            author = "",
            date = "",
            version = "",
            info = installable.Count + " helicopters are available for download (about " + Helicopter_Packs_Catalog_Size_Text(installable) + "). They are installed in " + HelicopterPackLocator.Downloaded_Root + ".",
        });
        Helicopter_Packs_Catalog_Setup_Download_Button(prefab_instance, helicopter_catalog_download_all, "Download all (" + Helicopter_Packs_Catalog_Size_Text(installable) + ")", () =>
        {
            foreach (HelicopterPackCatalogEntry entry in Helicopter_Packs_Catalog_Installable())
                Helicopter_Packs_Download(entry.id);
        });
    }

    void Helicopter_Packs_Catalog_Setup_Update_Button(GameObject prefab_instance, string id, string pack_folder)
    {
        HelicopterPackCatalogEntry entry = Helicopter_Packs_Catalog_Update(id, pack_folder);
        if (entry != null)
            Helicopter_Packs_Catalog_Setup_Download_Button(prefab_instance, id, "Update to " + entry.version + " (" + entry.Size_Text() + ")", () => Helicopter_Packs_Download(id));
    }

    void Helicopter_Packs_Catalog_Add_Entries(UI_Helicopter_Or_Scenery_Selection ui_selection)
    {
        foreach (HelicopterPackCatalogEntry entry in Helicopter_Packs_Catalog_Installable())
        {
            if (ui_selection.ui_toggle_show_only_favourites.isOn)
                continue;
            GameObject prefab_instance = Instantiate_Selection_Element_Prefab(ui_selection, ref helicopter__prefabs_vertical_position_on_scroll_view_ui);
            var defaults = new stru_selection_content();
            Image image = Helicopter_Packs_Catalog_Setup_Element(prefab_instance, new stru_selection_content
            {
                name = string.IsNullOrEmpty(entry.name) ? entry.id : entry.name,
                author = string.IsNullOrEmpty(entry.author) ? defaults.author : entry.author,
                date = string.IsNullOrEmpty(entry.date) ? defaults.date : entry.date,
                version = string.IsNullOrEmpty(entry.version) ? defaults.version : entry.version,
                info = string.IsNullOrEmpty(entry.info) ? defaults.info : entry.info,
                homepagelink = string.IsNullOrEmpty(entry.homepagelink) ? defaults.homepagelink : entry.homepagelink,
            });
            image.name = "Image Catalog " + entry.id;
            Texture2D preview = Helicopter_Packs_Catalog_Preview(entry);
            if (preview != null)
                image.sprite = Sprite.Create(preview, new Rect(0, 0, preview.width, preview.height), new Vector2(0, 0), 1);
            string id = entry.id;
            Helicopter_Packs_Catalog_Setup_Download_Button(prefab_instance, id, "Download (" + entry.Size_Text() + ")", () => Helicopter_Packs_Download(id));
        }
    }

    // texts of an element that cannot be selected (faded image, no favourite); returns its image
    Image Helicopter_Packs_Catalog_Setup_Element(GameObject prefab_instance, stru_selection_content content)
    {
        prefab_instance.transform.Find("Toggle_Favourite").gameObject.SetActive(false);
        Transform favourite_text = prefab_instance.transform.Find("Text_Favourite");
        if (favourite_text != null)
            favourite_text.gameObject.SetActive(false);
        prefab_instance.transform.Find("Button Select").gameObject.SetActive(false);
        prefab_instance.transform.Find("Text_Name").GetComponent<Text>().text = content.name;
        prefab_instance.transform.Find("Text_Author").GetComponent<Text>().text = content.author;
        prefab_instance.transform.Find("Text_Date").GetComponent<Text>().text = content.date;
        prefab_instance.transform.Find("Text_Version").GetComponent<Text>().text = content.version;
        prefab_instance.transform.Find("Text_Info").GetComponent<Text>().text = content.info;
        Button open_link_button = prefab_instance.transform.Find("Button Open Link").GetComponent<Button>();
        open_link_button.gameObject.SetActive(content.homepagelink != "-");
        if (content.homepagelink != "-")
            open_link_button.onClick.AddListener(delegate { Application.OpenURL(content.homepagelink); });
        Image image = prefab_instance.transform.Find("Image").GetComponent<Image>();
        Color color = image.color;
        color.a = 0.2f;
        image.color = color;
        return image;
    }

    void Helicopter_Packs_Catalog_Setup_Download_Button(GameObject prefab_instance, string id, string text, UnityEngine.Events.UnityAction on_click)
    {
        Button button = prefab_instance.transform.Find("Button Download").GetComponent<Button>();
        button.name = "Button Download " + id;
        button.gameObject.SetActive(true);
        button.onClick.AddListener(on_click);
        button.GetComponentInChildren<Text>().text = text;
        Helicopter_Packs_Show_Download_Status(id);
    }

    // the download buttons show the state of queued and running downloads (the list is rebuilt often: buttons are found by name)
    void Helicopter_Packs_Show_Download_Status(string id)
    {
        if (ui_helicopter_selection.ui_scroll_view_content == null)
            return;
        bool all = id == helicopter_catalog_download_all;
        helicopter_pack_download_status.TryGetValue(id, out string status);
        if (all && helicopter_pack_download_queue.Count > 0)
            status = "Downloading (" + helicopter_pack_download_queue.Count + " left)";
        if (status == null)
            return;
        foreach (Transform element in ui_helicopter_selection.ui_scroll_view_content)
        {
            Transform button = element.Find("Button Download " + id);
            if (button == null)
                continue;
            button.GetComponentInChildren<Text>().text = status;
            button.GetComponent<Button>().interactable = !all && !helicopter_pack_download_queue.Contains(id);
        }
    }

    void Helicopter_Packs_Set_Download_Status(string id, string status)
    {
        if (status == null)
            helicopter_pack_download_status.Remove(id);
        else
            helicopter_pack_download_status[id] = status;
        Helicopter_Packs_Show_Download_Status(id);
        Helicopter_Packs_Show_Download_Status(helicopter_catalog_download_all);
    }

    // preview of a helicopter that is not installed: from the cache folder, else downloaded once (the element's image is set when it arrives)
    Texture2D Helicopter_Packs_Catalog_Preview(HelicopterPackCatalogEntry entry)
    {
        string key = entry.id + "_" + entry.version;
        if (helicopter_pack_catalog_previews.TryGetValue(key, out Texture2D texture))
            return texture;
        string path = Path.Combine(HelicopterPackLocator.Download_Work_Root, "previews", key + ".jpg");
        if (File.Exists(path))
        {
            texture = new Texture2D(2, 2, TextureFormat.RGB24, false);
            if (texture.LoadImage(File.ReadAllBytes(path), true))
            {
                helicopter_pack_catalog_previews[key] = texture;
                return texture;
            }
            Destroy(texture);
        }
        if (!string.IsNullOrEmpty(entry.preview_url) && helicopter_pack_catalog_previews_requested.Add(key))
            StartCoroutine(Helicopter_Packs_Catalog_Fetch_Preview(entry, key, path));
        return null;
    }

    IEnumerator Helicopter_Packs_Catalog_Fetch_Preview(HelicopterPackCatalogEntry entry, string key, string path)
    {
        using (UnityWebRequest request = UnityWebRequest.Get(entry.preview_url))
        {
            request.timeout = 30;
            yield return request.SendWebRequest();
            if (this == null || request.result != UnityWebRequest.Result.Success)
                yield break;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, request.downloadHandler.data);
            }
            catch (System.Exception e)
            {
                UnityEngine.Debug.LogWarning("[HelicopterPack] preview of " + entry.id + " not stored: " + e.Message);
                yield break;
            }
        }
        Texture2D preview = Helicopter_Packs_Catalog_Preview(entry);
        if (preview == null || ui_helicopter_selection.ui_scroll_view_content == null)
            yield break;
        foreach (Transform element in ui_helicopter_selection.ui_scroll_view_content)
        {
            Transform image = element.Find("Image Catalog " + entry.id);
            if (image != null)
                image.GetComponent<Image>().sprite = Sprite.Create(preview, new Rect(0, 0, preview.width, preview.height), new Vector2(0, 0), 1);
        }
    }
    // ##################################################################################



    // ##################################################################################
    // downloads, one after another
    // ##################################################################################
    void Helicopter_Packs_Download(string id)
    {
        if (helicopter_pack_download_queue.Contains(id) || helicopter_pack_catalog?.Entry(id) == null)
            return;
        helicopter_pack_download_queue.Add(id);
        Helicopter_Packs_Set_Download_Status(id, "Waiting ...");
        if (!helicopter_pack_download_running)
            StartCoroutine(Helicopter_Packs_Download_Queue());
    }

    IEnumerator Helicopter_Packs_Download_Queue()
    {
        helicopter_pack_download_running = true;
        while (helicopter_pack_download_queue.Count > 0 && this != null)
        {
            string id = helicopter_pack_download_queue[0];
            HelicopterPackCatalogEntry entry = helicopter_pack_catalog?.Entry(id);
            if (entry != null)
                yield return Helicopter_Packs_Download_Pack(entry);
            helicopter_pack_download_queue.Remove(id);
            Helicopter_Packs_Show_Download_Status(id);
            Helicopter_Packs_Show_Download_Status(helicopter_catalog_download_all);
        }
        helicopter_pack_download_running = false;
        if (this != null && ui_helicopter_selection_menu_flag)
            UI_Update_Helicopter_Or_Scenery_Selection_Panel_UI(Ui_Selection_Type.helicopter, ui_helicopter_selection);
    }

    IEnumerator Helicopter_Packs_Download_Pack(HelicopterPackCatalogEntry entry)
    {
        string id = entry.id;
        string work = HelicopterPackLocator.Download_Work_Root;
        string zip = Path.Combine(work, id + ".zip");
        string staging = Path.Combine(work, "staging", id);
        Directory.CreateDirectory(work);
        UnityEngine.Debug.Log("[HelicopterPack] downloading " + id + " " + entry.version + " from " + entry.zip_url);

        using (var request = new UnityWebRequest(entry.zip_url, UnityWebRequest.kHttpVerbGET, new DownloadHandlerFile(zip) { removeFileOnAbort = true }, null))
        {
            UnityWebRequestAsyncOperation operation = request.SendWebRequest();
            while (!operation.isDone)
            {
                Helicopter_Packs_Set_Download_Status(id, Mathf.Max(0, request.downloadProgress * 100).ToString("0") + " %");
                yield return new WaitForSecondsRealtime(0.2f);
                if (this == null)
                {
                    request.Abort();
                    yield break;
                }
            }
            if (request.result != UnityWebRequest.Result.Success)
            {
                Helicopter_Packs_Download_Failed(entry, "the download failed: " + request.error);
                Helicopter_Packs_Delete_File(zip);
                yield break;
            }
        }

        // size, SHA-256 and unpacking on a worker thread
        Helicopter_Packs_Set_Download_Status(id, "Installing ...");
        Task<string> unpack = Task.Run(() =>
        {
            string error = HelicopterPackInstaller.Verify(zip, entry.zip_size, entry.zip_sha256);
            if (error != null)
                throw new InvalidDataException(error);
            return HelicopterPackInstaller.Extract(zip, id, staging);
        });
        while (!unpack.IsCompleted)
            yield return null;
        Helicopter_Packs_Delete_File(zip);
        if (this == null)
            yield break;
        if (unpack.IsFaulted)
        {
            System.Exception e = unpack.Exception.InnerException ?? unpack.Exception;
            Helicopter_Packs_Download_Failed(entry, e.Message);
            HelicopterPackInstaller.Clean(staging);
            yield break;
        }

        // a pack that loads is not replaced; the shown helicopter releases its pack first (its files may be read again, e.g. setup textures)
        while (helicopter_pack_loading_id == id)
            yield return null;
        bool shown = helicopter_pack_slots.ContainsKey(id);
        if (shown)
            Helicopter_Packs_Release(null);
        try
        {
            HelicopterPackInstaller.Swap(unpack.Result, id, HelicopterPackLocator.Downloaded_Root, Path.Combine(work, "trash"));
        }
        catch (System.Exception e)
        {
            Helicopter_Packs_Download_Failed(entry, "the pack could not be installed: " + e.Message);
            HelicopterPackInstaller.Clean(staging);
            if (shown)
                Helicopter_Packs_Reload_Helicopter();
            yield break;
        }
        HelicopterPackInstaller.Clean(staging);
        Helicopter_Packs_Installed(entry, shown);
    }

    void Helicopter_Packs_Download_Failed(HelicopterPackCatalogEntry entry, string reason)
    {
        UnityEngine.Debug.LogWarning("[HelicopterPack] " + entry.id + " " + entry.version + " not installed: " + reason);
        Native_Show_Message("The helicopter " + entry.id + " could not be downloaded: " + reason, 10);
        Helicopter_Packs_Set_Download_Status(entry.id, "Failed, try again");
    }

    static void Helicopter_Packs_Delete_File(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (System.Exception) { }
    }

    // a new pack gets its slot (at the end: the indices of the other slots stay) and its default parameter files
    void Helicopter_Packs_Installed(HelicopterPackCatalogEntry entry, bool reload)
    {
        string id = entry.id;
        UnityEngine.Debug.Log("[HelicopterPack] " + id + " " + entry.version + " installed in " + Path.Combine(HelicopterPackLocator.Downloaded_Root, id));
        helicopter_packs_failed.Remove(id);
        Helicopter_Packs_Set_Download_Status(id, null);
        if (helicopters_available.transform.Find(id) == null)
        {
            var slot = new GameObject(id);
            slot.transform.SetParent(helicopters_available.transform, false);
            slot.SetActive(false);
        }
        Helicopter_Packs_Prepare_Default_Parameter_Files(id, Path.Combine(folder_saved_parameter_for_transmitter_and_helicopter, "default_parameter.xml"));
        if (reload)
            Helicopter_Packs_Reload_Helicopter();
        else if (helicopter_pack_loading_id == null)
            Native_Show_Message("The helicopter " + (string.IsNullOrEmpty(entry.name) ? id : entry.name) + " " + entry.version + " is installed.", 5);
        if (ui_helicopter_selection_menu_flag)
            UI_Update_Helicopter_Or_Scenery_Selection_Panel_UI(Ui_Selection_Type.helicopter, ui_helicopter_selection);
    }
    // ##################################################################################



    void Helicopter_Packs_Catalog_Destroy()
    {
        foreach (Texture2D texture in helicopter_pack_catalog_previews.Values)
        {
            if (texture != null)
                Destroy(texture);
        }
        helicopter_pack_catalog_previews.Clear();
    }
}
