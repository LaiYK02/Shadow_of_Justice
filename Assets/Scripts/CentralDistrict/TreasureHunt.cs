using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class TreasureHunt : MonoBehaviour
{
    private const int CompletionBonus = 100;
    private const float PopupDuration = 1.75f;
    private const float PopupFadeDuration = 0.25f;
    private const float CompletionHold = 3f;
    private const string Objective = "Collect all the treasures";

    [SerializeField] private CanvasGroup progressPanel;
    [SerializeField] private TMP_Text progressText;
    [SerializeField] private CanvasGroup objectiveSection;
    [SerializeField] private TMP_Text objectiveText;
    [SerializeField] private bool awardCompletionBonus = true;

    private int totalTreasures;
    private int foundTreasures;
    private bool showingCompletion;
    private bool completionRewardPending;
    private Coroutine progressRoutine;

    private HashSet<string> Pickups
    {
        get
        {
            string district = gameObject.scene.path;
            if (!DistrictTravelSession.CollectedTreasures.TryGetValue(district, out HashSet<string> pickups))
            {
                pickups = new HashSet<string>();
                DistrictTravelSession.CollectedTreasures.Add(district, pickups);
            }
            return pickups;
        }
    }

    private void Awake()
    {
        totalTreasures = GetComponentsInChildren<TreasureInteractable>(true).Length;
        foundTreasures = Pickups.Count;
        if (objectiveText != null)
            objectiveText.text = Objective;
        if (progressPanel != null)
            progressPanel.gameObject.SetActive(false);
    }

    internal bool WasCollected(string treasureName) => Pickups.Contains(treasureName);

    internal void RecordPickup(string treasureName, PlayerHUDController playerHUD)
    {
        if (!Pickups.Add(treasureName))
            return;

        foundTreasures = Pickups.Count;
        if (progressPanel != null && progressText != null)
        {
            progressText.text = $"{foundTreasures}/{totalTreasures}";
            if (progressRoutine != null)
                StopCoroutine(progressRoutine);
            progressRoutine = StartCoroutine(ShowProgress(playerHUD));
        }

        if (foundTreasures == totalTreasures)
        {
            completionRewardPending = awardCompletionBonus;
            StartCoroutine(ShowCompletion(playerHUD));
        }
    }

    private IEnumerator ShowProgress(PlayerHUDController playerHUD)
    {
        progressPanel.alpha = 1f;
        progressPanel.gameObject.SetActive(true);

        float remaining = PopupDuration;
        while (remaining > 0f)
        {
            yield return null;
            bool visible = playerHUD != null && playerHUD.IsVisible;
            if (visible)
                remaining -= Time.unscaledDeltaTime;
            progressPanel.alpha = visible ? Mathf.Clamp01(remaining / PopupFadeDuration) : 0f;
        }

        progressPanel.gameObject.SetActive(false);
        progressRoutine = null;
    }

    internal bool HasObjective => objectiveSection != null && totalTreasures > 0 &&
        (showingCompletion || foundTreasures < totalTreasures);

    internal float LayoutObjective(float top)
    {
        bool visible = HasObjective;
        if (objectiveSection == null)
            return top;
        if (objectiveSection.gameObject.activeSelf != visible)
            objectiveSection.gameObject.SetActive(visible);
        if (!visible)
            return top;

        var rect = (RectTransform)objectiveSection.transform;
        MissionPanelLayout.SetTop(rect, top);
        return top + rect.rect.height;
    }

    private IEnumerator ShowCompletion(PlayerHUDController playerHUD)
    {
        if (objectiveSection != null && objectiveText != null)
        {
            showingCompletion = true;
            objectiveText.fontStyle |= FontStyles.Strikethrough;
            float remaining = CompletionHold + PopupFadeDuration;
            while (remaining > 0f)
            {
                yield return null;
                if (objectiveSection.gameObject.activeInHierarchy && playerHUD.IsVisible)
                    remaining -= Time.unscaledDeltaTime;
                objectiveSection.alpha = Mathf.Clamp01(remaining / PopupFadeDuration);
            }
            showingCompletion = false;
        }
        SettleCompletionReward(playerHUD);
        GameSave.Autosave();
    }

    internal void SettleCompletionReward(PlayerHUDController playerHUD)
    {
        if (!completionRewardPending || playerHUD == null)
            return;
        completionRewardPending = false;
        playerHUD.AddRewards(CompletionBonus, 0);
    }
}
