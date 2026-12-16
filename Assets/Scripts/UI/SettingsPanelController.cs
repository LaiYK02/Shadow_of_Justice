using System;
using UnityEngine;
using UnityEngine.UI;

public sealed class SettingsPanelController : MonoBehaviour
{
    private static readonly string[] MainMenuButtonNames =
    {
        "Start_Button",
        "Settings_Button",
        "Exit_Button"
    };

    private GameObject[] mainMenuButtons;
    internal Button NewGameButton => mainMenuButtons?[0]?.GetComponent<Button>();

    internal void InsertLoadButton(Button load)
    {
        mainMenuButtons = new[] { mainMenuButtons[0], load.gameObject, mainMenuButtons[1], mainMenuButtons[2] };
        for (int i = 0; i < mainMenuButtons.Length; i++)
        {
            var rect = (RectTransform)mainMenuButtons[i].transform;
            rect.anchorMin = rect.anchorMax = new Vector2(rect.anchorMin.x, 0.5f);
            rect.anchoredPosition = new Vector2(0, -96f * i);
        }
    }

    private GameObject mainMenuArtwork;
    private GameObject settingsPanel;
    private GameObject gameplaySettingsPanel;
    private GameObject audioSettingsPanel;
    private Button gameplayTabButton;
    private Button audioTabButton;
    private Button backButton;
    private Slider mouseXSensitivitySlider;
    private Slider mouseYSensitivitySlider;
    private Slider masterVolumeSlider;
    private Slider bgmVolumeSlider;
    private Slider sfxVolumeSlider;
    private GameSettingsService settingsService;
    private Action onClosed;
    private bool initialized;
    internal bool IsOpen => initialized && settingsPanel.activeSelf;

    public void Initialize(GameSettingsService service)
    {
        if (initialized)
            return;

        Canvas canvas = FindAnyObjectByType<Canvas>(FindObjectsInactive.Include);
        if (canvas == null)
        {
            Debug.LogError("SettingsPanelController: Could not find the MainMenu Canvas.", this);
            return;
        }

        Transform canvasRoot = canvas.transform;
        mainMenuArtwork = FindObject(canvasRoot, "MenuArtwork");
        mainMenuButtons = new GameObject[MainMenuButtonNames.Length];
        for (int i = 0; i < MainMenuButtonNames.Length; i++)
        {
            Transform buttonTransform = FindDescendant(canvasRoot, MainMenuButtonNames[i]);
            if (buttonTransform == null)
            {
                Debug.LogError(
                    $"SettingsPanelController: Could not find '{MainMenuButtonNames[i]}'.",
                    this);
                return;
            }

            mainMenuButtons[i] = buttonTransform.gameObject;
        }

        Initialize(service, FindObject(canvasRoot, "SettingsPanel"), null);
    }

    internal void Initialize(GameSettingsService service, GameObject panel, Action closed)
    {
        if (initialized)
            return;

        if (panel == null)
        {
            Debug.LogError("SettingsPanelController: Assign a settings panel.", this);
            return;
        }

        settingsService = service;
        settingsPanel = panel;
        onClosed = closed;
        Transform panelRoot = panel.transform;
        gameplaySettingsPanel = FindObject(panelRoot, "GameplaySettingsPanel");
        audioSettingsPanel = FindObject(panelRoot, "AudioSettingsPanel");
        gameplayTabButton = FindComponent<Button>(panelRoot, "ButtonGameplaySettings");
        audioTabButton = FindComponent<Button>(panelRoot, "ButtonAudioSettings");
        backButton = FindComponent<Button>(panelRoot, "ButtonBack");
        mouseXSensitivitySlider = FindComponent<Slider>(panelRoot, "SliderMouseXSensitivity");
        mouseYSensitivitySlider = FindComponent<Slider>(panelRoot, "SliderMouseYSensitivity");
        masterVolumeSlider = FindComponent<Slider>(panelRoot, "SliderMasterVolume");
        bgmVolumeSlider = FindComponent<Slider>(panelRoot, "SliderBGMVolume");
        sfxVolumeSlider = FindComponent<Slider>(panelRoot, "SliderSFXVolume");

        if (gameplaySettingsPanel == null || audioSettingsPanel == null ||
            gameplayTabButton == null || audioTabButton == null || backButton == null ||
            mouseXSensitivitySlider == null || mouseYSensitivitySlider == null ||
            masterVolumeSlider == null || bgmVolumeSlider == null || sfxVolumeSlider == null)
        {
            Debug.LogError("SettingsPanelController: One or more settings UI references are missing.", this);
            return;
        }

        AddAudioFeedback(gameplayTabButton.gameObject);
        AddAudioFeedback(audioTabButton.gameObject);
        AddAudioFeedback(backButton.gameObject);
        AddAudioFeedback(mouseXSensitivitySlider.gameObject);
        AddAudioFeedback(mouseYSensitivitySlider.gameObject);
        AddAudioFeedback(masterVolumeSlider.gameObject);
        AddAudioFeedback(bgmVolumeSlider.gameObject);
        AddAudioFeedback(sfxVolumeSlider.gameObject);

        gameplayTabButton.onClick.AddListener(ShowGameplaySettings);
        audioTabButton.onClick.AddListener(ShowAudioSettings);
        backButton.onClick.AddListener(CloseSettings);

        mouseXSensitivitySlider.onValueChanged.AddListener(HandleMouseXSensitivityChanged);
        mouseYSensitivitySlider.onValueChanged.AddListener(HandleMouseYSensitivityChanged);
        masterVolumeSlider.onValueChanged.AddListener(HandleMasterVolumeChanged);
        bgmVolumeSlider.onValueChanged.AddListener(HandleBGMVolumeChanged);
        sfxVolumeSlider.onValueChanged.AddListener(HandleSFXVolumeChanged);

        if (settingsService != null)
        {
            mouseXSensitivitySlider.SetValueWithoutNotify(
                Mathf.Clamp(settingsService.MouseSensitivityX,
                    mouseXSensitivitySlider.minValue, mouseXSensitivitySlider.maxValue));
            mouseYSensitivitySlider.SetValueWithoutNotify(
                Mathf.Clamp(settingsService.MouseSensitivityY,
                    mouseYSensitivitySlider.minValue, mouseYSensitivitySlider.maxValue));
            masterVolumeSlider.SetValueWithoutNotify(settingsService.MasterVolume);
            bgmVolumeSlider.SetValueWithoutNotify(settingsService.BGMVolume);
            sfxVolumeSlider.SetValueWithoutNotify(settingsService.SFXVolume);
        }
        else
        {
            Debug.LogError("SettingsPanelController: GameSettingsService is missing.", this);
        }

        settingsPanel.SetActive(false);
        SetMainMenuVisible(true);
        SetSettingsTab(true);
        initialized = true;
    }

    public void OpenSettings()
    {
        if (!initialized)
            return;

        SetMainMenuVisible(false);
        PanelButtonFocus.Begin(gameplayTabButton);
        settingsPanel.SetActive(true);
        SetSettingsTab(true);
    }

    internal void CloseSettings()
    {
        if (!IsOpen)
            return;

        settingsPanel.SetActive(false);
        SetMainMenuVisible(true);
        PlayerPrefs.Save();
        onClosed?.Invoke();
    }

    public void ShowGameplaySettings()
    {
        if (initialized)
            SetSettingsTab(true);
    }

    public void ShowAudioSettings()
    {
        if (initialized)
            SetSettingsTab(false);
    }

    private void SetSettingsTab(bool showGameplay)
    {
        gameplaySettingsPanel.SetActive(showGameplay);
        audioSettingsPanel.SetActive(!showGameplay);
        PosterPanels.SetTabActive(gameplayTabButton, showGameplay);
        PosterPanels.SetTabActive(audioTabButton, !showGameplay);
    }

    internal void SetMainMenuVisible(bool active)
    {
        if (mainMenuArtwork != null)
            mainMenuArtwork.SetActive(active);

        if (mainMenuButtons == null)
            return;

        if (active)
            PanelButtonFocus.Begin(mainMenuButtons[0].GetComponent<Button>());

        foreach (GameObject button in mainMenuButtons)
        {
            if (button != null)
                button.SetActive(active);
        }
    }

    private void HandleMouseXSensitivityChanged(float value)
    {
        settingsService?.SetMouseSensitivityX(value);
    }

    private void HandleMouseYSensitivityChanged(float value)
    {
        settingsService?.SetMouseSensitivityY(value);
    }

    private void HandleMasterVolumeChanged(float value)
    {
        settingsService?.SetMasterVolume(value);
    }

    private void HandleBGMVolumeChanged(float value)
    {
        settingsService?.SetBGMVolume(value);
    }

    private void HandleSFXVolumeChanged(float value)
    {
        settingsService?.SetSFXVolume(value);
    }

    private static GameObject FindObject(Transform root, string objectName)
    {
        Transform found = FindDescendant(root, objectName);
        return found != null ? found.gameObject : null;
    }

    private static T FindComponent<T>(Transform root, string objectName) where T : Component
    {
        Transform found = FindDescendant(root, objectName);
        return found != null ? found.GetComponent<T>() : null;
    }

    private static Transform FindDescendant(Transform root, string objectName)
    {
        if (root.name == objectName)
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindDescendant(root.GetChild(i), objectName);
            if (found != null)
                return found;
        }

        return null;
    }

    private static void AddAudioFeedback(GameObject target)
    {
        if (target.GetComponent<MenuUIAudioFeedback>() == null && target.GetComponent<MenuButtonFeedback>() == null)
            target.AddComponent<MenuUIAudioFeedback>();
    }
}
