using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class DeveloperPanel : MonoBehaviour
{
    [Serializable]
    private sealed class MissionButton
    {
        [UnityEngine.Serialization.FormerlySerializedAs("district")]
        public StoryMission mission;
        public Button button;
        public GameObject currentMarker;
    }

    [Serializable]
    private sealed class OptionButton
    {
        public DeveloperOption option;
        public Button button;
        public TMP_Text status;
        public Image indicator;
    }

    [SerializeField] private MissionButton[] missions;
    [SerializeField] private OptionButton[] options;
    [SerializeField] private Button backButton;

    private static readonly Color OnFill = new Color32(37, 94, 89, 255);
    private static readonly Color OffFill = new Color32(27, 42, 55, 255);
    private static readonly Color OnText = new Color32(199, 255, 228, 255);
    private static readonly Color OffText = new Color32(174, 197, 214, 255);

    private void OnEnable()
    {
        foreach (var label in GetComponentsInChildren<TMP_Text>(true))
            if (label.name == "Flight Controls")
            {
                label.text = $"No Clip: {GameControls.Directions} move · {GameControls.Label(Command.Dodge)} up · Ctrl down";
                label.enableAutoSizing = true;
                label.fontSizeMin = 13;
            }
    }

    internal void Initialize(Action<StoryMission> jump, Action<DeveloperOption> toggle, Action back)
    {
        foreach (MissionButton mission in missions)
            mission.button.onClick.AddListener(() => jump(mission.mission));

        foreach (OptionButton option in options)
            option.button.onClick.AddListener(() =>
            {
                toggle(option.option);
                RefreshOption(option);
            });

        backButton.onClick.AddListener(() => back());
    }

    internal void Open()
    {
        foreach (MissionButton mission in missions)
            mission.currentMarker.SetActive(mission.mission == DistrictTravelSession.LatestStoryMission);
        foreach (OptionButton option in options)
            RefreshOption(option);

        PanelButtonFocus.Begin(backButton);
        gameObject.SetActive(true);
        GameSoundEffects.Instance?.PlayPanelPopUp();
    }

    private static void RefreshOption(OptionButton option)
    {
        bool active = DeveloperMode.Has(option.option);
        option.status.text = active ? "ON" : "OFF";
        option.status.color = active ? OnText : OffText;
        option.indicator.color = active ? OnFill : OffFill;
    }
}
