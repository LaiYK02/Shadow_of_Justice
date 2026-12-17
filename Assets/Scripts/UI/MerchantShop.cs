using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public sealed class MerchantShop : MonoBehaviour
{
    [System.Serializable]
    private sealed class UpgradeRow
    {
        public Button button;
        public Image accent;
        public TMP_Text level;
        public Sprite preview;
    }

    private enum Stat { Health, Energy, EnergyRecovery, Attack, FlyingKick }

    private const int MaxLevel = 5;
    private const float BarGrowth = 36f;
    private const float FeedbackDuration = 0.7f;
    private const float MessageDuration = 2f;
    private static readonly int Thinking = Animator.StringToHash("IsThinking");
    private const float ShakeDuration = 0.32f;
    private static readonly string[] StatNames =
        { "Max Health", "Max Energy", "Energy Refill Speed", "Attack Damage", "Flying Kick Damage" };
    private static readonly string[] StatUnits = { " health", " energy", " energy/sec", " damage", " damage" };
    private static readonly int[] StatIncreases = { 20, 20, 3, 5, 5 };
    private static readonly int[] Prices = { 100, 200, 350, 500 };
    private static readonly int Talking = Animator.StringToHash("IsTalking");
    private static readonly Color PurchaseColor = new Color32(249, 198, 111, 255);
    private static readonly Color UnavailableColor = new Color32(182, 200, 212, 255);
    private static readonly Color SuccessColor = new Color32(146, 224, 200, 255);
    private static readonly Color WarningColor = new Color32(255, 151, 137, 255);

    [SerializeField] private PlayerHUDController hud;
    [SerializeField] private CharacterCombat combat;
    [SerializeField] private PlayerMovement movement;
    [SerializeField] private PlayerInteractionManager interaction;
    [SerializeField] private ThirdPersonCameraLook cameraLook;
    [SerializeField] private CinemachineBrain cameraBrain;
    [SerializeField] private CinemachineCamera shopCamera;
    [SerializeField] private Animator merchantAnimator;
    [SerializeField] private RectTransform healthBar;
    [SerializeField] private RectTransform energyBar;
    [SerializeField] private GameObject panel;
    [SerializeField] private RectTransform window;
    [SerializeField] private UpgradeRow[] rows;
    [SerializeField] private TMP_Text balance;
    [SerializeField] private TMP_Text coinChange;
    [SerializeField] private TMP_Text feedback;
    [SerializeField] private TMP_Text statName;
    [SerializeField] private TMP_Text levelChange;
    [SerializeField] private TMP_Text statChange;
    [SerializeField] private TMP_Text purchaseLabel;
    [SerializeField] private Image preview;
    [SerializeField] private GameObject barComparison;
    [SerializeField] private Image[] comparisonFrames;
    [SerializeField] private Image[] comparisonFills;
    [SerializeField] private TMP_Text[] comparisonLabels;
    [SerializeField] private Image previewFlash;
    [SerializeField] private Button purchase;
    [SerializeField] private Button close;

    private static readonly int[] purchases = new int[StatNames.Length];

    internal static int[] CaptureUpgrades() => (int[])purchases.Clone();
    internal static void RestoreUpgrades(int[] saved) => saved.CopyTo(purchases, 0);
    internal static bool ValidUpgrades(int[] saved) => saved != null && saved.Length == purchases.Length &&
        System.Array.TrueForAll(saved, tier => tier >= 0 && tier < MaxLevel);

    internal static void ResetUpgrades() => System.Array.Clear(purchases, 0, purchases.Length);
    private Stat selected;
    private bool open;
    private float previousTimeScale;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisibility;
    private bool interactionEnabled;
    private bool cameraEnabled;
    private bool previousIgnoreTimeScale;
    private AnimatorUpdateMode originalAnimatorMode;
    private Quaternion originalMerchantRotation;
    private Quaternion officerRotation;
    private Pose cameraPose;
    private Vector2 purchasePosition;
    private Animator officer;
    private AnimatorUpdateMode officerMode;
    private float shakeElapsed;
    private float feedbackElapsed;
    private bool purchaseSucceeded;

    internal bool CanOpen => isActiveAndEnabled && !open && hud != null && hud.IsVisible &&
        combat != null && combat.CanAct && !combat.IsAttacking && !combat.IsBlocking &&
        movement != null && movement.enabled && Time.timeScale > 0f;

    private void Awake()
    {
        panel.SetActive(false);
        for (int i = 0; i < rows.Length; i++)
        {
            Stat stat = (Stat)i;
            CancelButtonPress.ClearMouseFocusAfterClick(rows[i].button);
            rows[i].accent.enabled = false;
            rows[i].button.onClick.AddListener(() => Select(stat));
        }
        CancelButtonPress.ClearMouseFocusAfterClick(purchase);
        purchase.onClick.AddListener(Purchase);
        close.onClick.AddListener(Close);
        purchasePosition = ((RectTransform)purchase.transform).anchoredPosition;
    }

    internal void Open()
    {
        if (!CanOpen)
            return;

        open = true;
        previousTimeScale = Time.timeScale;
        previousCursorLock = Cursor.lockState;
        previousCursorVisibility = Cursor.visible;
        interactionEnabled = interaction.enabled;
        cameraEnabled = cameraLook.enabled;
        interaction.enabled = false;
        movement.enabled = false;
        cameraLook.enabled = false;
        Time.timeScale = 0f;
        StartMerchantView();
        hud.SetShopActive(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        PanelButtonFocus.Begin(rows[0].button);
        panel.SetActive(true);
        FitWindow();
        coinChange.gameObject.SetActive(false);
        RenderBalance();
        Select(Stat.Health);
    }

    private void Update()
    {
        if (!open)
            return;

        AnimateFeedback();
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Close();
            return;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Escape))
            Close();
#endif
    }

    private void OnDisable() => Close();

    private void Close()
    {
        if (!open)
            return;

        open = false;
        panel.SetActive(false);
        EndMerchantView();
        Time.timeScale = previousTimeScale;
        if (movement != null)
            movement.enabled = true;
        if (interaction != null)
            interaction.enabled = interactionEnabled;
        if (cameraLook != null)
            cameraLook.enabled = cameraEnabled;
        if (hud != null)
            hud.SetShopActive(false);
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisibility;
    }

    private void Select(Stat stat)
    {
        ResetFeedback();
        selected = stat;
        Refresh();
    }

    private void Purchase()
    {
        if (!open)
            return;

        int index = (int)selected;
        int tier = purchases[index];
        if (tier >= Prices.Length || !CanUpgrade(selected))
            return;

        int price = Prices[tier];
        if (!hud.TrySpendCoins(price))
        {
            ShowFeedback("Not enough coins", false);
            return;
        }

        int amount = StatIncreases[index];
        switch (selected)
        {
            case Stat.Health:
                combat.IncreaseMaxHealth(amount);
                GrowBar(healthBar);
                break;
            case Stat.Energy:
                movement.IncreaseMaxEnergy(amount / 100f);
                GrowBar(energyBar);
                break;
            case Stat.EnergyRecovery:
                movement.IncreaseEnergyRecovery(amount / 100f);
                break;
            case Stat.Attack:
            case Stat.FlyingKick:
                combat.AttackHitbox.IncreaseDamage(amount, selected == Stat.FlyingKick);
                break;
        }

        purchases[index]++;
        GameSave.Autosave();
        GameSoundEffects.Instance?.PlayPurchase();
        RenderBalance();
        ShowFeedback("Upgrade purchased", true);
        Refresh();
        if (!purchase.interactable)
            PanelButtonFocus.Begin(rows[index].button);
    }

    private bool CanUpgrade(Stat stat) => stat switch
    {
        Stat.Energy => movement.MaxEnergy > 0f,
        Stat.Attack or Stat.FlyingKick => combat.AttackHitbox != null,
        _ => true
    };

    private float GetStatValue(Stat stat) => stat switch
    {
        Stat.Health => combat.MaxHealth,
        Stat.Energy => movement.MaxEnergy * 100f,
        Stat.EnergyRecovery => movement.EnergyRecoveryPerSecond * 100f,
        Stat.Attack => combat.AttackHitbox != null ? combat.AttackHitbox.AttackDamage : 0f,
        Stat.FlyingKick => combat.AttackHitbox != null ? combat.AttackHitbox.FlyingKickDamage : 0f,
        _ => 0f
    };

    private void Refresh()
    {
        int index = (int)selected;
        int level = purchases[index] + 1;
        bool atMax = level == MaxLevel;
        bool available = CanUpgrade(selected);

        for (int i = 0; i < rows.Length; i++)
            rows[i].level.text = $"Lv. {purchases[i] + 1}";

        bool showBars = selected is Stat.Health or Stat.Energy;
        preview.enabled = !showBars;
        barComparison.SetActive(showBars);
        if (showBars)
            RefreshBarComparison(selected == Stat.Health ? healthBar : energyBar, atMax);
        else
            preview.sprite = rows[index].preview;
        statName.text = StatNames[index];
        levelChange.text = atMax ? $"Lv. {level} · MAX" : $"Lv. {level}  →  {level + 1}";
        float current = GetStatValue(selected);
        string units = StatUnits[index];
        statChange.text = atMax ? $"{current:0.##}{units}" :
            $"{current:0.##}  →  {current + StatIncreases[index]:0.##}{units}";
        purchase.interactable = available && !atMax;
        purchaseLabel.color = purchase.interactable ? PurchaseColor : UnavailableColor;
        purchaseLabel.text = !available ? "Unavailable" : atMax ? "Fully upgraded" :
            $"Upgrade  ·  {Prices[level - 1]:N0} coins";
    }

    private void RefreshBarComparison(RectTransform source, bool atMax)
    {
        Sprite frame = source.Find("Background").GetComponent<Image>().sprite;
        Sprite fill = source.GetComponent<Slider>().fillRect.GetComponent<Image>().sprite;
        comparisonLabels[0].text = atMax ? "MAX CAPACITY" : "CURRENT";
        comparisonLabels[1].gameObject.SetActive(!atMax);
        comparisonFrames[1].gameObject.SetActive(!atMax);

        const float nextWidth = 490f;
        float currentWidth = source.rect.width;
        for (int i = 0; i < comparisonFrames.Length; i++)
        {
            comparisonFrames[i].sprite = frame;
            comparisonFills[i].sprite = fill;
            float width = i == 0 && !atMax ? nextWidth * currentWidth / (currentWidth + BarGrowth) : nextWidth;
            comparisonFrames[i].rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        }
    }

    private void StartMerchantView()
    {
        officer = combat.GetComponentInChildren<Animator>();
        if (officer)
        {
            officerMode = officer.updateMode;
            officer.updateMode = AnimatorUpdateMode.UnscaledTime;
            combat.SetLocomotion(false, false);
            officer.SetBool(Thinking, true);
        }
        previousIgnoreTimeScale = cameraBrain.IgnoreTimeScale;
        cameraBrain.IgnoreTimeScale = true;
        originalAnimatorMode = merchantAnimator.updateMode;
        originalMerchantRotation = merchantAnimator.transform.rotation;
        officerRotation = movement.transform.rotation;
        var view = shopCamera.transform;
        cameraPose = new Pose(view.position, view.rotation);
        Vector3 merchant = merchantAnimator.transform.position;
        Vector3 between = Vector3.ProjectOnPlane(movement.transform.position - merchant, Vector3.up);
        if (between.sqrMagnitude > .01f)
        {
            merchantAnimator.transform.rotation = Quaternion.LookRotation(between);
            movement.transform.rotation = Quaternion.LookRotation(-between);
            // Frame both profiles in the space beside the upgrade window.
            Vector3 side = Vector3.Cross(Vector3.up, between).normalized;
            Vector3 street = Vector3.ProjectOnPlane(view.position - merchant, Vector3.up).normalized;
            if (Vector3.Dot(side, street) < 0) side = -side;
            Vector3 outward = (side + street * .45f).normalized;
            Vector3 center = merchant + between * .5f + Vector3.up * 1.15f;
            float aspect = cameraBrain.OutputCamera ? cameraBrain.OutputCamera.aspect : (float)Screen.width / Screen.height;
            float halfWidth = Mathf.Tan(shopCamera.Lens.FieldOfView * Mathf.Deg2Rad * .5f) * aspect;
            float distance = Mathf.Max(3.6f, (between.magnitude + .95f) / (.72f * halfWidth));
            view.position = center + outward * distance + Vector3.up * .35f;
            view.rotation = Quaternion.AngleAxis(Mathf.Atan(.58f * halfWidth) * Mathf.Rad2Deg, Vector3.up)
                * Quaternion.LookRotation(center - view.position);
        }
        shopCamera.gameObject.SetActive(true);

        merchantAnimator.updateMode = AnimatorUpdateMode.UnscaledTime;
        merchantAnimator.SetBool(Talking, true);
    }

    private void EndMerchantView()
    {
        if (officer)
        {
            officer.SetBool(Thinking, false);
            officer.updateMode = officerMode;
        }
        if (movement) movement.transform.rotation = officerRotation;
        if (shopCamera != null)
        {
            shopCamera.gameObject.SetActive(false);
            shopCamera.transform.SetPositionAndRotation(cameraPose.position, cameraPose.rotation);
        }
        if (cameraBrain != null)
            cameraBrain.IgnoreTimeScale = previousIgnoreTimeScale;
        if (merchantAnimator != null)
        {
            merchantAnimator.SetBool(Talking, false);
            merchantAnimator.updateMode = originalAnimatorMode;
            merchantAnimator.transform.rotation = originalMerchantRotation;
        }
    }

    private void OnRectTransformDimensionsChange()
    {
        if (open)
            FitWindow();
    }

    private void FitWindow()
    {
        Rect bounds = ((RectTransform)window.parent).rect;
        float scale = Mathf.Min(1f, (bounds.width * .65f - 32f) / window.rect.width,
            (bounds.height - 64f) / window.rect.height);
        window.localScale = Vector3.one * Mathf.Max(0.1f, scale);
    }

    private void ShowFeedback(string message, bool succeeded)
    {
        ResetFeedback();
        purchaseSucceeded = succeeded;
        feedbackElapsed = 0f;
        shakeElapsed = succeeded ? ShakeDuration : 0f;
        feedback.text = message;
        feedback.color = succeeded ? SuccessColor : WarningColor;
    }

    private void ResetFeedback()
    {
        feedbackElapsed = MessageDuration;
        shakeElapsed = ShakeDuration;
        feedback.text = string.Empty;
        previewFlash.color = Color.clear;
        ((RectTransform)purchase.transform).anchoredPosition = purchasePosition;
    }

    private void AnimateFeedback()
    {
        float dt = Time.unscaledDeltaTime;

        if (shakeElapsed < ShakeDuration)
        {
            shakeElapsed = Mathf.Min(shakeElapsed + dt, ShakeDuration);
            float t = shakeElapsed / ShakeDuration;
            ((RectTransform)purchase.transform).anchoredPosition = purchasePosition +
                Vector2.right * (Mathf.Sin(t * Mathf.PI * 6f) * (1f - t) * 12f);
        }

        if (feedbackElapsed < MessageDuration)
        {
            feedbackElapsed += dt;
            if (purchaseSucceeded)
            {
                float pulse = Mathf.Max(0f, 1f - feedbackElapsed / FeedbackDuration);
                previewFlash.color = new Color(SuccessColor.r, SuccessColor.g, SuccessColor.b, pulse * pulse * .26f);
            }
            if (feedbackElapsed >= MessageDuration)
                feedback.text = string.Empty;
        }
    }

    private void RenderBalance() => balance.text = $"{hud.Coins:N0} coins";

    internal static void RestoreBarWidths(PlayerHUDController hud)
    {
        // Apply the saved tiers once to the newly loaded district's default HUD.
        foreach (Slider slider in hud.GetComponentsInChildren<Slider>(true))
        {
            int tiers = slider.name switch
            {
                "HPBar" => purchases[(int)Stat.Health],
                "EnergyBar" => purchases[(int)Stat.Energy],
                _ => 0
            };
            if (tiers > 0)
                GrowBar((RectTransform)slider.transform, tiers);
        }
    }

    private static void GrowBar(RectTransform bar, int tiers = 1)
    {
        if (bar != null)
            bar.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, bar.rect.width + BarGrowth * tiers);
    }
}
