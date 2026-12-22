using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Newtonsoft.Json;
using System.Linq;
using System;

public class AvatarLibraryMenu : MonoBehaviour
{
    [Header("Default Model")]
    public GameObject defaultAvatarPrefab;
    public Texture2D defaultAvatarThumbnail;
    public string defaultAvatarDisplayName = "Zome";
    public string defaultAvatarAuthor = "Yorshka";
    public string defaultAvatarVersion = "1.0";
    public string defaultAvatarFileType = "Built-in";


    [Header("UI References")]
    public GameObject avatarItemPrefab;
    public GameObject avatarItemPrefabDLC;
    public Transform contentParent;
    public GameObject libraryPanel;

    [Header("DLC Avatars")]
    public List<DLCEntry> dlcAvatars = new List<DLCEntry>();

    private Coroutine liveUpdateRoutine;
    [SerializeField] private float liveUpdateInterval = 3f;


    private string avatarsJsonPath => Path.Combine(Application.persistentDataPath, "avatars.json");
    private string thumbnailsFolder => Path.Combine(Application.persistentDataPath, "Thumbnails");

    private List<AvatarEntry> avatarEntries = new List<AvatarEntry>();

    [System.Serializable]
    public class DLCEntry
    {
        public GameObject prefab;
        public string displayName;
        public string author;
        public string version;
        public string fileType;
        public Texture2D thumbnail;
    }

    [System.Serializable]
    public class AvatarEntry
    {
        public string displayName;
        public string author;
        public string version;
        public string fileType;
        public string filePath;
        public string thumbnailPath;
        public int polygonCount;
        public bool isSteamWorkshop = false;
        public ulong steamFileId = 0;
        public bool isNSFW = false;

        public bool isOwner = false;
    }


    private void Start()
    {
        if (!Directory.Exists(thumbnailsFolder))
            Directory.CreateDirectory(thumbnailsFolder);

        LoadAvatarList();
        RefreshUI();
    }

    public void OpenLibrary()
    {
        libraryPanel.SetActive(true);
        
        if (liveUpdateRoutine != null) StopCoroutine(liveUpdateRoutine);
    }

    public void CloseLibrary()
    {
        libraryPanel.SetActive(false);
        if (liveUpdateRoutine != null) { StopCoroutine(liveUpdateRoutine); liveUpdateRoutine = null; }
    }

    private void LoadAvatarList()
    {
        avatarEntries.Clear();

        if (File.Exists(avatarsJsonPath))
        {
            try
            {
                string json = File.ReadAllText(avatarsJsonPath);
                avatarEntries = JsonConvert.DeserializeObject<List<AvatarEntry>>(json);
            }
            catch (System.Exception e)
            {
                Debug.LogError("[AvatarLibraryMenu] Failed to load avatars.json: " + e.Message);
            }
        }

        try
        {
            string workshopDir = Path.GetFullPath(Path.Combine(Application.persistentDataPath, "Steam Workshop"));
            bool changed = false;

            foreach (var e in avatarEntries)
            {
                if (!e.isOwner)
                {
                    string full = string.IsNullOrEmpty(e.filePath) ? "" : Path.GetFullPath(e.filePath);
                    bool isLocal = !string.IsNullOrEmpty(full) && File.Exists(full) &&
                                   !full.StartsWith(workshopDir, StringComparison.OrdinalIgnoreCase);

                    if (!e.isSteamWorkshop && e.steamFileId == 0 && isLocal)
                    {
                        e.isOwner = true;
                        changed = true;
                    }
                }
            }

            if (changed)
            {
                string newJson = JsonConvert.SerializeObject(avatarEntries, Formatting.Indented);
                File.WriteAllText(avatarsJsonPath, newJson);
            }
        }
        catch { }
    }


    private void RefreshUI()
    {
        foreach (Transform child in contentParent)
            Destroy(child.gameObject);
        if (defaultAvatarPrefab != null)
        {
            GameObject item = Instantiate(
                avatarItemPrefabDLC != null ? avatarItemPrefabDLC : avatarItemPrefab,
                contentParent
            );
            PrepareItemLayout(item);
            SetupDefaultAvatarItem(item);
        }

        foreach (var dlc in dlcAvatars)
        {
            if (dlc.prefab == null) continue;
            GameObject item = Instantiate(avatarItemPrefabDLC != null ? avatarItemPrefabDLC : avatarItemPrefab, contentParent);
            PrepareItemLayout(item);
            SetupDLCItem(item, dlc);
        }
        foreach (var entry in avatarEntries)
        {
            GameObject item = Instantiate(avatarItemPrefab, contentParent);
            PrepareItemLayout(item);
            SetupAvatarItem(item, entry);
        }
    }


    private static void PrepareItemLayout(GameObject item)
    {
        if (item == null) return;
        var le = item.GetComponent<LayoutElement>();
        if (le == null) le = item.AddComponent<LayoutElement>();
        le.preferredHeight = 164f;
        le.minHeight = 164f;
        le.flexibleHeight = 0f;

        // Hide legacy decorations and secondary controls that would clutter the
        // slim card layout (uploads, error overlays, progress bars, glow, remove).
        foreach (var n in new[] { "Glow", "UploadBar", "Uploading", "Upload", "Remove", "ErrorText", "Background" })
        {
            var old = item.transform.Find(n);
            if (old != null) old.gameObject.SetActive(false);
        }

        foreach (var t in item.GetComponentsInChildren<TMP_Text>(true))
        {
            if (t == null) continue;
            var f = SettingsLocalization.ChineseTmpFont;
            if (f != null) t.font = f;
            t.fontStyle = FontStyles.Normal;
            t.characterSpacing = 0f;
            t.wordSpacing = 0f;
            t.lineSpacing = 0f;
            t.paragraphSpacing = 0f;
            t.fontSize = 15.5f;
            t.color = new Color(0.64f, 0.70f, 0.84f, 1f);
            t.overflowMode = TextOverflowModes.Ellipsis;
            t.raycastTarget = false;
            t.rectTransform.localScale = Vector3.one;
        }

        var raw = item.transform.Find("RawImage") as RectTransform;
        if (raw != null)
        {
            raw.anchorMin = raw.anchorMax = new Vector2(0f, 0.5f);
            raw.pivot = new Vector2(0.5f, 0.5f);
            raw.anchoredPosition = new Vector2(82f, 0f);
            raw.sizeDelta = new Vector2(124f, 124f);
            raw.localScale = Vector3.one;
            var ri = raw.GetComponent<RawImage>();
            if (ri != null) { ri.color = Color.white; ri.raycastTarget = false; }
        }

        PlaceCardRow(item, "Title", 22f, 46f, 310f, new Color(0.96f, 0.97f, 1f, 1f));
        PlaceCardRow(item, "Author", 15.5f, 18f, 310f, new Color(0.64f, 0.70f, 0.84f, 1f));
        PlaceCardRow(item, "Version", 15.5f, -6f, 310f, new Color(0.64f, 0.70f, 0.84f, 1f));
        PlaceCardRow(item, "File Type", 15.5f, -30f, 310f, new Color(0.64f, 0.70f, 0.84f, 1f));
        PlaceCardRow(item, "Polygons", 15.5f, -54f, 310f, new Color(0.64f, 0.70f, 0.84f, 1f));
        PlaceCardRow(item, "Text (TMP)", 15.5f, 0f, 240f, new Color(0.64f, 0.70f, 0.84f, 1f));

        var btn = item.transform.Find("Button") as RectTransform;
        if (btn != null)
        {
            btn.anchorMin = btn.anchorMax = new Vector2(1f, 0.5f);
            btn.pivot = new Vector2(0.5f, 0.5f);
            btn.anchoredPosition = new Vector2(-74f, 0f);
            btn.sizeDelta = new Vector2(104f, 36f);
            btn.localScale = Vector3.one;
            var bi = btn.GetComponent<Image>();
            if (bi != null)
            {
                bi.material = null;
                bi.sprite = null;
                bi.color = new Color(0.486f, 0.55f, 0.97f, 1f);
                bi.raycastTarget = true;
            }
            var label = btn.Find("Text (TMP)");
            if (label != null)
            {
                var lt = label.GetComponent<TMP_Text>();
                if (lt != null)
                {
                    lt.text = SettingsLocalization.Tr("Load", "加载");
                    lt.fontSize = 17.5f;
                    lt.color = Color.white;
                    lt.alignment = TextAlignmentOptions.Center;
                    lt.overflowMode = TextOverflowModes.Overflow;
                }
            }
        }
    }

    private static void PlaceCardRow(GameObject item, string nodeName, float fontSize, float y, float width, Color color)
    {
        Transform tr = null;
        if (nodeName == "Text (TMP)") tr = item.transform.Find("Button/Text (TMP)");
        else tr = item.transform.Find(nodeName);
        if (tr == null) return;
        var t = tr.GetComponent<TMP_Text>();
        if (t == null) return;
        var rt = tr as RectTransform;
        if (nodeName != "Text (TMP)")
        {
            var rightAnchor = new Vector2(0f, 0.5f);
            rt.anchorMin = rightAnchor;
            rt.anchorMax = rightAnchor;
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(156f, y);
            rt.sizeDelta = new Vector2(width, fontSize + 10f);
            rt.localScale = Vector3.one;
            t.alignment = TextAlignmentOptions.MidlineLeft;
        }
        t.fontSize = fontSize;
        t.color = color;
    }

    private static string DisplayValue(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return value;
        if (value == "Unknown") return SettingsLocalization.Tr("Unknown", "未知");
        if (value == "Built-in") return SettingsLocalization.Tr("Built-in", "内置");
        return value;
    }

    private void SetupDefaultAvatarItem(GameObject item)
    {
        RawImage thumbnail = item.transform.Find("RawImage").GetComponent<RawImage>();
        TMP_Text titleText = item.transform.Find("Title").GetComponent<TMP_Text>();
        TMP_Text authorText = item.transform.Find("Author").GetComponent<TMP_Text>();
        TMP_Text versionText = item.transform.Find("Version").GetComponent<TMP_Text>();
        TMP_Text fileTypeText = item.transform.Find("File Type").GetComponent<TMP_Text>();
        TMP_Text polygonText = item.transform.Find("Polygons")?.GetComponent<TMP_Text>();
        Button loadButton = item.transform.Find("Button").GetComponent<Button>();

        if (thumbnail != null && defaultAvatarThumbnail != null)
            thumbnail.texture = defaultAvatarThumbnail;
        if (titleText != null) titleText.text = SettingsLocalization.Tr("Name: ", "名字: ") + DisplayValue(defaultAvatarDisplayName);
        if (authorText != null) authorText.text = SettingsLocalization.Tr("Author: ", "作者: ") + DisplayValue(defaultAvatarAuthor);
        if (versionText != null) versionText.text = SettingsLocalization.Tr("Version: ", "版本: ") + DisplayValue(defaultAvatarVersion);
        if (fileTypeText != null) fileTypeText.text = SettingsLocalization.Tr("Format: ", "格式: ") + DisplayValue(defaultAvatarFileType);
        if (polygonText != null && defaultAvatarPrefab != null)
        {
            int polyCount = 0;
            foreach (var mesh in defaultAvatarPrefab.GetComponentsInChildren<MeshFilter>(true))
                if (mesh.sharedMesh != null) polyCount += mesh.sharedMesh.triangles.Length / 3;
            foreach (var smr in defaultAvatarPrefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (smr.sharedMesh != null) polyCount += smr.sharedMesh.triangles.Length / 3;
            polygonText.text = SettingsLocalization.Tr("Polygons: ", "多边形: ") + polyCount;
        }
        loadButton.onClick.RemoveAllListeners();
        loadButton.onClick.AddListener(() => {
            var loader = FindFirstObjectByType<VRMLoader>();
            if (loader != null)
                loader.ActivateDefaultModel();
        });
    }




    private void SetupDLCItem(GameObject item, DLCEntry dlc)
    {
        RawImage thumbnail = item.transform.Find("RawImage").GetComponent<RawImage>();
        TMP_Text titleText = item.transform.Find("Title").GetComponent<TMP_Text>();
        TMP_Text authorText = item.transform.Find("Author").GetComponent<TMP_Text>();
        TMP_Text versionText = item.transform.Find("Version").GetComponent<TMP_Text>();
        TMP_Text fileTypeText = item.transform.Find("File Type").GetComponent<TMP_Text>();
        TMP_Text polygonText = item.transform.Find("Polygons")?.GetComponent<TMP_Text>();
        Button loadButton = item.transform.Find("Button").GetComponent<Button>();

        if (titleText != null) titleText.text = SettingsLocalization.Tr("Name: ", "名字: ") + DisplayValue(!string.IsNullOrEmpty(dlc.displayName) ? dlc.displayName : dlc.prefab.name);
        if (authorText != null) authorText.text = SettingsLocalization.Tr("Author: ", "作者: ") + DisplayValue(dlc.author);
        if (versionText != null) versionText.text = SettingsLocalization.Tr("Version: ", "版本: ") + DisplayValue(dlc.version);
        if (fileTypeText != null) fileTypeText.text = SettingsLocalization.Tr("Format: ", "格式: ") + DisplayValue(dlc.fileType);

        int polyCount = 0;
        foreach (var mesh in dlc.prefab.GetComponentsInChildren<MeshFilter>(true))
            if (mesh.sharedMesh != null) polyCount += mesh.sharedMesh.triangles.Length / 3;
        foreach (var smr in dlc.prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (smr.sharedMesh != null) polyCount += smr.sharedMesh.triangles.Length / 3;
        if (polygonText != null) polygonText.text = SettingsLocalization.Tr("Polygons: ", "多边形: ") + polyCount;

        if (thumbnail != null && dlc.thumbnail != null)
        {
            thumbnail.texture = dlc.thumbnail;
        }

        loadButton.onClick.RemoveAllListeners();
        loadButton.onClick.AddListener(() => LoadAvatar(dlc.prefab.name));
    }

    private void SetupAvatarItem(GameObject item, AvatarEntry entry)
    {
        RawImage thumbnail = item.transform.Find("RawImage").GetComponent<RawImage>();
        TMP_Text titleText = item.transform.Find("Title").GetComponent<TMP_Text>();
        TMP_Text authorText = item.transform.Find("Author").GetComponent<TMP_Text>();
        TMP_Text versionText = item.transform.Find("Version").GetComponent<TMP_Text>();
        TMP_Text fileTypeText = item.transform.Find("File Type").GetComponent<TMP_Text>();
        TMP_Text polygonText = item.transform.Find("Polygons")?.GetComponent<TMP_Text>();
        Button loadButton = item.transform.Find("Button").GetComponent<Button>();
        Button removeButton = item.transform.Find("Remove").GetComponent<Button>();
        Button locateButton = item.transform.Find("Locate")?.GetComponent<Button>(); 
        Toggle nsfwToggle = item.transform.Find("NSFW")?.GetComponent<Toggle>();
        if (nsfwToggle != null)
        {
            nsfwToggle.isOn = entry.isNSFW;
            nsfwToggle.onValueChanged.RemoveAllListeners();
            nsfwToggle.onValueChanged.AddListener((val) =>
            {
                entry.isNSFW = val;
                var match = avatarEntries.FirstOrDefault(e => e.filePath == entry.filePath);
                if (match != null)
                {
                    match.isNSFW = val;
                    SaveAvatars();
                }
            });

        }

        if (titleText != null) titleText.text = SettingsLocalization.Tr("Name: ", "名字: ") + DisplayValue(entry.displayName);
        if (authorText != null) authorText.text = SettingsLocalization.Tr("Author: ", "作者: ") + DisplayValue(entry.author);
        if (versionText != null) versionText.text = SettingsLocalization.Tr("Version: ", "版本: ") + DisplayValue(entry.version);
        if (fileTypeText != null) fileTypeText.text = SettingsLocalization.Tr("Format: ", "格式: ") + DisplayValue(entry.fileType);
        if (polygonText != null) polygonText.text = SettingsLocalization.Tr("Polygons: ", "多边形: ") + entry.polygonCount;

        if (thumbnail != null && File.Exists(entry.thumbnailPath))
        {
            byte[] imageBytes = File.ReadAllBytes(entry.thumbnailPath);
            Texture2D tex = new Texture2D(2, 2);
            tex.LoadImage(imageBytes);
            thumbnail.texture = tex;
        }

        loadButton.onClick.RemoveAllListeners();
        loadButton.onClick.AddListener(() => LoadAvatar(entry.filePath));
        var holdHandler = removeButton.GetComponent<DeleteButtonHoldHandler>();
        if (holdHandler == null)
            holdHandler = removeButton.gameObject.AddComponent<DeleteButtonHoldHandler>();
        holdHandler.entry = entry;
        holdHandler.labelText = removeButton.GetComponentInChildren<TMP_Text>();
        holdHandler.audioSource = item.GetComponentInChildren<AudioSource>();

        if (locateButton != null) locateButton.gameObject.SetActive(entry.isOwner);
        if (locateButton != null && locateButton.gameObject.activeSelf)
        {
            locateButton.onClick.RemoveAllListeners();
            locateButton.onClick.AddListener(() =>
            {
                Application.OpenURL(Path.GetDirectoryName(entry.filePath));
            });
        }
    }



    private void LoadAvatar(string path)
    {
        var loader = FindFirstObjectByType<VRMLoader>();
        if (loader != null)
        {
            loader.LoadVRM(path);
        }
        else
        {
            Debug.LogError("[AvatarLibraryMenu] VRMLoader not found in scene!");
        }
    }

    public static void AddAvatarToLibrary(string displayName, string author, string version, string fileType, string filePath, Texture2D thumbnail, int polygonCount)
    {
        string avatarsJsonPath = Path.Combine(Application.persistentDataPath, "avatars.json");
        string thumbnailsFolder = Path.Combine(Application.persistentDataPath, "Thumbnails");

        if (!Directory.Exists(thumbnailsFolder))
            Directory.CreateDirectory(thumbnailsFolder);

        List<AvatarEntry> entries = new List<AvatarEntry>();

        if (File.Exists(avatarsJsonPath))
        {
            try
            {
                string json = File.ReadAllText(avatarsJsonPath);
                entries = JsonConvert.DeserializeObject<List<AvatarEntry>>(json);
            }
            catch { }
        }
        if (entries.Exists(e => e.filePath == filePath))
        {
            Debug.Log($"[AvatarLibraryMenu] VRM already exists in library, skipping: {displayName}");
            return;
        }

        string thumbnailFileName = Path.GetFileNameWithoutExtension(filePath) + "_thumb.png";
        string thumbnailPath = Path.Combine(thumbnailsFolder, thumbnailFileName);

        if (thumbnail != null)
        {
            File.WriteAllBytes(thumbnailPath, thumbnail.EncodeToPNG());
        }

        AvatarEntry newEntry = new AvatarEntry
        {
            displayName = displayName,
            author = author,
            version = version,
            fileType = fileType,
            filePath = filePath,
            thumbnailPath = thumbnailPath,
            polygonCount = polygonCount,
            isNSFW = false,


            isOwner = true
        };


        entries.Add(newEntry);

        string newJson = JsonConvert.SerializeObject(entries, Formatting.Indented);
        File.WriteAllText(avatarsJsonPath, newJson);
    }

    public void ReloadAvatars()
    {
        LoadAvatarList();
        RefreshUI();
    }

    private void RemoveAvatar(AvatarEntry entryToRemove)
    {
        string avatarsJsonPath = Path.Combine(Application.persistentDataPath, "avatars.json");

        if (!File.Exists(avatarsJsonPath))
            return;

        List<AvatarEntry> entries = new List<AvatarEntry>();

        try
        {
            string json = File.ReadAllText(avatarsJsonPath);
            entries = JsonConvert.DeserializeObject<List<AvatarEntry>>(json);
        }
        catch { }

        entries = entries.Where(e => e.filePath != entryToRemove.filePath).ToList();

        if (entryToRemove.isSteamWorkshop && File.Exists(entryToRemove.filePath))
        {
            try
            {
                File.Delete(entryToRemove.filePath);
                Debug.Log("[AvatarLibraryMenu] Deleted Workshop model file: " + entryToRemove.filePath);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[AvatarLibraryMenu] Could not delete Workshop model file: " + e.Message);
            }
        }

        if (File.Exists(entryToRemove.thumbnailPath))
        {
            try
            {
                File.Delete(entryToRemove.thumbnailPath);
            }
            catch { }
        }

        string newJson = JsonConvert.SerializeObject(entries, Formatting.Indented);
        File.WriteAllText(avatarsJsonPath, newJson);

        ReloadAvatars();
    }
    private void SaveAvatars()
    {
        string avatarsJsonPath = Path.Combine(Application.persistentDataPath, "avatars.json");
        string newJson = JsonConvert.SerializeObject(avatarEntries, Formatting.Indented);
        File.WriteAllText(avatarsJsonPath, newJson);
    }

}
