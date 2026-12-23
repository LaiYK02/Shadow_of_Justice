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
        ("Kick", "Flying kick", "Hold {forward} + {run}, then press {attack}", "Use a flying kick to hit the fleeing suspect."),
        ("Strike", "Attack", "Press {attack}", "Face your opponent and strike at close range."),
        ("Guard", "Block", "Hold {block}", "Face the attack. Each blocked hit costs energy."),
        ("Parry", "Perfect block", "Tap {block}", "Tap just before impact to stun the attacker."),
        ("LockOn", "Lock on", "Press {lock}", "Keep an enemy in view. Press again to release."),
        ("Roll", "Quick roll", "Move with {move} and tap {dodge}", "Rolling costs energy. Only the first part avoids damage."),
        ("PerfectDodge", "Perfect dodge", "Tap {dodge} just before impact", "Regain energy. Press {attack} in slow motion to drop kick.")
    };

    private float previousScale;
    private MonoBehaviour host;
    [SerializeField] private VideoPlayer video;
    [SerializeField] private RawImage screen;
    [SerializeField] private TMP_Text title, input, tip, footer;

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
                    panel = Instantiate(Resources.Load<MechanicTutorial>("UI/Mechanic Tutorial"), owner.transform, false);
                    panel.name = "Mechanic Tutorial";
                    panel.Open(owner);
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

    private static bool ContinuePressed() =>
        GameControls.Pressed(Command.Dodge) || GameControls.Pressed(Command.Pause);

    private void Update()
    {
        // A disabled mission can stop its coroutine without deactivating its GameObject.
        if (host && host.isActiveAndEnabled) return;
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    private void Open(MonoBehaviour owner)
    {
        var scaler = GetComponent<CanvasScaler>();
        GameFrame.CreateContent(scaler, scaler.referenceResolution);
        host = owner;
        PlayerHitStop.ReleaseForTimeScaleChange();
        previousScale = Time.timeScale;
        Time.timeScale = 0f;
        video.started += OnStarted;
    }

    private void PlayLesson(int index, int start, int end)
    {
        var lesson = Lessons[index];
        title.text = lesson.title;
        string Format(string line) => line
            .Replace("{move}", GameControls.Directions)
            .Replace("{forward}", GameControls.Label(Command.Forward))
            .Replace("{run}", GameControls.Label(Command.Sprint))
            .Replace("{attack}", GameControls.Label(Command.Attack))
            .Replace("{block}", GameControls.Label(Command.Block))
            .Replace("{lock}", GameControls.Label(Command.Lock))
            .Replace("{dodge}", GameControls.Label(Command.Dodge));
        input.text = Format(lesson.input);
        tip.text = Format(lesson.tip);
        string counter = end - start > 1 ? $"{index - start + 1} / {end - start}       " : "";
        footer.text = counter + $"{GameControls.Label(Command.Dodge)} or {GameControls.Label(Command.Pause)} to continue";
        foreach (var label in new[] {input, tip, footer})
        {
            label.enableAutoSizing = true;
            label.fontSizeMin = 16;
        }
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
        if (video)
        {
            video.started -= OnStarted;
            video.Stop();
        }
        Time.timeScale = previousScale;
    }
}
