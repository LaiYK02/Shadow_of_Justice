using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed partial class SettingsPanelController
{
    private enum Page { Gameplay, Audio, Controls }
    private Page page;
    private static readonly string[] Actions =
    {
        "Move forward", "Move left", "Move backward", "Move right", "Sprint", "Dodge / Continue", "Interact",
        "Objective hints", "Show status", "Attack", "Block / Parry", "Target lock", "Menu confirm", "Pause / Back"
    };
    private readonly Slider[] cameraSliders = new Slider[3];
    private readonly TMP_Text[] keyLabels = new TMP_Text[Actions.Length];
    private GameObject controlsPage, modal;
    private CanvasGroup pages;
    private Button controlsTab, confirm, cancel;
    private TMP_Text question, detail;
    private Command listening;
    private int captureFrame;
    private bool oldNavigation;

    private static RectTransform Place(Transform item, float x, float y, float w, float h)
    {
        var rect = (RectTransform)item;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(w, h);
        rect.localScale = Vector3.one;
        return rect;
    }

    private static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.gameObject.layer = parent.gameObject.layer;
        return Place(rect, x, y, w, h);
    }

    private TMP_Text Caption(Transform parent, string text, float x, float y, float w, float size)
    {
        var label = Instantiate(gameplayTabButton.GetComponentInChildren<TMP_Text>(true), parent, false);
        Place(label.transform, x, y, w, size + 18);
        label.text = text;
        label.raycastTarget = false;
        label.alignment = TextAlignmentOptions.Center;
        label.enableAutoSizing = true;
        label.fontSizeMax = size;
        label.fontSizeMin = 16;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        return label;
    }

    private Button MakeButton(Transform parent, string text, float x, float y, float w, float h, float size = 30)
    {
        var button = Instantiate(gameplayTabButton, parent, false);
        button.name = text;
        PosterPanels.SetTabActive(button, false);
        Place(button.transform, x, y, w, h);
        var label = button.GetComponentInChildren<TMP_Text>(true);
        label.text = text;
        label.enableAutoSizing = true;
        label.fontSizeMin = 16;
        label.fontSizeMax = size;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.alignment = TextAlignmentOptions.Center;
        AddAudioFeedback(button.gameObject);
        return button;
    }

    private static void GroupSliders(Transform panel, float centerY, float height)
    {
        foreach (var slider in panel.GetComponentsInChildren<Slider>(true))
            slider.transform.parent.GetComponent<Image>().enabled = false;

        var section = Box(panel, "Slider section", 0, centerY, 1350, height);
        section.SetAsFirstSibling();
        var background = section.gameObject.AddComponent<Image>();
        PosterPanels.Card(background, 1f);
        background.raycastTarget = false;
    }

    private void BuildPages()
    {
        var root = gameplayTabButton.transform.parent;
        pages = root.gameObject.AddComponent<CanvasGroup>();
        controlsTab = MakeButton(root, "Controls", 185, 327.5f, 320, 80, 36);
        controlsTab.onClick.AddListener(() => SetSettingsTab(Page.Controls));
        controlsPage = Box(root, "Controls page", 0, -42.5f, 1350, 650).gameObject;
        for (int i = 0; i < Actions.Length; i++)
        {
            int index = i;
            float x = i < 7 ? -345 : 345;
            float y = 272 - (i % 7) * 76;
            var row = MakeButton(controlsPage.transform, Actions[i], x, y, 660, 66);
            // Keep the binding card on hover and selection instead of swapping in tab artwork.
            row.transition = Selectable.Transition.ColorTint;
            row.image.overrideSprite = null;
            PosterPanels.Card(row.image, 1f);
            var tint = ColorBlock.defaultColorBlock;
            tint.normalColor = new Color(.76f, .78f, .84f);
            tint.highlightedColor = tint.selectedColor = Color.white;
            tint.pressedColor = new Color(1f, .8f, .55f);
            row.colors = tint;
            var label = row.GetComponentInChildren<TMP_Text>(true);
            Place(label.transform, -113, 0, 380, 56);
            label.alignment = TextAlignmentOptions.Left;
            keyLabels[i] = Caption(row.transform, "", 198, 0, 225, 27);
            keyLabels[i].color = new Color32(255, 209, 125, 255);
            row.onClick.AddListener(() => Ask((Command)index));
        }
        BuildCameraPanel();
        for (int i = 0; i < 2; i++)
        {
            var slider = i == 0 ? mouseXSensitivitySlider : mouseYSensitivitySlider;
            Place(slider.transform.parent, 0, 261 - i * 107, 1350, 94);
            ((RectTransform)slider.transform).sizeDelta = new Vector2(245, 20);
        }
        foreach (var slider in new[]{masterVolumeSlider,bgmVolumeSlider,sfxVolumeSlider})
            ((RectTransform)slider.transform).sizeDelta = new Vector2(245,20);

        GroupSliders(gameplaySettingsPanel.transform, 207.5f, 201);
        GroupSliders(audioSettingsPanel.transform, 145, 330);

        Place(backButton.transform, 507, -321, 335, 74);
        var back = backButton.GetComponentInChildren<TMP_Text>(true);
        back.enableAutoSizing = false;
        back.fontSize = 31;
        back.alignment = TextAlignmentOptions.Center;
        MakeButton(root, "Reset to default", -457, -321, 436, 74).onClick.AddListener(() => Ask(null));

        var dimmer = Box(settingsPanel.transform, "Settings confirmation", 0, 0, 2100, 1200);
        modal = dimmer.gameObject;
        modal.AddComponent<Image>().color = new Color(0, .01f, .04f, .8f);
        var card = Box(dimmer, "Dialog", 0, 0, 960, 352);
        PosterPanels.Card(card.gameObject.AddComponent<Image>(), 1);
        Box(card, "Backdrop", 0, 0, 924, 333).gameObject.AddComponent<Image>().color = new Color32(19, 23, 33, 255);
        question = Caption(card, "", 0, 96, 890, 43);
        detail = Caption(card, "", 0, 15, 900, 26);
        detail.color = new Color32(255, 209, 125, 255);
        confirm = MakeButton(card, "Reset", -185, -91, 340, 74);
        cancel = MakeButton(card, "Cancel", 185, -91, 340, 74);
        confirm.onClick.AddListener(ResetPage);
        cancel.onClick.AddListener(Dismiss);
        modal.SetActive(false);
    }

    private GameObject cameraPanel, settingsCard;
    private Button editCamera, saveCamera;
    private Vector3 originalView, streetPosition;
    private MainMenuStreetLoop street;
    private Image[] backdrops;
    private bool[] backdropStates;

    private void BuildCameraPanel()
    {
        settingsCard = FindObject(settingsPanel.transform, "SettingsBackgroundBorder");
        var overlay = settingsPanel.transform.parent;
        backdrops = new[] {
            settingsPanel.GetComponent<Image>(),
            mainMenuButtons == null ? overlay.GetComponent<Image>() : null,
            mainMenuButtons == null ? FindComponent<Image>(overlay, "MenuScrim") : null
        };
        backdropStates = new bool[backdrops.Length];
        editCamera = MakeButton(gameplaySettingsPanel.transform, "Change camera position", -366, 35, 618, 82, 32);
        editCamera.onClick.AddListener(OpenCamera);

        var panel = Box(settingsPanel.transform, "Camera position", 0, 105, 1670, 158);
        panel.anchorMin = panel.anchorMax = new Vector2(.5f, 0);
        cameraPanel = panel.gameObject;
        PosterPanels.Card(cameraPanel.AddComponent<Image>());
        AddCameraSlider(0, "Horizontal", "Left", "Right", -1.4f, 1.4f);
        AddCameraSlider(1, "Height", "Down", "Up", -.65f, .65f);
        AddCameraSlider(2, "Distance", "Near", "Far", -1.25f, 2.5f);
        saveCamera = MakeButton(panel, "Save", 696, 33, 226, 56, 27);
        saveCamera.onClick.AddListener(() => FinishCamera(true));
        MakeButton(panel, "Cancel", 696, -33, 226, 56, 27).onClick.AddListener(() => FinishCamera(false));
        cameraPanel.SetActive(false);
    }

    private void AddCameraSlider(int axis, string title, string low, string high, float min, float max)
    {
        float x = -590 + axis * 462;
        Caption(cameraPanel.transform, title, x, 32, 400, 30);
        var left = Caption(cameraPanel.transform, low, x - 176, -25, 96, 22);
        var right = Caption(cameraPanel.transform, high, x + 176, -25, 96, 22);
        left.color = right.color = new Color32(181, 199, 218, 255);
        var slider = Instantiate(mouseXSensitivitySlider, cameraPanel.transform, false);
        slider.name = "Camera " + title;
        Place(slider.transform, x, -25, 160, 24).localScale = new Vector3(1.55f, 1.7f, 1);
        slider.minValue = min;
        slider.maxValue = max;
        cameraSliders[axis] = slider;
        slider.onValueChanged.AddListener(_ => PreviewCamera());
        AddAudioFeedback(slider.gameObject);
    }

    private void OpenCamera()
    {
        originalView = settingsService.CameraOffset;
        RefreshValues();
        if (mainMenuButtons != null && Camera.main &&
            Camera.main.TryGetComponent(out MainMenuStreetLoop loop) && loop.enabled)
        {
            street = loop;
            streetPosition = street.transform.position;
            street.enabled = false;
        }
        for (int i = 0; i < backdrops.Length; i++)
        {
            if (!backdrops[i]) continue;
            backdropStates[i] = backdrops[i].enabled;
            backdrops[i].enabled = false;
        }
        settingsCard.SetActive(false);
        cameraPanel.SetActive(true);
        PreviewCamera();
        PanelButtonFocus.Begin(saveCamera);
    }

    private void PreviewCamera()
    {
        var view = new Vector3(cameraSliders[0].value, cameraSliders[1].value, cameraSliders[2].value);
        settingsService.PreviewCamera(view);
        if (street)
            street.transform.position = streetPosition + street.transform.rotation * new Vector3(view.x, view.y, -view.z);
    }

    private void FinishCamera(bool save)
    {
        if (!cameraPanel || !cameraPanel.activeSelf) return;
        if (settingsService)
        {
            if (save) settingsService.SaveCamera();
            else settingsService.PreviewCamera(originalView);
        }
        if (street)
        {
            street.transform.position = streetPosition;
            street.enabled = true;
            street = null;
        }
        for (int i = 0; i < backdrops.Length; i++)
            if (backdrops[i]) backdrops[i].enabled = backdropStates[i];
        cameraPanel.SetActive(false);
        settingsCard.SetActive(true);
        if (isActiveAndEnabled) PanelButtonFocus.Begin(editCamera);
    }

    private void RefreshValues()
    {
        mouseXSensitivitySlider.SetValueWithoutNotify(settingsService.MouseSensitivityX);
        mouseYSensitivitySlider.SetValueWithoutNotify(settingsService.MouseSensitivityY);
        for (int i = 0; i < 3; i++) cameraSliders[i].SetValueWithoutNotify(settingsService.CameraOffset[i]);
        masterVolumeSlider.SetValueWithoutNotify(settingsService.MasterVolume);
        bgmVolumeSlider.SetValueWithoutNotify(settingsService.BGMVolume);
        sfxVolumeSlider.SetValueWithoutNotify(settingsService.SFXVolume);
        for (int i = 0; i < keyLabels.Length; i++) keyLabels[i].text = GameControls.Label((Command)i);
    }

    internal void Back()
    {
        if (cameraPanel.activeSelf) FinishCamera(false);
        else if (modal.activeSelf) Dismiss();
        else CloseSettings();
    }

    private void Ask(Command? action)
    {
        bool capture = action.HasValue;
        listening = action.GetValueOrDefault();
        captureFrame = Time.frameCount;
        GameControls.Capturing = capture;
        pages.interactable = false;
        question.text = capture ? "Bind " + Actions[(int)listening] : $"Reset {page} to default?";
        detail.text = capture ? (listening >= Command.Submit ? "Press a keyboard key. Assigned keys swap." :
            "Press a key or mouse button. Assigned keys swap.") :
            $"Only {page} settings will change.";
        confirm.gameObject.SetActive(!capture);
        ((RectTransform)cancel.transform).anchoredPosition = new Vector2(capture ? 0 : 185, -91);
        modal.SetActive(true);
        var events = EventSystem.current;
        if (events)
        {
            oldNavigation = events.sendNavigationEvents;
            events.sendNavigationEvents = !capture;
            events.SetSelectedGameObject(capture ? null : cancel.gameObject);
        }
    }

    private void LateUpdate()
    {
        if (!IsOpen || !modal.activeSelf || !GameControls.Capturing || Time.frameCount <= captureFrame) return;
        int code = GameControls.Listen();
        if (code == 0) return;
        if (UnityEngine.InputSystem.Mouse.current is { } mouse && mouse.leftButton.wasPressedThisFrame &&
            RectTransformUtility.RectangleContainsScreenPoint((RectTransform)cancel.transform, mouse.position.ReadValue()))
            return;
        if (!GameControls.Bind(listening, code))
        {
            detail.text = "Menu confirm and pause need keyboard keys. Try another key.";
            return;
        }
        RefreshValues();
        Dismiss();
    }

    private void Dismiss()
    {
        if (!modal || !modal.activeSelf) return;
        GameControls.Capturing = false;
        GameControls.Consume();
        modal.SetActive(false);
        pages.interactable = true;
        if (EventSystem.current) EventSystem.current.sendNavigationEvents = oldNavigation;
        PanelButtonFocus.Begin(page == Page.Controls ? controlsTab : page == Page.Audio ? audioTabButton : gameplayTabButton);
    }

    private void OnDisable()
    {
        FinishCamera(false);
        Dismiss();
    }

    private void ResetPage()
    {
        switch (page)
        {
            case Page.Gameplay: settingsService.ResetGameplay(); break;
            case Page.Audio: settingsService.ResetAudio(); break;
            case Page.Controls: GameControls.Reset(); break;
        }
        RefreshValues();
        PlayerPrefs.Save();
        Dismiss();
    }
}
