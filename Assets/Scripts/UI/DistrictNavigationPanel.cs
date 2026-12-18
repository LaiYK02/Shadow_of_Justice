using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DisallowMultipleComponent]
public sealed class DistrictNavigationPanel : MonoBehaviour
{
    [Serializable]
    private sealed class Destination
    {
        public District district;
        public Image mapMarker;
        public Button mapButton;
        public TMP_Text label;
        [NonSerialized] public Button hotspot;
    }

    [SerializeField] private District currentDistrict;
    [SerializeField] private GameObject overlay;
    [SerializeField] private Button close;
    [SerializeField] private DistrictMapFocus map;
    [SerializeField] private TMP_Text location;
    [SerializeField] private TMP_Text notice;
    [SerializeField] private RectTransform frame;
    [SerializeField] private Destination[] destinations;
    [SerializeField] private PlayerHUDController hud;
    [SerializeField] private PlayerInteractionManager interaction;
    [SerializeField] private CharacterCombat combat;
    [SerializeField] private PlayerTravelProgress progress;
    [SerializeField] private TreasureHunt treasureHunt;
    [SerializeField] private GrabCarSequence ride;

    private static readonly Color Current = new Color32(249, 198, 111, 255);
    private static readonly Color Available = new Color32(133, 220, 208, 255);
    private static readonly Color Locked = new Color32(182, 199, 209, 255);

    private bool open;
    private RectTransform objective;
    private float noticeUntil;
    private bool closeRequested;
    private bool loading;
    private float previousTimeScale;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisibility;

    internal bool CanOpen => isActiveAndEnabled && !open && !loading && Time.timeScale > 0f &&
        hud.IsVisible && interaction.isActiveAndEnabled && combat.CanAct && !combat.IsAttacking && !combat.IsBlocking;

    private void Awake()
    {
        overlay.SetActive(false);
        location.gameObject.SetActive(false);
        var footer = notice.rectTransform;
        footer.anchorMin = footer.anchorMax = footer.pivot = new Vector2(.5f, 1f);
        footer.anchoredPosition = new Vector2(0f, footer.anchoredPosition.y);
        footer.sizeDelta = new Vector2(1000f, footer.sizeDelta.y);
        notice.margin = Vector4.zero;
        notice.alignment = TextAlignmentOptions.Center;
        notice.textWrappingMode = TextWrappingModes.NoWrap;
        notice.enableAutoSizing = true;
        objective = CreateObjectiveTag();
        close.onClick.AddListener(RequestClose);
        foreach (Destination destination in destinations)
        {
            var area = new GameObject(destination.district + " Area", typeof(RectTransform), typeof(Image), typeof(Button));
            area.layer = map.gameObject.layer;
            var bounds = DistrictMapFocus.Region(destination.district);
            var rect = (RectTransform)area.transform;
            rect.SetParent(map.transform, false);
            rect.SetAsFirstSibling();
            rect.anchorMin = bounds.min;
            rect.anchorMax = bounds.max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            area.GetComponent<Image>().color = Color.clear;
            var hotspot = destination.hotspot = area.GetComponent<Button>();
            hotspot.transition = Selectable.Transition.None;
            hotspot.navigation = new Navigation { mode = Navigation.Mode.None };
            hotspot.onClick.AddListener(() => Travel(destination.district));
            if (destination.district == currentDistrict) continue;
            foreach (var target in new[] { hotspot, destination.mapButton })
            {
                var hover = target.gameObject.AddComponent<DistrictHover>();
                hover.map = map;
                hover.district = destination.district;
            }
            destination.mapButton.onClick.AddListener(() => Travel(destination.district));
        }
    }

    private RectTransform CreateObjectiveTag()
    {
        var tag = new GameObject("Mission Objective", typeof(RectTransform), typeof(Image));
        tag.layer = map.gameObject.layer;
        var rect = (RectTransform)tag.transform;
        rect.SetParent(map.transform, false);
        rect.anchorMin = rect.anchorMax = new Vector2(1f, .5f);
        rect.pivot = new Vector2(0f, .5f);
        rect.sizeDelta = new Vector2(146f, 44f);
        var background = tag.GetComponent<Image>();
        background.color = Current;
        background.raycastTarget = false;
        var label = new GameObject("Mission", typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.gameObject.layer = tag.layer;
        label.rectTransform.SetParent(rect, false);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.sizeDelta = Vector2.zero;
        label.font = PosterTypography.Display;
        label.fontSize = 23f;
        label.color = new Color32(19, 23, 32, 255);
        label.alignment = TextAlignmentOptions.Center;
        label.text = "MISSION";
        label.raycastTarget = false;
        return rect;
    }

    internal void Open()
    {
        if (!CanOpen)
            return;

        open = true;
        previousTimeScale = Time.timeScale;
        previousCursorLock = Cursor.lockState;
        previousCursorVisibility = Cursor.visible;
        Time.timeScale = 0f;
        interaction.enabled = false;
        hud.SetTravelMenuActive(true);
        ShowCursor();
        map.Show(currentDistrict);
        notice.text = "";
        Button first = close;
        var missionCity = DistrictTravelSession.DistrictFor(DistrictTravelSession.LatestStoryMission);
        foreach (Destination destination in destinations)
        {
            bool here = destination.district == currentDistrict;
            bool available = DistrictTravelSession.CanTravel(currentDistrict, destination.district);
            Color color = here ? Current : available ? Available : Locked;
            if (destination.district == missionCity)
            {
                objective.SetParent(destination.mapButton.transform, false);
                objective.anchoredPosition = new Vector2(6f, 0f);
            }
            destination.label.color = here ? Current : available ? Color.white : Locked;
            destination.mapMarker.color = color;
            map.SetLocked(destination.district, !here && !available);
            destination.mapButton.interactable = destination.hotspot.interactable = !here;
            if (available)
                first = destination.mapButton;
        }
        PanelButtonFocus.Begin(first);
        overlay.SetActive(true);
        FitFrame();
    }

    private void Update()
    {
        if (!open) return;
        FitFrame();
        if (Time.unscaledTime >= noticeUntil && notice.text.Length != 0) notice.text = "";
        if (!loading && EscapePressed())
            RequestClose();
    }

    private void FitFrame()
    {
        var space = ((RectTransform)frame.parent).rect.size;
        frame.localScale = Vector3.one * Mathf.Min(1f, .96f * space.x / frame.rect.width,
            .96f * space.y / frame.rect.height);
    }

    private void LateUpdate()
    {
        // Keep the world paused until all gameplay input has been read for this frame.
        if (closeRequested)
            RestoreGameplay();
    }

    private void OnDisable() => RestoreGameplay();

    private void OnApplicationFocus(bool focused)
    {
        if (focused && open)
            ShowCursor();
    }

    private void RequestClose() => closeRequested = open && !loading;

    private void RestoreGameplay()
    {
        if (!open)
            return;

        open = false;
        closeRequested = false;
        Time.timeScale = previousTimeScale;
        if (!loading)
        {
            if (interaction != null) interaction.enabled = true;
            if (hud != null && hud.isActiveAndEnabled) hud.SetTravelMenuActive(false);
            Cursor.lockState = previousCursorLock;
            Cursor.visible = previousCursorVisibility;
            if (overlay != null && overlay.activeInHierarchy) overlay.SetActive(false);
        }
    }

    private void Travel(District district)
    {
        if (!open || loading || closeRequested || district == currentDistrict)
            return;
        if (!DistrictTravelSession.CanTravel(currentDistrict, district))
        {
            notice.text = "You cannot travel to " + Array.Find(destinations, d => d.district == district).label.text + " yet.";
            noticeUntil = Time.unscaledTime + 3f;
            return;
        }

        string scene = district.ToString();
        if (!Application.CanStreamedLevelBeLoaded(scene))
        {
            Debug.LogError($"Add {scene} to the active build profile to enable travel.", this);
            return;
        }

        loading = true;
        if (treasureHunt != null)
            treasureHunt.SettleCompletionReward(hud);
        if (ride == null || !ride.TryDepart(district, progress.Capture(), previousTimeScale))
        {
            loading = false;
            return;
        }
        open = false;
        overlay.SetActive(false);
    }

    private static void ShowCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private static bool EscapePressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.Escape);
#else
        return false;
#endif
    }
}
