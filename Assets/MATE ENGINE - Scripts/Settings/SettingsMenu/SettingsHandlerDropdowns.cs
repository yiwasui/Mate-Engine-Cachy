using UnityEngine;
using TMPro;
using System.Collections.Generic;
using ollama;
using UnityEngine.Localization.Settings;

public class SettingsHandlerDropdowns : MonoBehaviour
{
    public TMP_Dropdown graphicsDropdown;
    public TMP_Dropdown contextLengthDropdown;
    public TMP_Dropdown ollamaModelDropdown;

    [System.Serializable]
    public class ParticleThemeEntry
    {
        public string id = "Standard";
        public string display = "Standard";
    }

    [Header("Particle Theme")]
    public TMP_Dropdown particleDropdown;
    public List<ParticleThemeEntry> particleThemes = new List<ParticleThemeEntry>();

    private readonly int[] contextOptions = { 2048, 4096, 8192, 16384, 32768 };
    private readonly List<string> ollamaModelOptions = new();
    private bool ollamaHasNoModels;

    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
    }

    private void OnLocaleChanged(UnityEngine.Localization.Locale locale)
    {
        RefreshLocalization();
    }

    void Start()
    {
        if (graphicsDropdown != null)
        {
            graphicsDropdown.ClearOptions();
            var qualities = new List<string>();
            for (int i = 0; i < SettingsLocalization.QualityEnglish.Length; i++) qualities.Add(SettingsLocalization.Quality(i));
            graphicsDropdown.AddOptions(qualities);
            graphicsDropdown.onValueChanged.AddListener(OnGraphicsChanged);
        }

        if (contextLengthDropdown != null)
        {
            contextLengthDropdown.ClearOptions();
            var labels = new List<string>();
            foreach (int c in contextOptions) labels.Add($"{c / 1024}K");
            contextLengthDropdown.AddOptions(labels);
            contextLengthDropdown.onValueChanged.AddListener(OnContextChanged);
        }

        if (ollamaModelDropdown != null)
        {
            ollamaModelDropdown.ClearOptions();
        }

        if (particleDropdown != null)
        {
            BuildParticleDropdown();
            particleDropdown.onValueChanged.AddListener(OnParticleChanged);
        }

        LoadSettings();
        ApplySettings(false);
    }

    // The Ollama model list is only needed once the settings page is actually visible. Starting
    // this HTTP request at scene load delayed startup without changing anything on screen.
    private bool ollamaRequested;
    public void EnsureOllamaModels()
    {
        if (ollamaRequested || ollamaModelDropdown == null) return;
        ollamaRequested = true;
        _ = PopulateOllamaModels();
    }

    private async System.Threading.Tasks.Task PopulateOllamaModels()
    {
        var models = await Ollama.List();
        if (ollamaModelDropdown == null) return;
        ollamaModelDropdown.ClearOptions();
        ollamaModelOptions.Clear();
        if (models == null || models.Length == 0)
        {
            Debug.LogWarning("No Ollama models found.");
            ollamaHasNoModels = true;
            ollamaModelDropdown.AddOptions(new List<string> { SettingsLocalization.Tr("N/A", "无") });
            return;
        }
        ollamaHasNoModels = false;
        foreach (var model in models)
            ollamaModelOptions.Add(model.name);
        ollamaModelDropdown.AddOptions(ollamaModelOptions);
        ollamaModelDropdown.onValueChanged.RemoveListener(OnOllamaModelChanged);
        ollamaModelDropdown.onValueChanged.AddListener(OnOllamaModelChanged);
        if (!string.IsNullOrEmpty(SaveLoadHandler.Instance.data.ollamaModel))
        {
            int index = ollamaModelOptions.IndexOf(SaveLoadHandler.Instance.data.ollamaModel);
            if (index >= 0) ollamaModelDropdown.SetValueWithoutNotify(index);
        }
        else
        {
            SaveLoadHandler.Instance.data.ollamaModel = ollamaModelOptions[0];
        }
    }

    void BuildParticleDropdown()
    {
        if (particleDropdown == null) return;

        if (particleThemes == null) particleThemes = new List<ParticleThemeEntry>();
        if (particleThemes.Count == 0)
            particleThemes.Add(new ParticleThemeEntry { id = "Standard", display = "Standard" });

        var options = new List<string>();
        for (int i = 0; i < particleThemes.Count; i++)
        {
            options.Add(SettingsLocalization.ParticleTheme(particleThemes[i].id));
        }

        particleDropdown.ClearOptions();
        particleDropdown.AddOptions(options);

        string sel = SaveLoadHandler.Instance.data.selectedParticleTheme;
        int idx = Mathf.Max(0, particleThemes.FindIndex(e => e.id == sel));
        particleDropdown.SetValueWithoutNotify(idx);
    }

    void OnParticleChanged(int index)
    {
        if (particleThemes == null || index < 0 || index >= particleThemes.Count) return;
        SaveLoadHandler.Instance.data.selectedParticleTheme = particleThemes[index].id;
        SaveLoadHandler.ApplyAllSettingsToAllAvatars();
        SaveLoadHandler.Instance.SaveToDisk();
    }

    void OnGraphicsChanged(int index)
    {
        SaveLoadHandler.Instance.data.graphicsQualityLevel = index;
        QualitySettings.SetQualityLevel(index, true);
        SaveLoadHandler.Instance.SaveToDisk();
    }

    void OnContextChanged(int index)
    {
        SaveLoadHandler.Instance.data.contextLength = contextOptions[index];
        SaveLoadHandler.Instance.SaveToDisk();
    }
    
    void OnOllamaModelChanged(int index)
    {
        SaveLoadHandler.Instance.data.ollamaModel = ollamaModelOptions[index];
        SaveLoadHandler.Instance.SaveToDisk();
    }

    /// <summary>Rebuilds the generated dropdown captions for the current language.</summary>
    public void RefreshLocalization()
    {
        if (graphicsDropdown != null)
        {
            int value = graphicsDropdown.value;
            graphicsDropdown.ClearOptions();
            var qualities = new List<string>();
            for (int i = 0; i < SettingsLocalization.QualityEnglish.Length; i++) qualities.Add(SettingsLocalization.Quality(i));
            graphicsDropdown.AddOptions(qualities);
            graphicsDropdown.SetValueWithoutNotify(Mathf.Clamp(value, 0, qualities.Count - 1));
        }

        if (particleDropdown != null)
        {
            int value = particleDropdown.value;
            BuildParticleDropdown();
            particleDropdown.SetValueWithoutNotify(Mathf.Clamp(value, 0, Mathf.Max(0, particleThemes.Count - 1)));
        }

        if (ollamaModelDropdown != null && ollamaHasNoModels)
        {
            ollamaModelDropdown.ClearOptions();
            ollamaModelDropdown.AddOptions(new List<string> { SettingsLocalization.Tr("N/A", "无") });
            ollamaModelDropdown.SetValueWithoutNotify(0);
        }
    }

    public void LoadSettings()
    {
        var data = SaveLoadHandler.Instance.data;

        graphicsDropdown?.SetValueWithoutNotify(data.graphicsQualityLevel);
        QualitySettings.SetQualityLevel(data.graphicsQualityLevel, true);

        int currentContext = data.contextLength > 0 ? data.contextLength : 4096;
        int index = System.Array.IndexOf(contextOptions, currentContext);
        if (index < 0) index = 1;
        contextLengthDropdown?.SetValueWithoutNotify(index);

        if (particleDropdown != null) BuildParticleDropdown();
    }

    public void ApplySettings(bool save = true)
    {
        var data = SaveLoadHandler.Instance.data;

        data.graphicsQualityLevel = graphicsDropdown?.value ?? data.graphicsQualityLevel;
        QualitySettings.SetQualityLevel(data.graphicsQualityLevel, true);

        if (contextLengthDropdown != null)
        {
            int index = contextLengthDropdown.value;
            data.contextLength = contextOptions[index];
        }

        if (particleDropdown != null)
        {
            int idx = Mathf.Clamp(particleDropdown.value, 0, particleThemes.Count - 1);
            if (particleThemes.Count > 0) data.selectedParticleTheme = particleThemes[idx].id;
        }

        SaveLoadHandler.ApplyAllSettingsToAllAvatars();
        if (save) SaveLoadHandler.Instance.SaveToDisk();
    }

    public void ResetToDefaults()
    {
        graphicsDropdown?.SetValueWithoutNotify(1);
        QualitySettings.SetQualityLevel(1, true);
        SaveLoadHandler.Instance.data.graphicsQualityLevel = 1;

        int defaultIndex = 1;
        contextLengthDropdown?.SetValueWithoutNotify(defaultIndex);
        SaveLoadHandler.Instance.data.contextLength = contextOptions[defaultIndex];

        SaveLoadHandler.Instance.data.selectedParticleTheme = "Standard";
        if (particleDropdown != null) BuildParticleDropdown();

        SaveLoadHandler.ApplyAllSettingsToAllAvatars();
        SaveLoadHandler.Instance.SaveToDisk();
    }
}
