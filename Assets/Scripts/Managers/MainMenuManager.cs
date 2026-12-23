
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;
using TMPro;

public class MainMenuManager : MonoBehaviour
{
    [Header("Scene References")]
    [SerializeField] private SceneLoader sceneLoader;
    [SerializeField] private CharacterSelection characterSelection;

    [Header("Scene Names")]
    [SerializeField] private string gameSceneName = "CentralDistrict";

    [Header("Settings")]
    [SerializeField] private AudioMixer audioMixer;

    [Header("Main Menu Audio")]
    [SerializeField] private AudioClip mainMenuBGM1;
    [SerializeField] private AudioClip mainMenuBGM2;

    private SettingsPanelController settingsPanelController;
    private bool menuReady;
    private GameObject overwritePanel;
    private Button cancelNewGame;

    private void Awake()
    {
        GameSettingsService settingsService = GameSettingsService.GetOrCreate();

        if (audioMixer == null)
        {
            Debug.LogError("MainMenuManager: Audio Mixer reference is missing.", this);
        }
        else
        {
            settingsService.ConfigureMixer(audioMixer);
        }

        settingsPanelController = GetComponent<SettingsPanelController>();
        if (settingsPanelController == null)
            settingsPanelController = gameObject.AddComponent<SettingsPanelController>();

        settingsPanelController.Initialize(settingsService);
        ConfigureGameButtons();
    }

    private void ConfigureGameButtons()
    {
        var start = settingsPanelController.NewGameButton;
        if (start == null)
            return;
        start.GetComponentInChildren<TMP_Text>(true).text = "New Game";
        if (GameSave.Read() == null)
            return;

        var load = Instantiate(start, start.transform.parent, false);
        load.name = "Load_Button";
        load.transform.SetSiblingIndex(start.transform.GetSiblingIndex() + 1);
        load.onClick = new Button.ButtonClickedEvent();
        load.GetComponentInChildren<TMP_Text>(true).text = "Load Game";
        load.onClick.AddListener(() =>
        {
            if (!menuReady || settingsPanelController.IsOpen)
                return;
            var save = GameSave.Read();
            if (save == null)
            {
                load.GetComponentInChildren<TMP_Text>().text = "Save unavailable";
                load.interactable = false;
                return;
            }
            menuReady = false;
            DistrictTravelSession.RestoreStory(save);
            sceneLoader.LoadScene(save.district.ToString());
        });
        settingsPanelController.InsertLoadButton(load);
    }

    private void Start()
    {
        UpdateCursor();
        if (TryGetComponent(out MainMenuIntro intro) && intro.isActiveAndEnabled)
            intro.Play(ActivateMenu);
        else
            ActivateMenu();
    }

    private void ActivateMenu()
    {
        menuReady = true;
        UpdateCursor();

        if (!TryGetComponent(out MainMenuAudioController menuAudio))
            menuAudio = gameObject.AddComponent<MainMenuAudioController>();

        menuAudio.Initialize(audioMixer, mainMenuBGM1, mainMenuBGM2);
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus)
            UpdateCursor();
    }

    private void UpdateCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = menuReady;
    }

    public void StartGame()
    {
        if (!menuReady || settingsPanelController.IsOpen || (overwritePanel != null && overwritePanel.activeSelf))
            return;

        if (sceneLoader == null || characterSelection == null)
        {
            Debug.LogError("MainMenuManager: Assign the scene loader and character selection.", this);
            return;
        }

        if (GameSave.Read() == null)
        {
            BeginNewGame();
            return;
        }

        if (overwritePanel == null)
            CreateOverwritePanel();

        PanelButtonFocus.Begin(cancelNewGame);
        settingsPanelController.SetMainMenuVisible(false);
        overwritePanel.SetActive(true);
    }

    private void CreateOverwritePanel()
    {
        var start = settingsPanelController.NewGameButton;
        overwritePanel = new GameObject("Confirm New Game", typeof(RectTransform), typeof(Image));
        overwritePanel.SetActive(false);
        var backdrop = (RectTransform)overwritePanel.transform;
        backdrop.SetParent(start.transform.parent, false);
        backdrop.anchorMin = Vector2.zero;
        backdrop.anchorMax = Vector2.one;
        backdrop.offsetMin = backdrop.offsetMax = Vector2.zero;
        backdrop.GetComponent<Image>().color = new Color32(4, 10, 18, 155);

        var card = new GameObject("Warning", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        card.SetParent(backdrop, false);
        card.sizeDelta = new Vector2(820, 356);
        PosterPanels.Card(card.GetComponent<Image>());

        var label = start.GetComponentInChildren<TMP_Text>(true);
        void AddText(string message, float y, float size, Color color, bool heading = false)
        {
            var text = Instantiate(label, card, false);
            text.font = PosterTypography.Display;
            var rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * 0.5f;
            rect.sizeDelta = new Vector2(748, 94);
            rect.anchoredPosition = Vector2.up * y;
            text.alignment = TextAlignmentOptions.Center;
            text.enableAutoSizing = true;
            text.fontSizeMax = size;
            text.fontSizeMin = size * 0.72f;
            text.characterSpacing = heading ? 2 : 1;
            text.color = color;
            text.text = message;
        }
        AddText("Start a new game?", 110, 46, new Color32(255, 204, 119, 255), heading: true);
        AddText("Your next save or autosave will overwrite\nyour current progress.", 17, 31, Color.white);

        Button AddOption(string title, float x, UnityEngine.Events.UnityAction action)
        {
            var button = Instantiate(start, card, false);
            button.name = title;
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(action);
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * 0.5f;
            rect.sizeDelta = new Vector2(348, 78);
            rect.anchoredPosition = new Vector2(x, -97);
            var text = button.GetComponentInChildren<TMP_Text>(true);
            text.alignment = TextAlignmentOptions.Center;
            text.rectTransform.anchoredPosition = Vector2.zero;
            text.text = title;
            return button;
        }

        AddOption("Yes", -187, BeginNewGame);
        cancelNewGame = AddOption("No", 187, CancelNewGame);
    }

    private void Update()
    {
        if (!GameControls.Pressed(Command.Pause)) return;
        if (settingsPanelController && settingsPanelController.IsOpen)
            settingsPanelController.Back();
        else if (overwritePanel != null && overwritePanel.activeSelf)
            CancelNewGame();
    }

    private void CancelNewGame()
    {
        overwritePanel.SetActive(false);
        settingsPanelController.SetMainMenuVisible(true);
    }

    private void BeginNewGame()
    {
        if (overwritePanel != null)
            overwritePanel.SetActive(false);
        characterSelection.Show(() =>
        {
            DistrictTravelSession.Reset();
            sceneLoader.LoadScene(gameSceneName);
        });
    }

    public void OpenSettings()
    {
        if (settingsPanelController == null)
        {
            Debug.LogError("MainMenuManager: Settings panel controller is missing.", this);
            return;
        }

        settingsPanelController.OpenSettings();
    }

    public void ExitGame()
    {
        Debug.Log("Exiting Shadow of Justice...");

#if UNITY_EDITOR
        // Stop Play mode when testing inside Unity.
        UnityEditor.EditorApplication.isPlaying = false;
#else
        // Close the standalone game.
        Application.Quit();
#endif
    }
}
