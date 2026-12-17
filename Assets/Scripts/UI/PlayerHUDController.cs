using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>Shows player HUD elements only during active gameplay.</summary>
public class PlayerHUDController : MonoBehaviour
{
    [SerializeField] private DialogueManager dialogueManager;
    [SerializeField] private GameObject[] hudElements;

    [Header("Rewards")]
    [SerializeField] private TMP_Text coinText;
    [SerializeField] private TMP_Text coinChangeText;
    [SerializeField] private Slider reputationBar;
    [SerializeField] private CanvasGroup coinPanel;
    [SerializeField] private CanvasGroup reputationPanel;
    [SerializeField, Min(0)] private int startingCoins = 10;
    [SerializeField, Range(0, 100)] private int startingReputation = 50;

    private const int MaxReputation = 100;
    private const float RewardDuration = 1.5f;
    private const float CoinTravelDuration = 0.65f;
    private const float CoinCountDuration = 0.8f;
    private const float CoinTravelDistance = 50f;
    private const float ReputationZoomDuration = 0.25f;
    private const float ReputationScale = 1.15f;
    private const float RewardIdleDelay = 3f;
    private const float RewardFadeDuration = 0.25f;
    private static readonly Color CoinGainColor = new Color32(255, 213, 92, 255);
    private static readonly Color CoinLossColor = new Color32(255, 96, 87, 255);

    private bool dialogueActive;
    private bool cutsceneActive;
    private bool choiceActive;
    private bool missionBannerActive;
    private bool shopActive;
    private int shopSpent;
    private bool pauseMenuActive;
    private bool travelMenuActive;
    private bool respawnActive;
    private int displayedCoins = -1;
    private float displayedReputation;
    private ReputationMeter reputationMeter;
    private readonly Queue<int> pendingCoinBalances = new();
    private Coroutine coinAnimation;
    private Coroutine reputationAnimation;
    private Vector2 coinChangeDestination;
    private Vector3 normalReputationScale;
    private float coinTimeRemaining = RewardIdleDelay;
    private float reputationTimeRemaining = RewardIdleDelay;
    private double lastRewardUpdate;

    internal int RegularCoins { get; private set; }
    public int Coins => DeveloperMode.Has(DeveloperOption.Millionaire) ? DeveloperMode.MillionaireBalance : RegularCoins;
    public int Reputation { get; private set; }

    public bool IsVisible => isActiveAndEnabled && !dialogueActive && !cutsceneActive &&
        !choiceActive && !missionBannerActive && !shopActive && !pauseMenuActive && !travelMenuActive && !respawnActive;

    private void Awake()
    {
        PlayerStatRail.Build(coinPanel, coinText);
        RegularCoins = Mathf.Max(0, startingCoins);
        Reputation = Mathf.Clamp(startingReputation, 0, MaxReputation);
        if (reputationBar != null)
        {
            reputationMeter = ReputationMeter.Build(reputationBar);
            normalReputationScale = reputationBar.transform.localScale;
        }
        if (coinChangeText != null)
        {
            coinChangeDestination = coinChangeText.rectTransform.anchoredPosition;
            coinChangeText.gameObject.SetActive(false);
        }
        ShowCoins(Coins);
        ShowReputation(Reputation, 1f);
    }

    private void OnEnable()
    {
        lastRewardUpdate = Time.realtimeSinceStartupAsDouble;
        if (dialogueManager != null)
        {
            dialogueActive = dialogueManager.IsPlaying;
            dialogueManager.DialogueStarted += HandleDialogueStarted;
            dialogueManager.DialogueEnded += HandleDialogueEnded;
        }

        RefreshVisibility();
    }

    private void Update()
    {
        // A scene can become active partway through a frame that includes loading time.
        double now = Time.realtimeSinceStartupAsDouble;
        float elapsed = (float)(now - lastRewardUpdate);
        lastRewardUpdate = now;
        if (!IsVisible)
            return;

        bool tabPressed = TabPressed();
        UpdateRewardPanel(coinPanel, ref coinTimeRemaining, tabPressed || coinAnimation != null, elapsed);
        UpdateRewardPanel(reputationPanel, ref reputationTimeRemaining, tabPressed || reputationAnimation != null, elapsed);
    }

    private static void UpdateRewardPanel(CanvasGroup panel, ref float remaining, bool show, float elapsed)
    {
        if (panel == null)
            return;

        remaining = show ? RewardIdleDelay : Mathf.Max(0f, remaining - elapsed);
        panel.alpha = Mathf.MoveTowards(panel.alpha, remaining > 0f ? 1f : 0f,
            elapsed / RewardFadeDuration);
    }

    private static bool TabPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame)
            return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.Tab);
#else
        return false;
#endif
    }

    private void OnDisable()
    {
        if (dialogueManager != null)
        {
            dialogueManager.DialogueStarted -= HandleDialogueStarted;
            dialogueManager.DialogueEnded -= HandleDialogueEnded;
        }

        if (coinAnimation != null)
        {
            StopCoroutine(coinAnimation);
            coinAnimation = null;
            pendingCoinBalances.Clear();
            if (coinChangeText != null)
                coinChangeText.gameObject.SetActive(false);
            ShowCoins(Coins);
        }

        if (reputationAnimation != null)
        {
            StopCoroutine(reputationAnimation);
            reputationAnimation = null;
            ShowReputation(Reputation, 1f);
        }
    }

    public void SetCutsceneActive(bool active)
    {
        cutsceneActive = active;
        RefreshVisibility();
    }

    public void SetChoiceActive(bool active)
    {
        choiceActive = active;
        RefreshVisibility();
    }

    public void SetMissionBannerActive(bool active)
    {
        missionBannerActive = active;
        RefreshVisibility();
    }

    internal void SetShopActive(bool active)
    {
        shopActive = active;
        RefreshVisibility();
        if (!active && shopSpent > 0)
        {
            shopSpent = 0;
            if (isActiveAndEnabled)
                QueueBalance(Coins);
            else
                ShowCoins(Coins);
        }
    }

    internal void SetPauseMenuActive(bool active)
    {
        pauseMenuActive = active;
        RefreshVisibility();
    }

    internal bool TrySpendCoins(int price)
    {
        if (price <= 0 || Coins < price)
            return false;

        // Persist each purchase immediately, but animate the whole visit on exit.
        if (!shopActive)
            AddRewards(-price, 0);
        else if (!DeveloperMode.Has(DeveloperOption.Millionaire))
        {
            RegularCoins -= price;
            shopSpent += price;
        }
        return true;
    }

    internal void SetRespawnActive(bool active)
    {
        respawnActive = active;
        RefreshVisibility();
    }

    internal void SetTravelMenuActive(bool active)
    {
        travelMenuActive = active;
        RefreshVisibility();
    }

    internal void RestoreTravelBalances(int coins, int reputation)
    {
        RegularCoins = coins;
        Reputation = reputation;
        ShowCoins(Coins);
        ShowReputation(Reputation, 1f);
    }

    internal void RefreshDeveloperCoins()
    {
        if (coinAnimation != null)
        {
            StopCoroutine(coinAnimation);
            coinAnimation = null;
        }
        pendingCoinBalances.Clear();
        if (coinChangeText != null)
            coinChangeText.gameObject.SetActive(false);
        if (Coins != displayedCoins)
            coinTimeRemaining = RewardIdleDelay;
        ShowCoins(Coins);
    }

    public void AddRewards(int coinDelta, int reputationDelta)
    {
        int nextCoins = DeveloperMode.Has(DeveloperOption.Millionaire)
            ? RegularCoins
            : (int)Math.Clamp((long)RegularCoins + coinDelta, 0L, int.MaxValue);
        int nextReputation = (int)Math.Clamp((long)Reputation + reputationDelta, 0L, MaxReputation);
        bool coinsChanged = nextCoins != RegularCoins;
        bool reputationChanged = nextReputation != Reputation;
        if (!coinsChanged && !reputationChanged)
            return;

        RegularCoins = nextCoins;
        Reputation = nextReputation;
        if (!isActiveAndEnabled)
        {
            ShowCoins(Coins);
            ShowReputation(Reputation, 1f);
            return;
        }

        if (coinsChanged)
            QueueBalance(Coins + shopSpent);

        if (reputationChanged)
        {
            if (reputationAnimation != null)
                StopCoroutine(reputationAnimation);
            reputationAnimation = StartCoroutine(AnimateReputation(displayedReputation));
        }
    }

    private void QueueBalance(int balance)
    {
        pendingCoinBalances.Enqueue(balance);
        if (coinAnimation == null)
            coinAnimation = StartCoroutine(AnimateCoinChanges());
    }

    private IEnumerator AnimateCoinChanges()
    {
        // Keep each gain or loss visible even if several transactions arrive close together.
        while (pendingCoinBalances.Count > 0)
        {
            int from = displayedCoins;
            int to = pendingCoinBalances.Dequeue();
            if (coinChangeText != null)
                yield return FloatCoinChange(to - from);

            while (!IsVisible)
                yield return null;
            if (to > from)
                GameSoundEffects.Instance?.PlayCoinAdded();

            for (float elapsed = 0f; elapsed < CoinCountDuration;)
            {
                yield return null;
                if (!IsVisible)
                    continue;

                elapsed += Time.unscaledDeltaTime;
                float progress = Mathf.SmoothStep(0f, 1f, elapsed / CoinCountDuration);
                ShowCoins((int)Math.Round(from + ((double)to - from) * progress));
            }

            ShowCoins(to);
        }

        coinAnimation = null;
    }

    private IEnumerator FloatCoinChange(int change)
    {
        while (!IsVisible)
            yield return null;

        RectTransform rect = coinChangeText.rectTransform;
        Vector2 origin = coinChangeDestination - Vector2.up * CoinTravelDistance;
        Color color = change > 0 ? CoinGainColor : CoinLossColor;
        coinChangeText.text = change.ToString("+0;-0");
        coinChangeText.color = color;
        rect.anchoredPosition = origin;
        coinChangeText.gameObject.SetActive(true);

        for (float elapsed = 0f; elapsed < CoinTravelDuration;)
        {
            yield return null;
            if (!IsVisible)
                continue;

            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / CoinTravelDuration);
            rect.anchoredPosition = Vector2.Lerp(origin, coinChangeDestination, Mathf.SmoothStep(0f, 1f, progress));
            color.a = Mathf.SmoothStep(1f, 0f, (progress - 0.45f) / 0.55f);
            coinChangeText.color = color;
        }

        coinChangeText.gameObject.SetActive(false);
    }

    private IEnumerator AnimateReputation(float fromReputation)
    {
        bool reputationChanged = !Mathf.Approximately(fromReputation, Reputation);
        for (float elapsed = 0f; elapsed < RewardDuration;)
        {
            yield return null;
            if (!IsVisible)
                continue;

            elapsed = Mathf.Min(elapsed + Time.unscaledDeltaTime, RewardDuration);
            float reputationProgress = (elapsed - ReputationZoomDuration) /
                (RewardDuration - 2f * ReputationZoomDuration);
            float zoom = reputationChanged
                ? Mathf.SmoothStep(1f, ReputationScale,
                    Mathf.Min(elapsed, RewardDuration - elapsed) / ReputationZoomDuration)
                : 1f;

            float reputation = Mathf.SmoothStep(fromReputation, Reputation, reputationProgress);
            ShowReputation(reputation, zoom);
        }

        ShowReputation(Reputation, 1f);
        reputationAnimation = null;
    }

    private void ShowCoins(int coins)
    {
        if (coins != displayedCoins && coinText != null)
            coinText.text = coins.ToString();
        displayedCoins = coins;
    }

    private void ShowReputation(float reputation, float zoom)
    {
        displayedReputation = reputation;

        if (reputationBar != null)
        {
            reputationBar.SetValueWithoutNotify(Mathf.Lerp(reputationBar.minValue, reputationBar.maxValue,
                reputation / MaxReputation));
            reputationBar.transform.localScale = normalReputationScale * zoom;
            reputationMeter.SetStanding(reputationBar.normalizedValue);
        }
    }

    private void HandleDialogueStarted()
    {
        dialogueActive = true;
        RefreshVisibility();
    }

    private void HandleDialogueEnded()
    {
        dialogueActive = false;
        RefreshVisibility();
    }

    private void RefreshVisibility()
    {
        bool visible = IsVisible;
        if (hudElements == null)
            return;

        foreach (GameObject element in hudElements)
        {
            if (element != null)
                element.SetActive(visible);
        }
    }
}
