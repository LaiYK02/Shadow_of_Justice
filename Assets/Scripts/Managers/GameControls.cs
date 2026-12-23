using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.UI;

internal enum Command
{
    Forward, Left, Backward, Right, Sprint, Dodge, Interact,
    Hints, Status, Attack, Block, Lock, Submit, Pause
}

internal static class GameControls
{
    private static readonly string[] MovePaths = {"<Keyboard>/w", "<Keyboard>/a", "<Keyboard>/s", "<Keyboard>/d"};
    private const string Preference = "Settings.Controls.";
    private const int MouseLeft = 1000, MouseRight = 1001, MouseMiddle = 1002;
    private static readonly int[] Defaults =
    {
        (int)Key.W, (int)Key.A, (int)Key.S, (int)Key.D, (int)Key.LeftShift, (int)Key.Space,
        (int)Key.E, (int)Key.Q, (int)Key.Tab, MouseLeft, MouseRight, MouseMiddle,
        (int)Key.Enter, (int)Key.Escape
    };
    private static int[] bindings;
    private static int consumedFrame = -1;
    internal static bool Capturing { get; set; }
    internal static int Revision { get; private set; }
    internal static bool Muted => Capturing || consumedFrame == Time.frameCount;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Load()
    {
        Capturing = false;
        consumedFrame = -1;
        bindings = (int[])Defaults.Clone();
        for (int i = 0; i < bindings.Length; i++)
        {
            int code = PlayerPrefs.GetInt(Preference + (Command)i, Defaults[i]);
            if ((code > 0 && Enum.IsDefined(typeof(Key), code)) ||
                (i < (int)Command.Submit && code >= MouseLeft && code <= 1004))
                bindings[i] = code;
        }
        Revision++;
    }

    internal static void Consume() => consumedFrame = Time.frameCount;
    private static ButtonControl Button(int code) => code switch
    {
        MouseLeft => Mouse.current?.leftButton,
        MouseRight => Mouse.current?.rightButton,
        MouseMiddle => Mouse.current?.middleButton,
        1003 => Mouse.current?.backButton,
        1004 => Mouse.current?.forwardButton,
        _ => Keyboard.current?[(Key)code]
    };

    internal static bool Pressed(Command action) =>
        !Muted && Button(bindings[(int)action])?.wasPressedThisFrame == true;

    internal static bool Held(Command action)
    {
        if (Muted) return false;
        int code = bindings[(int)action];
        return Button(code)?.isPressed == true ||
            (action == Command.Sprint && code == (int)Key.LeftShift &&
             Array.IndexOf(bindings, (int)Key.RightShift) < 0 && Keyboard.current?.rightShiftKey.isPressed == true);
    }

    internal static string Label(Command action)
    {
        int code = bindings[(int)action];
        return code switch
        {
            MouseLeft => "Left Mouse", MouseRight => "Right Mouse", MouseMiddle => "Middle Mouse",
            1003 => "Mouse 4", 1004 => "Mouse 5",
            (int)Key.Escape => "Esc", (int)Key.Enter => "Enter", (int)Key.Space => "Space",
            (int)Key.LeftShift => "L Shift", (int)Key.RightShift => "R Shift",
            (int)Key.LeftCtrl => "L Ctrl", (int)Key.RightCtrl => "R Ctrl",
            (int)Key.Backspace => "Backspace", (int)Key.Tab => "Tab",
            (int)Key.UpArrow => "Up", (int)Key.DownArrow => "Down",
            (int)Key.LeftArrow => "Left", (int)Key.RightArrow => "Right",
            _ => Button(code)?.displayName ?? ((Key)code).ToString()
        };
    }

    internal static string Directions => $"{Label(Command.Forward)} / {Label(Command.Left)} / {Label(Command.Backward)} / {Label(Command.Right)}";

    internal static int Listen()
    {
        if (Keyboard.current != null)
            foreach (var key in Keyboard.current.allKeys)
                if (key.wasPressedThisFrame) return (int)key.keyCode;
        for (int code = MouseLeft; code <= 1004; code++)
            if (Button(code)?.wasPressedThisFrame == true) return code;
        return 0;
    }

    internal static bool Bind(Command action, int code)
    {
        int index = (int)action;
        int other = Array.IndexOf(bindings, code);
        // Menu commands must remain usable independently of pointer clicks.
        if ((action >= Command.Submit && code >= MouseLeft) ||
            (other >= (int)Command.Submit && bindings[index] >= MouseLeft)) return false;
        if (other >= 0) bindings[other] = bindings[index];
        bindings[index] = code;
        Save();
        return true;
    }

    internal static void Reset()
    {
        Array.Copy(Defaults, bindings, Defaults.Length);
        Save();
    }

    private static void Save()
    {
        for (int i = 0; i < bindings.Length; i++)
            PlayerPrefs.SetInt(Preference + (Command)i, bindings[i]);
        PlayerPrefs.Save();
        Revision++;
        Consume();
    }

    internal static void ApplyNavigation(InputSystemUIInputModule ui)
    {
        string PathFor(Command action)
        {
            int code = bindings[(int)action];
            return code >= MouseLeft ? "" : "<Keyboard>/" + (Button(code)?.name ?? ((Key)code).ToString());
        }
        var move = ui.move.action;
        for (int i = 0; i < move.bindings.Count; i++)
        {
            string path = move.bindings[i].path;
            if (!path.StartsWith("<Keyboard>/")) continue;
            int direction = Array.IndexOf(MovePaths, path);
            string mapped = direction >= 0 ? PathFor((Command)direction) : path;
            if (direction < 0)
                foreach (Command action in Enum.GetValues(typeof(Command)))
                    if (PathFor(action) == path) mapped = "";
            move.ApplyBindingOverride(i, mapped);
        }
        // The default */{Submit} and */{Cancel} bindings include the old keyboard keys.
        ui.submit.action.ApplyBindingOverride(0, PathFor(Command.Submit));
        ui.cancel.action.ApplyBindingOverride(0, PathFor(Command.Pause));
    }
}
