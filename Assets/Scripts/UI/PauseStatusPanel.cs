using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// The panel follows PauseButtons, so settings, exit confirmation and resume all hide it.
public sealed class PauseStatusPanel : MonoBehaviour, IPointerDownHandler, IPointerClickHandler,
    IBeginDragHandler, IDragHandler
{
    private static readonly Color Gold = new Color32(255, 209, 125, 255);
    private static readonly int Idle = Animator.StringToHash("Base Layer.Idle");
    private static readonly int Salute = Animator.StringToHash("Base Layer.Salute");

    private CharacterCombat combat;
    private PlayerMovement movement;
    private Animator prefab, officer;
    private GameObject stage;
    private Transform turntable;
    private RenderTexture portrait;
    private bool dragged, saluting;
    private readonly TMP_Text[] levels = new TMP_Text[MerchantShop.SkillCount];
    private Meter health, energy;

    internal static void Create(Transform menu, PlayerTravelProgress player)
    {
        var panel = Box(menu, "Officer status", 1108, -4, 1050, 650);
        panel.anchorMin = panel.anchorMax = new Vector2(0, .5f);
        PosterPanels.Card(panel.gameObject.AddComponent<Image>());
        var view = Box(panel, "Officer preview", 298, 0, 416, 586);
        view.gameObject.AddComponent<RawImage>();
        var status = view.gameObject.AddComponent<PauseStatusPanel>();
        status.combat = player.GetComponent<CharacterCombat>();
        status.movement = player.GetComponent<PlayerMovement>();
        status.prefab = player.GetComponent<PlayerCharacterAppearance>().SelectedModel;
        Label(panel, "Status", -225, 258, 504, 50, TextAlignmentOptions.Left);
        Rule(panel, -225, 209, 504, 2);
        status.health = new Meter(panel, "Health", 170, true);
        status.energy = new Meter(panel, "Energy", 77, false);
        Label(panel, "Skills", -225, -42, 504, 34, TextAlignmentOptions.Left).color = Gold;
        Rule(panel, -225, -73, 504, 2);
        for (int i = 0; i < status.levels.Length; i++)
        {
            float y = -106 - i * 43;
            Label(panel, MerchantShop.SkillName(i), -277, y, 400, 28, TextAlignmentOptions.Left);
            status.levels[i] = Label(panel, "Lv. 1", -23, y, 100, 28, TextAlignmentOptions.Right);
            status.levels[i].color = Gold;
        }
        Rule(panel, 69, 0, 2, 562);
    }

    private static RectTransform Box(Transform parent, string title, float x, float y, float w, float h)
    {
        var rect = new GameObject(title, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.gameObject.layer = parent.gameObject.layer;
        rect.SetParent(parent, false);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(w, h);
        return rect;
    }

    private static TMP_Text Label(Transform parent, string value, float x, float y, float width,
        float size, TextAlignmentOptions alignment)
    {
        var text = Box(parent, value, x, y, width, size + 10).gameObject.AddComponent<TextMeshProUGUI>();
        text.font = PosterTypography.Display;
        text.fontSize = size;
        text.text = value;
        text.alignment = alignment;
        text.raycastTarget = false;
        return text;
    }

    private static void Rule(Transform parent, float x, float y, float width, float height)
    {
        var line = Box(parent, "Divider", x, y, width, height).gameObject.AddComponent<Image>();
        line.color = new Color32(110, 125, 148, 130);
        line.raycastTarget = false;
    }

    private sealed class Meter
    {
        private readonly TMP_Text value;
        private readonly RectTransform fill;

        internal Meter(Transform panel, string title, float y, bool hp)
        {
            Label(panel, title, -327, y, 300, 30, TextAlignmentOptions.Left);
            value = Label(panel, "Value", -73, y, 200, 29, TextAlignmentOptions.Right);
            var rail = Box(panel, title + " bar", -225, y - 40, 504, 40);
            var frame = rail.gameObject.AddComponent<PlayerStatRail>();
            frame.SetStat(hp);
            frame.raycastTarget = false;
            fill = Box(rail, "Fill", 46, 0, 440, 20);
            fill.anchorMin = fill.anchorMax = fill.pivot = new Vector2(0, .5f);
            var image = fill.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.color = hp ? new Color32(220, 104, 98, 255) : new Color32(238, 178, 81, 255);
        }

        internal void Set(float current, float max)
        {
            value.text = $"{Mathf.RoundToInt(current)} / {Mathf.RoundToInt(max)}";
            fill.sizeDelta = new Vector2(440 * Mathf.InverseLerp(0, max, current), 20);
        }
    }

    private void OnEnable()
    {
        health.Set(combat.Health, combat.MaxHealth);
        energy.Set(movement.AvailableEnergy * 100, movement.MaxEnergy * 100);
        for (int i = 0; i < levels.Length; i++)
            levels[i].text = $"Lv. {MerchantShop.SkillLevel(i)}";

        if (!stage) CreateStage();
        stage.SetActive(true);
        turntable.localRotation = Quaternion.Euler(0, 180, 0);
        officer.Play(Idle, 0, 0);
        saluting = dragged = false;
    }

    private void CreateStage()
    {
        // Keep the preview separate from gameplay lights, colliders and the player animator.
        stage = new GameObject("Pause portrait studio");
        stage.transform.position = Vector3.up * 5000;
        turntable = new GameObject("Turntable").transform;
        turntable.SetParent(stage.transform, false);
        officer = Instantiate(prefab, turntable, false);
        officer.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        turntable.gameObject.AddComponent<PortraitShadow>().Initialize(officer);
        officer.applyRootMotion = false;
        officer.updateMode = AnimatorUpdateMode.UnscaledTime;
        officer.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        foreach (var renderer in officer.GetComponentsInChildren<Renderer>())
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        var camera = new GameObject("Portrait camera").AddComponent<Camera>();
        camera.transform.SetParent(stage.transform, false);
        camera.transform.localRotation = Quaternion.Euler(11, 0, 0);
        camera.transform.localPosition = Vector3.up * .89f - camera.transform.forward * 4;
        camera.orthographic = true;
        camera.orthographicSize = 1.12f;
        camera.farClipPlane = 7;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.clear;
        portrait = new RenderTexture(624, 880, 24, RenderTextureFormat.ARGB32);
        camera.targetTexture = portrait;
        GetComponent<RawImage>().texture = portrait;
        var light = new GameObject("Portrait light").AddComponent<Light>();
        light.transform.SetParent(stage.transform, false);
        light.transform.localPosition = new Vector3(-1, 2.5f, -2);
        light.type = LightType.Point;
        light.range = 5;
        light.intensity = 10;
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (e.button == PointerEventData.InputButton.Left) dragged = false;
    }

    public void OnBeginDrag(PointerEventData e)
    {
        if (e.button != PointerEventData.InputButton.Left) return;
        dragged = true;
        e.eligibleForClick = false;
    }

    public void OnDrag(PointerEventData e)
    {
        if (e.button != PointerEventData.InputButton.Left) return;
        float width = GetComponent<RawImage>().canvas.scaleFactor * ((RectTransform)transform).rect.width;
        turntable.Rotate(0, -270 * e.delta.x / width, 0);
    }

    public void OnPointerClick(PointerEventData e)
    {
        if (e.button != PointerEventData.InputButton.Left || dragged || saluting) return;
        officer.CrossFadeInFixedTime(Salute, .12f, 0, 0);
        saluting = true;
    }

    private void Update()
    {
        if (!saluting || officer.IsInTransition(0)) return;
        var state = officer.GetCurrentAnimatorStateInfo(0);
        if (state.fullPathHash != Salute || state.normalizedTime < .98f) return;
        officer.CrossFadeInFixedTime(Idle, .16f, 0, 0);
        saluting = false;
    }

    private void OnDisable()
    {
        if (stage) stage.SetActive(false);
    }

    private void OnDestroy()
    {
        if (stage) Destroy(stage);
        if (portrait) Destroy(portrait);
    }
}
