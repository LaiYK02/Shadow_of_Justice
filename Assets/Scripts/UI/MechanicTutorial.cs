using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Each bit belongs to a saved game. Keep lesson indices stable.
internal sealed class MechanicTutorial : MonoBehaviour
{
    private static readonly (string clip, string title, string input, string tip)[] Lessons =
    {
        ("Kick", "Flying kick", "Hold W + Shift, then left click", "Use a flying kick to hit the fleeing suspect."),
        ("Strike", "Attack", "Left click", "Face your opponent and strike at close range."),
        ("Guard", "Block", "Hold right mouse", "Face the attack. Each blocked hit costs energy."),
        ("Parry", "Perfect block", "Tap right mouse", "Tap just before impact to stun the attacker."),
        ("LockOn", "Lock on", "Click mouse wheel", "Keep an enemy in view. Click again to release."),
        ("Roll", "Quick roll", "Move with WASD and tap Space", "Rolling costs energy. Only the first part avoids damage."),
        ("PerfectDodge", "Perfect dodge", "Tap Space just before impact", "Dodge in place to slow time and regain energy.")
    };

    private float previousScale;
    private MonoBehaviour host;
    private VideoPlayer video;
    private RawImage screen;
    private TMP_Text title, input, tip, footer;

    internal static IEnumerator Show(MonoBehaviour owner, bool chase = false)
    {
        int start = chase ? 0 : 1;
        int end = chase ? 1 : Lessons.Length;
        MechanicTutorial panel = null;
        try
        {
            for (int i = start; i < end; i++)
            {
                if ((DistrictTravelSession.SeenLessons & (1 << i)) != 0) continue;
                if (!panel)
                {
                    var root = new GameObject("Mechanic Tutorial", typeof(RectTransform), typeof(Canvas));
                    root.transform.SetParent(owner.transform, false);
                    panel = root.AddComponent<MechanicTutorial>();
                    panel.Build(owner);
                }
                panel.PlayLesson(i, start, end);
                do
                {
                    yield return null;
                    if (!panel || !owner.isActiveAndEnabled) yield break;
                } while (!ContinuePressed());
                DistrictTravelSession.SeenLessons |= 1 << i;
            }
        }
        finally
        {
            if (panel)
            {
                panel.gameObject.SetActive(false);
                Destroy(panel.gameObject);
            }
        }
    }

    private static bool ContinuePressed()
    {
#if ENABLE_INPUT_SYSTEM
        var keys = Keyboard.current;
        if (keys != null && (keys.spaceKey.wasPressedThisFrame || keys.escapeKey.wasPressedThisFrame))
            return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape);
#else
        return false;
#endif
    }

    private void Update()
    {
        // A disabled mission can stop its coroutine without deactivating its GameObject.
        if (host && host.isActiveAndEnabled) return;
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    private void Build(MonoBehaviour owner)
    {
        host = owner;
        PlayerHitStop.ReleaseForTimeScaleChange();
        previousScale = Time.timeScale;
        Time.timeScale = 0f;
        var canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        var shade = Element<Image>("Dimmer", 0, 0, 0);
        shade.rectTransform.anchorMin = Vector2.zero;
        shade.rectTransform.anchorMax = Vector2.one;
        shade.color = new Color(.012f, .018f, .04f, .78f);
        PosterPanels.Card(Element<Image>("Lesson", 844, 772, 0), 1f);
        title = Label("Action", 315, 48);
        screen = Element<RawImage>("Demonstration", 768, 432, 42);
        screen.color = Color.black;
        input = Label("Controls", -222, 34);
        input.color = new Color32(255, 204, 105, 255);
        tip = Label("Explanation", -274, 25);
        footer = Label("Continue", -339, 21);
        footer.color = new Color32(183, 201, 220, 255);
        video = gameObject.AddComponent<VideoPlayer>();
        video.playOnAwake = false;
        video.isLooping = true;
        video.audioOutputMode = VideoAudioOutputMode.None;
        video.renderMode = VideoRenderMode.APIOnly;
        video.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
        video.started += OnStarted;
    }

    private T Element<T>(string label, float width, float height, float y) where T : Graphic
    {
        var rect = new GameObject(label, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(transform, false);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(0, y);
        var graphic = rect.gameObject.AddComponent<T>();
        graphic.raycastTarget = false;
        return graphic;
    }

    private TMP_Text Label(string label, float y, float size)
    {
        var text = Element<TextMeshProUGUI>(label, 768, size * 1.5f, y);
        text.font = PosterTypography.Display;
        text.alignment = TextAlignmentOptions.Center;
        text.enableAutoSizing = true;
        text.fontSizeMin = 16;
        text.fontSizeMax = size;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        return text;
    }

    private void PlayLesson(int index, int start, int end)
    {
        var lesson = Lessons[index];
        title.text = lesson.title;
        input.text = lesson.input;
        tip.text = lesson.tip;
        string counter = end - start > 1 ? $"{index - start + 1} / {end - start}       " : "";
        footer.text = counter + "Space or Esc to continue";
        screen.texture = null;
        screen.color = Color.black;
        video.Stop();
        video.clip = Resources.Load<VideoClip>("Lessons/" + lesson.clip);
        if (video.clip) video.Play();
    }

    private void OnStarted(VideoPlayer source)
    {
        screen.texture = source.texture;
        screen.color = Color.white;
    }

    private void OnDisable()
    {
        if (video) video.Stop();
        Time.timeScale = previousScale;
    }
}
