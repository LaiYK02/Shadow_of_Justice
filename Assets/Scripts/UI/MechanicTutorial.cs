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
        ("PerfectDodge", "Perfect dodge", "Tap Space just before impact", "Regain energy. Left click in slow motion to drop kick.")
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
        if (video)
        {
            video.started -= OnStarted;
            video.Stop();
        }
        Time.timeScale = previousScale;
    }
}
