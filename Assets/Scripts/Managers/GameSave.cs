using System;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;

internal static class GameSave
{
    [Serializable]
    internal sealed class Data
    {
        public int version;
        public District district;
        public PlayableCharacter character;
        public Vector3 position;
        public float yaw;
        public PlayerTravelProgress.State player;
        public int[] upgrades;
        public DistrictTravelSession.Story story;
        public DistrictClock clock;
        public bool firstStarted, awaitingOfficer, arrested;
        public int firstEvidence;
    }

    internal static Data Loading;
    private static string Slot => Path.Combine(Application.persistentDataPath, "progress.json");

    internal static Data Read()
    {
        return ReadFile(Slot) ?? ReadFile(Slot + ".bak");
    }

    private static Data ReadFile(string path)
    {
        if (!File.Exists(path))
            return null;
        try
        {
            var data = JsonUtility.FromJson<Data>(File.ReadAllText(path));
            if (data == null || data.version != 1 || data.story?.treasures == null ||
                !Enum.IsDefined(typeof(District), data.district) ||
                !Enum.IsDefined(typeof(PlayableCharacter), data.character) ||
                !Application.CanStreamedLevelBeLoaded(data.district.ToString()) ||
                !MerchantShop.ValidUpgrades(data.upgrades) || data.player.MaxHealth <= 0 ||
                data.player.Health <= 0 || data.player.MaxEnergy <= 0 ||
                !float.IsFinite(data.position.sqrMagnitude) || !float.IsFinite(data.yaw) ||
                data.story.treasures.Exists(t => t == null || string.IsNullOrEmpty(t.scene) || t.pickups == null))
                return null;
            return data;
        }
        catch (Exception error)
        {
            Debug.LogWarning("Unable to read saved game. " + error.Message);
            return null;
        }
    }

    internal static void Autosave()
    {
        var player = Object.FindFirstObjectByType<PlayerTravelProgress>();
        if (player != null)
            player.StartCoroutine(SaveWhenSafe(player));
    }

    private static System.Collections.IEnumerator SaveWhenSafe(PlayerTravelProgress player)
    {
        // A reward can land during the last attack animation. Never write mid-fight.
        while (player.InCombat)
            yield return null;
        if (Write(player))
            SaveIndicator.Show();
        else
            SaveIndicator.ShowError();
    }

    internal static bool Write(PlayerTravelProgress player)
    {
        if (player == null || player.InCombat)
            return false;

        try
        {
            var hud = Object.FindFirstObjectByType<PlayerHUDController>();
            Object.FindFirstObjectByType<TreasureHunt>()?.SettleCompletionReward(hud);
            var data = new Data
            {
                version = 1,
                clock = DistrictTravelSession.Clock,
                district = player.District,
                character = PlayerCharacterAppearance.SelectedCharacter,
                position = player.transform.position,
                yaw = player.transform.eulerAngles.y,
                player = player.Capture(),
                upgrades = MerchantShop.CaptureUpgrades(),
                story = DistrictTravelSession.CaptureStory()
            };
            Object.FindFirstObjectByType<MissionFlowController>()?.CaptureFirstMission(data);

            // Validate the staged file before replacing a playable save.
            string path = Slot;
            string temp = path + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(data));
            if (ReadFile(temp) == null)
                return false;
            if (File.Exists(path))
                File.Replace(temp, path, ReadFile(path) == null ? null : path + ".bak");
            else
                File.Move(temp, path);
            return true;
        }
        catch (Exception error)
        {
            Debug.LogWarning("Unable to save game. " + error.Message);
            return false;
        }
    }
}
