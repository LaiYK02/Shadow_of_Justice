using System.Collections;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public sealed class StationEnding : MonoBehaviour
{
    [SerializeField] private RuntimeAnimatorController ensemble;
    [SerializeField] private Animator sheriff, officer, mira, merchant, farid, idris, azlan, suspect, malik;
    [SerializeField] private Animator male, female;

    private const int GoodStanding = 60;
    private Camera view;
    private DialogueManager dialogue;
    private EndingTitles titles;
    private Animator hero;
    private bool good;
    private bool honest;
    private Vector3 origin;

    // The station entrance faces south. Positive X is the Sheriff's left.
    private Vector3 At(float x, float y, float z) => origin + new Vector3(x, y, z);

    internal IEnumerator Play(DialogueManager conversations, Transform station, int reputation, TMP_FontAsset font)
    {
        good = reputation >= GoodStanding;
        GameSoundEffects.Instance?.Score?.BeginEnding(good);
        honest = DistrictTravelSession.FiledFullReport == true;
        dialogue = conversations;
        origin = station.position;
        titles = EndingTitles.Create(font);
        yield return titles.Fade(1, 0.7f);
        view = Camera.main;
        view.GetComponent<CinemachineBrain>().enabled = false;
        StageCast();
        float wide = Mathf.Max(9.6f, 16.8f / view.aspect);
        Frame(At(0.45f, 2.5f, -wide), At(0.45f, 1.04f, 0), 47);
        yield return new WaitForSecondsRealtime(1);
        yield return titles.Fade(0, 1);
        yield return new WaitForSecondsRealtime(1.1f);
        yield return Testimony();
        yield return Walk();
        yield return Closing();
        yield return titles.Fade(1, 1.3f);
        GameSoundEffects.Instance?.Score?.BeginCredits();
        yield return titles.Credits(good);
        MainMenuIntro.SkipNextIntro = true;
        SceneManager.LoadScene("MainMenu");
    }

    private void StageCast()
    {
        // Use presentation copies so even absent or detained characters can take part
        // without enabling their gameplay scripts or altering the saved case.
        foreach (var actor in FindObjectsByType<CharacterCombat>(FindObjectsSortMode.None))
            foreach (var renderer in actor.GetComponentsInChildren<Renderer>())
                renderer.enabled = false;

        sheriff = Place(sheriff, 0, 0, 180);
        officer = Place(officer, -1.45f, 0.12f, 169);
        mira = Place(mira, -2.7f, 0.1f, 160);
        merchant = Place(merchant, -4f, -0.1f, 154);
        farid = Place(farid, -5.35f, -0.4f, 148);
        idris = Place(idris, 2.45f, 0.1f, 199);
        azlan = Place(azlan, 3.75f, 0, 205);
        suspect = Place(suspect, 5f, -0.2f, 211);
        malik = Place(malik, 6.3f, -0.4f, 216);
        hero = Place(PlayerCharacterAppearance.SelectedCharacter == PlayableCharacter.Female ? female : male,
            0.4f, -4.55f, 0);
        hero.Play(good ? "Happy Idle" : "Sad Idle");
    }

    private Animator Place(Animator model, float x, float z, float yaw)
    {
        var actor = Instantiate(model, At(x, 0, z), Quaternion.Euler(0, yaw, 0), transform);
        actor.runtimeAnimatorController = ensemble;
        actor.applyRootMotion = false;
        actor.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        actor.Play("Idle1", 0, Mathf.Repeat(x * 0.37f, 1));
        return actor;
    }

    private IEnumerator Testimony()
    {
        yield return Speak(sheriff, "Sheriff", good
            ? "On your first day, I told you no one was above the law. Today, that includes the man who signed our orders."
            : honest ? "You filed the full report. But the earlier statements don’t stand up to scrutiny. The review of Imran’s case has stalled."
            : "Your signature closed Imran’s case as a dockside theft. Before you leave, listen to the people who have to live with that decision.", arc: -1.35f);

        yield return Speak(officer, "Fellow Officer", good
            ? "The review team has the originals. They’ve reopened Imran’s case. You made sure we could still prove what happened."
            : "I had to call Imran’s family this morning. They asked me what they were supposed to believe.");
        yield return Speak(mira, "Mira", good
            ? "I put my name on that statement because you put yours on the report. Tomorrow I’m opening the print shop again."
            : "I kept a copy of every page. How many more times do I have to tell the truth before somebody writes it down?");
        yield return Speak(merchant, "Merchant", good
            ? "People used to lower their voices when they passed this station. Today they came here to thank you."
            : "We sent our neighbours here for help. What do I tell the next one who comes to my counter?");
        yield return Speak(farid, "Farid", good
            ? "I thought the missing van was all you’d care about. You kept asking who sent it. That took nerve."
            : "You wanted an answer about that van. Now it’s your turn to answer for what’s in that file.");
        yield return Speak(suspect, "Suspicious Person", good
            ? "I ran because I was scared. You could’ve stopped looking once you caught me. You didn’t."
            : "You chased me through the streets. Who’s going to chase down the people who gave the orders?");
        yield return Speak(azlan, "Azlan", good
            ? "A captain’s word used to be enough to change a statement. You made him answer for every line."
            : "You know how easy it is to change a statement. You saw it happen at the workshop.");
        yield return Speak(idris, "Idris", good
            ? "Two manifests for one shipment. Thanks to you, the whole harbour knows why."
            : "Ask anyone at Gate C-17. We know what went through those gates. Read it back to us!");
        yield return Speak(malik, "Captain Malik", good
            ? "They’ve suspended me. You did what I should have done when I wore that badge."
            : honest ? "You brought them a file they can’t trust. And you thought it would be enough to bring me down?"
            : "You signed it, officer. You don’t get to put this all on me now.");

        yield return Speak(sheriff, "Sheriff", good
            ? "Officer, come stand here on my left. There’s something I want to say in front of everyone."
            : "Hand in your badge. Your service ends here. Turn around and walk away from this station.");
    }

    private IEnumerator Speak(Animator actor, string name, string line, float arc = 0)
    {
        var focus = actor.transform.position + Vector3.up * 1.35f;
        var cameraPosition = focus + actor.transform.forward * 2.85f + Vector3.up * 0.24f;
        float duration = Mathf.Clamp(Vector3.Distance(view.transform.position, cameraPosition) * 0.19f, 0.75f, 2.1f);
        yield return Move(cameraPosition, focus, 36, duration, arc);
        actor.CrossFadeInFixedTime(actor == sheriff ? "Talking1" : good ? "Clapping" :
            actor == mira || actor == idris || actor == suspect ? "Yelling Out" : "Yelling", 0.2f);
        yield return Say(name, line);
        actor.CrossFadeInFixedTime("Idle1", 0.32f);
    }

    private IEnumerator Say(string name, string line)
    {
        dialogue.StartStagedDialogue(new[] { new DialogueLine { speakerName = name, dialogueText = line } }, null);
        while (dialogue.IsPlaying)
            yield return null;
    }

    private void React()
    {
        int i = 0;
        foreach (var actor in new[] { officer, mira, merchant, farid, idris, azlan, suspect, malik })
        {
            string motion = good ? (i % 3 == 1 ? "Cheering" : "Clapping") :
                (i % 2 == 0 ? "Yelling" : "Yelling Out");
            actor.CrossFade(motion, 0.12f, 0, i++ * 0.113f);
        }
    }

    private IEnumerator Walk()
    {
        var body = hero.transform;
        var start = body.position;
        var end = good ? At(1.24f, 0, -0.02f) : At(0.4f, 0, -9.7f);
        var facing = Quaternion.LookRotation(end - start);
        var offset = new Vector3(good ? -1.2f : -0.38f, 1.58f, good ? -3.6f : -3.3f);
        React();
        yield return Move(start + offset, start + Vector3.up * 1.16f, 43f, 1.7f, -0.85f);
        yield return Turn(body, facing);
        titles.Prompt(good ? "Hold W to stand beside the Sheriff" : "Hold W to leave the station");
        bool walking = false;
        Vector2 angles = Vector2.zero;
        float distance = Vector3.Distance(start, end);
        float travelled = 0;
        while (travelled < distance)
        {
            float dt = Time.deltaTime;
            bool forward = GameControls.Held(Command.Forward);
            if (walking != forward)
            {
                walking = forward;
                string motion = good ? (walking ? "Happy Walk" : "Happy Idle") : (walking ? "Sad Walk" : "Sad Idle");
                hero.CrossFadeInFixedTime(motion, 0.18f);
            }
            if (walking)
                travelled = Mathf.Min(distance, travelled + dt * (good ? 1.32f : 0.92f));
            var point = Vector3.Lerp(start, end, travelled / distance);
            // The drive apron dips slightly below the pavement.
            if (Physics.Raycast(point + Vector3.up * 0.45f, Vector3.down, out var ground, 0.8f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                point.y = ground.point.y;
            body.position = point;
            var delta = Mouse.current?.delta.ReadValue() ?? Vector2.zero;
            angles += Vector2.ClampMagnitude(delta * 0.025f, 14f * dt);
            angles.x = Mathf.Clamp(angles.x, -10f, 10f);
            angles.y = Mathf.Clamp(angles.y, -5f, 5f);
            var center = point + Vector3.up * 1.16f;
            Frame(center + Quaternion.Euler(-angles.y, angles.x, 0) * (offset - Vector3.up * 1.16f), center, 43f);
            yield return null;
        }
        titles.Prompt(null);
        hero.CrossFadeInFixedTime(good ? "Happy Idle" : "Sad Idle", 0.22f);
    }

    private IEnumerator Closing()
    {
        if (good)
        {
            StartCoroutine(Turn(hero.transform, Quaternion.Euler(0, 198, 0)));
            yield return Move(At(0.6f, 1.56f, -4.6f), At(0.6f, 1.16f, 0), 45, 1.2f);
            sheriff.CrossFadeInFixedTime("Talking1", 0.25f);
            yield return Say("Sheriff", "You held this station to the same law we ask everyone else to follow. Thank you for serving the people of Malaysia.");
            sheriff.CrossFadeInFixedTime("Clapping", 0.25f);
        }
        else
        {
            yield return Move(At(0, 1.4f, -13.7f), hero.transform.position + Vector3.up, 42, 1.2f);
        }
        yield return new WaitForSeconds(1);
        yield return Move(At(0, 2.4f, -14), At(0, 8.5f, 4.3f), 39, 3.9f);
        yield return new WaitForSeconds(1);
    }

    private static IEnumerator Turn(Transform body, Quaternion target)
    {
        var initial = body.rotation;
        for (float t = 0; t < 1; t += Time.deltaTime / 0.85f)
        {
            body.rotation = Quaternion.Slerp(initial, target, Mathf.SmoothStep(0, 1, t));
            yield return null;
        }
        body.rotation = target;
    }

    private void Frame(Vector3 position, Vector3 focus, float fov)
    {
        view.transform.SetPositionAndRotation(position, Quaternion.LookRotation(focus - position));
        view.fieldOfView = fov;
    }

    private IEnumerator Move(Vector3 position, Vector3 focus, float fov, float duration, float arc = 0)
    {
        var from = view.transform.position;
        var rotation = view.transform.rotation;
        var target = Quaternion.LookRotation(focus - position);
        var lens = view.fieldOfView;
        for (float t = 0; t < 1; t += Time.deltaTime / duration)
        {
            float k = Mathf.SmoothStep(0, 1, t);
            // Swing around the player's shoulder when crossing the line of the crowd.
            var path = Vector3.Lerp(from, position, k) + Vector3.right * (arc * 4 * k * (1 - k));
            view.transform.SetPositionAndRotation(path, Quaternion.Slerp(rotation, target, k));
            view.fieldOfView = Mathf.Lerp(lens, fov, k);
            yield return null;
        }
        Frame(position, focus, fov);
    }
}
