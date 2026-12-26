using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace RallyMonarch
{
    /// <summary>
    /// Full palette-styled architectural uGUI + TextMeshPro Shell, HUD & Pre-Fight Loadout controller.
    /// Uses fully qualified UnityEngine.UI types and unscaled Ease.Tween animations.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        public static UIManager Instance { get; private set; }

        [Header("Root Panels")]
        public GameObject titlePanel;
        public GameObject hudPanel;
        public GameObject pausePanel;
        public GameObject rewardPanel;
        public GameObject endPanel;
        public GameObject loadoutPanel;

        [Header("Title Elements")]
        public TextMeshProUGUI titlePromptText;
        public UnityEngine.UI.Button titlePlayButton;
        public UnityEngine.UI.Button titleSettingsButton;

        [Header("HUD Elements")]
        public TextMeshProUGUI bossNameText;
        public TextMeshProUGUI bossTwistText;
        public UnityEngine.UI.Image bossHpFillImage;
        public TextMeshProUGUI bossHpValueText;

        public UnityEngine.UI.Image playerHpFillImage;
        public TextMeshProUGUI playerHpValueText;

        public TextMeshProUGUI paddleNameText;
        public TextMeshProUGUI paddleAbilityText;
        public UnityEngine.UI.Image abilityChargeFillImage;
        public GameObject abilityChargeBarRoot;

        public TextMeshProUGUI ballTypeNameText;
        public TextMeshProUGUI ballTypeTraitText;
        public UnityEngine.UI.Image ballTypeAccentPip;
        public RectTransform ballCardRect;

        public TextMeshProUGUI rallyCountText;
        public TextMeshProUGUI calloutText;
        public RectTransform calloutRect;

        [Header("Reward Modal")]
        public TextMeshProUGUI rewardTitleText;
        public TextMeshProUGUI rewardBodyText;
        public UnityEngine.UI.Button rewardContinueButton;

        [Header("Pause & Settings Modal")]
        public UnityEngine.UI.Button pauseResumeButton;
        public UnityEngine.UI.Button pauseRestartButton;
        public UnityEngine.UI.Button pauseTitleButton;
        public UnityEngine.UI.Slider musicVolumeSlider;
        public UnityEngine.UI.Slider sfxVolumeSlider;

        [Header("End Screen")]
        public TextMeshProUGUI endBannerText;
        public TextMeshProUGUI endStatsText;
        public UnityEngine.UI.Button endRestartButton;
        public UnityEngine.UI.Button endTitleButton;

        [Header("Overlays")]
        public UnityEngine.UI.Image screenFlashOverlay;
        public UnityEngine.UI.Image fadeOverlay;

        // Runtime Pre-Fight Loadout references (auto-built matching scene palette if not assigned)
        private TextMeshProUGUI loadoutHeaderText;
        private TextMeshProUGUI loadoutMatchupText;
        private Transform loadoutPaddleListRoot;
        private Transform loadoutBallListRoot;
        private UnityEngine.UI.Button loadoutFightButton;
        private TMP_FontAsset sharedFont;

        private Coroutine bossHpTween;
        private Coroutine playerHpTween;
        private Coroutine calloutRoutine;
        private Coroutine flashRoutine;
        private Coroutine ballPopRoutine;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            CacheSharedFont();
            WireButtonsAndSliders();
            EnsurePreFightLoadoutPanel();
        }

        private void CacheSharedFont()
        {
            if (rewardTitleText != null && rewardTitleText.font != null)
                sharedFont = rewardTitleText.font;
            else if (bossNameText != null && bossNameText.font != null)
                sharedFont = bossNameText.font;
            else if (titlePromptText != null && titlePromptText.font != null)
                sharedFont = titlePromptText.font;
        }

        private void WireButtonsAndSliders()
        {
            if (titlePlayButton != null)
                titlePlayButton.onClick.AddListener(() => GameManager.Instance?.StartNewRun());
            if (titleSettingsButton != null)
                titleSettingsButton.onClick.AddListener(ToggleTitleSettings);
            if (rewardContinueButton != null)
                rewardContinueButton.onClick.AddListener(() => GameManager.Instance?.ClaimRewardAndContinue());
            if (pauseResumeButton != null)
                pauseResumeButton.onClick.AddListener(OnPauseResumeClicked);
            if (pauseRestartButton != null)
                pauseRestartButton.onClick.AddListener(() => GameManager.Instance?.RestartRun());
            if (pauseTitleButton != null)
                pauseTitleButton.onClick.AddListener(() => GameManager.Instance?.ReturnToTitle());
            if (endRestartButton != null)
                endRestartButton.onClick.AddListener(() => GameManager.Instance?.RestartRun());
            if (endTitleButton != null)
                endTitleButton.onClick.AddListener(() => GameManager.Instance?.ReturnToTitle());

            if (musicVolumeSlider != null)
            {
                musicVolumeSlider.SetValueWithoutNotify(AudioManager.MusicVolume);
                musicVolumeSlider.onValueChanged.AddListener(AudioManager.SetMusicVolume);
            }
            if (sfxVolumeSlider != null)
            {
                sfxVolumeSlider.SetValueWithoutNotify(AudioManager.SfxVolume);
                sfxVolumeSlider.onValueChanged.AddListener(AudioManager.SetSfxVolume);
            }
        }

        private void EnsurePreFightLoadoutPanel()
        {
            if (loadoutPanel != null) return;
            Transform parentCanvas = rewardPanel != null ? rewardPanel.transform.parent
                : (titlePanel != null ? titlePanel.transform.parent : transform);
            if (parentCanvas == null) return;

            loadoutPanel = new GameObject("PreFightLoadoutPanel", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            loadoutPanel.transform.SetParent(parentCanvas, false);
            var rootRt = loadoutPanel.GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;
            loadoutPanel.GetComponent<UnityEngine.UI.Image>().color = Palette.WithAlpha(Palette.UiScrim, 0.78f);

            // Ensure overlay sits above panel if fadeOverlay is sibling
            if (fadeOverlay != null && fadeOverlay.transform.parent == parentCanvas)
                loadoutPanel.transform.SetSiblingIndex(Mathf.Max(0, fadeOverlay.transform.GetSiblingIndex() - 1));

            // Center architectural card
            GameObject card = new GameObject("LoadoutCard", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Outline));
            card.transform.SetParent(loadoutPanel.transform, false);
            var cardRt = card.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(920f, 590f);
            card.GetComponent<UnityEngine.UI.Image>().color = Palette.UiPanelDark;
            var cardOutline = card.GetComponent<UnityEngine.UI.Outline>();
            cardOutline.effectColor = Palette.UiBorderBrass;
            cardOutline.effectDistance = new Vector2(2f, -2f);

            // Header
            loadoutHeaderText = CreateLabel(card.transform, "Header", new Vector2(0f, 250f), new Vector2(860f, 40f), 24, FontStyles.Bold, Palette.GiltAccent, TextAlignmentOptions.Center);
            loadoutHeaderText.textWrappingMode = TextWrappingModes.NoWrap;
            loadoutHeaderText.overflowMode = TextOverflowModes.Ellipsis;
            loadoutMatchupText = CreateLabel(card.transform, "Matchup", new Vector2(0f, 206f), new Vector2(860f, 30f), 16, FontStyles.Normal, Palette.UiTextMuted, TextAlignmentOptions.Center);

            // Column headers
            CreateLabel(card.transform, "PaddlesTitle", new Vector2(-215f, 154f), new Vector2(400f, 30f), 18, FontStyles.Bold, Palette.UiTextLight, TextAlignmentOptions.Left).text = "COLLECTED PADDLES";
            CreateLabel(card.transform, "BallsTitle", new Vector2(215f, 154f), new Vector2(400f, 30f), 18, FontStyles.Bold, Palette.UiTextLight, TextAlignmentOptions.Left).text = "COLLECTED BALLS";

            // Two vertical list containers
            loadoutPaddleListRoot = CreateListContainer(card.transform, "PaddleList", new Vector2(-215f, -28f), new Vector2(400f, 320f));
            loadoutBallListRoot = CreateListContainer(card.transform, "BallList", new Vector2(215f, -28f), new Vector2(400f, 320f));

            // Confirm & Enter Duel button
            GameObject btnGo = new GameObject("EnterDuelButton", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button), typeof(UnityEngine.UI.Outline));
            btnGo.transform.SetParent(card.transform, false);
            var btnRt = btnGo.GetComponent<RectTransform>();
            btnRt.anchoredPosition = new Vector2(0f, -236f);
            btnRt.sizeDelta = new Vector2(360f, 56f);
            var btnImg = btnGo.GetComponent<UnityEngine.UI.Image>();
            btnImg.color = Palette.BossBrass;
            var btnOutline = btnGo.GetComponent<UnityEngine.UI.Outline>();
            btnOutline.effectColor = Palette.InkMidnight;
            btnOutline.effectDistance = new Vector2(2f, -2f);

            loadoutFightButton = btnGo.GetComponent<UnityEngine.UI.Button>();
            loadoutFightButton.targetGraphic = btnImg;
            loadoutFightButton.onClick.AddListener(() => GameManager.Instance?.ConfirmLoadoutAndStartFight());

            var btnLabel = CreateLabel(btnGo.transform, "Label", Vector2.zero, new Vector2(340f, 44f), 22, FontStyles.Bold, Palette.InkMidnight, TextAlignmentOptions.Center);
            btnLabel.text = "ENTER DUEL  [SPACE]";

            loadoutPanel.SetActive(false);
        }

        private Transform CreateListContainer(Transform parent, string name, Vector2 anchoredPos, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.VerticalLayoutGroup));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            var layout = go.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
            layout.spacing = 10f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return go.transform;
        }

        private TextMeshProUGUI CreateLabel(Transform parent, string name, Vector2 pos, Vector2 size, float fontSize, FontStyles style, Color color, TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (sharedFont != null) tmp.font = sharedFont;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            return tmp;
        }

        private void CreateLoadoutOptionButton(Transform parent, string title, string subtitle, Color accent, bool isSelected, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = new GameObject($"Opt_{title}", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button), typeof(UnityEngine.UI.Outline), typeof(UnityEngine.UI.LayoutElement));
            go.transform.SetParent(parent, false);

            var le = go.GetComponent<UnityEngine.UI.LayoutElement>();
            le.preferredHeight = 64f;

            var img = go.GetComponent<UnityEngine.UI.Image>();
            img.color = isSelected ? Color.Lerp(Palette.UiPanelMid, accent, 0.25f) : Palette.UiPanelMid;

            var outline = go.GetComponent<UnityEngine.UI.Outline>();
            outline.effectColor = isSelected ? Palette.GiltAccent : Palette.WithAlpha(Palette.UiBorderBrass, 0.35f);
            outline.effectDistance = isSelected ? new Vector2(2.5f, -2.5f) : new Vector2(1f, -1f);

            // Color accent pip on the left
            GameObject pip = new GameObject("Pip", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            pip.transform.SetParent(go.transform, false);
            var pipRt = pip.GetComponent<RectTransform>();
            pipRt.anchorMin = new Vector2(0f, 0.15f);
            pipRt.anchorMax = new Vector2(0f, 0.85f);
            pipRt.pivot = new Vector2(0f, 0.5f);
            pipRt.anchoredPosition = new Vector2(10f, 0f);
            pipRt.sizeDelta = new Vector2(8f, 0f);
            pip.GetComponent<UnityEngine.UI.Image>().color = accent;

            var titleTmp = CreateLabel(go.transform, "Title", new Vector2(14f, 12f), new Vector2(345f, 24f), 17, FontStyles.Bold, isSelected ? Palette.GiltAccent : Palette.UiTextLight, TextAlignmentOptions.Left);
            titleTmp.text = isSelected ? $"★ {title.ToUpperInvariant()}" : title.ToUpperInvariant();

            var subTmp = CreateLabel(go.transform, "Subtitle", new Vector2(14f, -13f), new Vector2(345f, 24f), 13, FontStyles.Normal, Palette.UiTextMuted, TextAlignmentOptions.Left);
            subTmp.text = subtitle;

            var btn = go.GetComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);
        }

        public void PopulatePreFightLoadout(
            BossData upcomingBoss,
            int bossNumber,
            int totalBosses,
            List<PaddleData> unlockedPaddles,
            List<BallTypeData> unlockedBalls,
            PaddleData selectedPaddle,
            BallTypeData selectedBall)
        {
            EnsurePreFightLoadoutPanel();
            if (loadoutPanel == null) return;

            if (loadoutHeaderText != null)
            {
                string bossLabel = upcomingBoss != null ? $"{upcomingBoss.bossName} · {upcomingBoss.bossTitle}" : "NEXT DUEL";
                loadoutHeaderText.text = $"PRE-FIGHT LOADOUT  <size=72%><color=#A9B5C7>[{bossNumber}/{totalBosses}] {bossLabel}</color></size>";
            }

            if (loadoutMatchupText != null)
            {
                string yourBallName = selectedBall != null ? selectedBall.displayName : "Standard";
                BallTypeData bossBall = upcomingBoss != null ? upcomingBoss.GetSignatureBall() : null;
                string bossBallName = bossBall != null ? bossBall.displayName : "Standard";
                loadoutMatchupText.text = $"YOUR BALL (active on boss side): <color=#F2B830>{yourBallName}</color>   ·   BOSS BALL (active on your side): <color=#D94436>{bossBallName}</color>";
            }

            if (loadoutPaddleListRoot != null)
            {
                for (int i = loadoutPaddleListRoot.childCount - 1; i >= 0; i--)
                    Destroy(loadoutPaddleListRoot.GetChild(i).gameObject);

                if (unlockedPaddles != null)
                {
                    foreach (PaddleData p in unlockedPaddles)
                    {
                        if (p == null) continue;
                        PaddleData captured = p;
                        string sub;
                        if (p.usesThreeMoveKit)
                        {
                            PlayerPaddleController.GetPhysicalSlotKeyLabels(out string k1, out string k2, out string k3);
                            sub = string.IsNullOrEmpty(p.slot3Name)
                                ? $"[{k1}] {p.slot1Name} · [{k2}] {p.slot2Name}"
                                : $"[{k1}] {p.slot1Name} · [{k2}] {p.slot2Name} · [{k3}] {p.slot3Name}";
                        }
                        else
                        {
                            sub = p.hasAbility ? $"{p.abilityName} (+{Mathf.RoundToInt(p.damageBonus)} DMG)" : "Starter Paddle · Pure timing & placement";
                        }
                        CreateLoadoutOptionButton(loadoutPaddleListRoot, p.displayName, sub, p.GetAccentColor(), p == selectedPaddle, () => GameManager.Instance?.SelectPlayerPaddle(captured));
                    }
                }
            }

            if (loadoutBallListRoot != null)
            {
                for (int i = loadoutBallListRoot.childCount - 1; i >= 0; i--)
                    Destroy(loadoutBallListRoot.GetChild(i).gameObject);

                if (unlockedBalls != null)
                {
                    foreach (BallTypeData b in unlockedBalls)
                    {
                        if (b == null) continue;
                        BallTypeData captured = b;
                        CreateLoadoutOptionButton(loadoutBallListRoot, b.displayName, b.traitSummary, b.GetColor(), b == selectedBall, () => GameManager.Instance?.SelectPlayerBall(captured));
                    }
                }
            }
        }

        private void ToggleTitleSettings()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUiClick();
            if (pausePanel != null)
                pausePanel.SetActive(!pausePanel.activeSelf);
        }

        private void OnPauseResumeClicked()
        {
            if (GameManager.Instance != null && GameManager.Instance.State == GameState.Paused)
            {
                GameManager.Instance.TogglePause();
            }
            else if (pausePanel != null)
            {
                if (AudioManager.Instance != null) AudioManager.Instance.PlayUiClick();
                pausePanel.SetActive(false);
            }
        }

        private void Update()
        {
            if (titlePanel != null && titlePanel.activeSelf && titlePromptText != null)
            {
                float alpha = 0.52f + 0.48f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI / 0.8f));
                Color c = titlePromptText.color;
                c.a = alpha;
                titlePromptText.color = c;
            }
        }

        public void OnGameStateChanged(GameState state)
        {
            if (titlePanel != null) titlePanel.SetActive(state == GameState.Title);
            if (loadoutPanel != null) loadoutPanel.SetActive(state == GameState.PreFightLoadout);
            if (hudPanel != null) hudPanel.SetActive(state == GameState.Playing || state == GameState.Paused);
            if (pausePanel != null) pausePanel.SetActive(state == GameState.Paused);
            if (rewardPanel != null) rewardPanel.SetActive(state == GameState.BossReward);
            if (endPanel != null) endPanel.SetActive(state == GameState.Won || state == GameState.Lost);

            if (calloutText != null && state != GameState.Playing)
                calloutText.gameObject.SetActive(false);

            if ((state == GameState.Won || state == GameState.Lost) && endBannerText != null)
            {
                StartCoroutine(AnimateBannerPop(endBannerText.rectTransform));
            }
            if (state == GameState.BossReward && rewardTitleText != null)
            {
                StartCoroutine(AnimateBannerPop(rewardTitleText.rectTransform));
            }
        }

        public void RefreshBossHud(BossData boss, float hp, float maxHp, bool instant, int bossNumber = 1, int totalBosses = 4)
        {
            if (boss != null)
            {
                if (bossNameText != null) bossNameText.text = $"<size=72%><color=#E5A93B>[{bossNumber}/{totalBosses}]</color></size> {boss.bossName}  <size=68%><color=#A9B5C7>· {boss.bossTitle}</color></size>";
                if (bossTwistText != null) bossTwistText.text = boss.tableTwistLabel;
            }
            if (bossHpValueText != null)
                bossHpValueText.text = $"{Mathf.CeilToInt(hp)} / {Mathf.CeilToInt(maxHp)} HP";

            float targetFill = maxHp > 0.01f ? Mathf.Clamp01(hp / maxHp) : 0f;
            if (bossHpFillImage != null)
            {
                if (bossHpTween != null) StopCoroutine(bossHpTween);
                if (instant)
                {
                    bossHpFillImage.fillAmount = targetFill;
                }
                else
                {
                    float start = bossHpFillImage.fillAmount;
                    bossHpTween = StartCoroutine(Ease.Tween(0.32f, t =>
                    {
                        if (bossHpFillImage != null) bossHpFillImage.fillAmount = Mathf.Lerp(start, targetFill, t);
                    }, Ease.OutCubic, unscaled: true));
                }
            }
        }

        public void RefreshPlayerHp(float hp, float maxHp, bool instant)
        {
            if (playerHpValueText != null)
                playerHpValueText.text = $"YOU  {Mathf.CeilToInt(hp)} / {Mathf.CeilToInt(maxHp)} HP";

            float targetFill = maxHp > 0.01f ? Mathf.Clamp01(hp / maxHp) : 0f;
            if (playerHpFillImage != null)
            {
                if (playerHpTween != null) StopCoroutine(playerHpTween);
                if (instant)
                {
                    playerHpFillImage.fillAmount = targetFill;
                }
                else
                {
                    float start = playerHpFillImage.fillAmount;
                    playerHpTween = StartCoroutine(Ease.Tween(0.32f, t =>
                    {
                        if (playerHpFillImage != null) playerHpFillImage.fillAmount = Mathf.Lerp(start, targetFill, t);
                    }, Ease.OutCubic, unscaled: true));
                }
            }
        }

        public void RefreshPaddleHud(PaddleData paddle, float charge01)
        {
            if (paddle == null) return;
            if (paddle.usesThreeMoveKit)
            {
                RefreshThreeMovePaddleHud(paddle, 0f, 0f, 0f);
                return;
            }
            if (paddleNameText != null) paddleNameText.text = paddle.displayName.ToUpperInvariant();

            if (abilityChargeBarRoot != null)
                abilityChargeBarRoot.SetActive(paddle.hasAbility);

            if (paddleAbilityText != null)
            {
                if (!paddle.hasAbility)
                {
                    paddleAbilityText.text = "NO ABILITY · Pure skill & placement";
                    paddleAbilityText.color = Palette.UiTextMuted;
                }
                else if (charge01 >= 0.999f)
                {
                    paddleAbilityText.text = $"[RMB / Q] {paddle.abilityName.ToUpperInvariant()} READY!";
                    paddleAbilityText.color = Palette.GiltAccent;
                }
                else
                {
                    paddleAbilityText.text = $"{paddle.abilityName} ({Mathf.RoundToInt(charge01 * 100f)}%)";
                    paddleAbilityText.color = Palette.UiTextLight;
                }
            }

            if (abilityChargeFillImage != null)
                abilityChargeFillImage.fillAmount = Mathf.Clamp01(charge01);
        }

        /// <summary>
        /// Displays all 3 physical key slots with dynamic keyboard layout labels (Q/W/E on QWERTY, A/Z/E on AZERTY).
        /// </summary>
        public void RefreshThreeMovePaddleHud(PaddleData paddle, float cd1, float cd2, float cd3)
        {
            if (paddle == null) return;
            if (paddleNameText != null) paddleNameText.text = paddle.displayName.ToUpperInvariant();
            if (abilityChargeBarRoot != null) abilityChargeBarRoot.SetActive(true);

            bool hasSlot3 = !string.IsNullOrEmpty(paddle.slot3Name);
            PlayerPaddleController.GetPhysicalSlotKeyLabels(out string k1, out string k2, out string k3);
            string s1 = cd1 <= 0.05f ? $"<color=#F2B830>[{k1}] {paddle.slot1Name.ToUpperInvariant()}</color>" : $"<color=#A9B5C7>[{k1}] {cd1:0.0}s</color>";
            string s2 = cd2 <= 0.05f ? $"<color=#FF8A2B>[{k2}] {paddle.slot2Name.ToUpperInvariant()}</color>" : $"<color=#A9B5C7>[{k2}] {cd2:0.0}s</color>";

            if (paddleAbilityText != null)
            {
                paddleAbilityText.color = Palette.UiTextLight;
                if (hasSlot3)
                {
                    string s3 = cd3 <= 0.05f ? $"<color=#7AD1E6>[{k3}] {paddle.slot3Name.ToUpperInvariant()}</color>" : $"<color=#A9B5C7>[{k3}] {cd3:0.0}s</color>";
                    paddleAbilityText.text = $"{s1}  ·  {s2}  ·  {s3}";
                }
                else
                {
                    paddleAbilityText.text = $"{s1}  ·  {s2}";
                }
            }

            if (abilityChargeFillImage != null)
            {
                float readyCount = (cd1 <= 0.05f ? 1f : 0f) + (cd2 <= 0.05f ? 1f : 0f) + (hasSlot3 && cd3 <= 0.05f ? 1f : 0f);
                abilityChargeFillImage.fillAmount = readyCount / (hasSlot3 ? 3f : 2f);
            }
        }

        public void RefreshBallHud(BallTypeData bossBall, BallTypeData playerBall = null)
        {
            if (bossBall == null && playerBall == null) return;
            BallTypeData display = bossBall != null ? bossBall : playerBall;

            if (ballTypeNameText != null)
            {
                ballTypeNameText.text = display.displayName.ToUpperInvariant();
                ballTypeNameText.color = display.GetColor();
            }
            if (ballTypeTraitText != null)
            {
                if (playerBall != null && bossBall != null)
                    ballTypeTraitText.text = $"BOSS: {bossBall.traitSummary}\nYOURS: {playerBall.displayName}";
                else
                    ballTypeTraitText.text = display.traitSummary;
            }
            if (ballTypeAccentPip != null)
                ballTypeAccentPip.color = display.GetColor();

            if (ballCardRect != null && gameObject.activeInHierarchy)
            {
                if (ballPopRoutine != null) StopCoroutine(ballPopRoutine);
                ballPopRoutine = StartCoroutine(PopRect(ballCardRect, 1.15f));
            }
        }

        public void RefreshRallyHud(int rallyCount, float currentDamage)
        {
            if (rallyCountText != null)
                rallyCountText.text = $"RALLY x{rallyCount}  ·  NEXT HIT {Mathf.RoundToInt(currentDamage)} DMG";
        }

        public void ShowCallout(string message, Color color)
        {
            if (calloutText == null || !gameObject.activeInHierarchy) return;
            if (calloutRoutine != null) StopCoroutine(calloutRoutine);
            calloutRoutine = StartCoroutine(CalloutCoroutine(message, color));
        }

        private IEnumerator CalloutCoroutine(string message, Color color)
        {
            calloutText.gameObject.SetActive(true);
            calloutText.text = message;
            calloutText.color = color;

            RectTransform rt = calloutRect != null ? calloutRect : calloutText.rectTransform;
            yield return Ease.Tween(0.22f, t =>
            {
                if (rt != null) rt.localScale = Vector3.one * Mathf.Lerp(0.45f, 1.0f, t);
            }, Ease.OutBack, unscaled: true);

            float wait = 0f;
            while (wait < 0.72f)
            {
                wait += Time.unscaledDeltaTime;
                yield return null;
            }

            Color startCol = calloutText.color;
            yield return Ease.Tween(0.22f, t =>
            {
                if (calloutText != null) calloutText.color = Palette.WithAlpha(startCol, 1f - t);
            }, Ease.OutCubic, unscaled: true);

            if (calloutText != null) calloutText.gameObject.SetActive(false);
            calloutRoutine = null;
        }

        public void PopulateBossReward(BossData defeatedBoss, PaddleData rewardPaddle, BallTypeData rewardBall, float healAmount, int nextBossNumber = 2, int totalBosses = 4)
        {
            if (rewardTitleText != null)
                rewardTitleText.text = defeatedBoss != null ? $"{defeatedBoss.bossName} FELL!" : "MONARCH DEFEATED!";

            string nextLabel = nextBossNumber >= totalBosses ? "THE FINAL MONARCH" : $"BOSS {nextBossNumber} OF {totalBosses}";

            if (rewardBodyText != null)
            {
                string paddleLine = "";
                if (rewardPaddle != null)
                {
                    if (rewardPaddle.usesThreeMoveKit)
                    {
                        PlayerPaddleController.GetPhysicalSlotKeyLabels(out string k1, out string k2, out string k3);
                        string slots = string.IsNullOrEmpty(rewardPaddle.slot3Name)
                            ? $"[{k1}] {rewardPaddle.slot1Name} · [{k2}] {rewardPaddle.slot2Name}"
                            : $"[{k1}] {rewardPaddle.slot1Name} · [{k2}] {rewardPaddle.slot2Name} · [{k3}] {rewardPaddle.slot3Name}";
                        paddleLine = $"UNLOCKED PADDLE: <color=#F2B830>{rewardPaddle.displayName.ToUpperInvariant()}</color> (CHRONO KIT)\n{slots}\n";
                    }
                    else
                    {
                        paddleLine = $"UNLOCKED PADDLE: <color=#F2B830>{rewardPaddle.displayName.ToUpperInvariant()}</color> ({rewardPaddle.abilityName})\n{rewardPaddle.abilityDescription}\n";
                    }
                }
                string ballLine = rewardBall != null
                    ? $"UNLOCKED BALL: <color=#7AD1E6>{rewardBall.displayName.ToUpperInvariant()}</color> — {rewardBall.traitSummary}\n"
                    : "";

                rewardBodyText.text =
                    $"{paddleLine}{ballLine}\n" +
                    $"<color=#3FB89A>FULL HP RESTORED</color>  ·  NEXT: {nextLabel}";
            }

            if (rewardContinueButton != null)
            {
                var btnTmp = rewardContinueButton.GetComponentInChildren<TextMeshProUGUI>();
                if (btnTmp != null)
                    btnTmp.text = "OPEN PRE-FIGHT LOADOUT";
            }
        }

        public void PopulateEndScreen(bool won, int bossesFelled, int bestRally, int perfectHits, float elapsedSeconds)
        {
            if (endBannerText != null)
            {
                endBannerText.text = won ? "CROWN CLAIMED" : "COURT FALLEN";
                endBannerText.color = won ? Palette.GiltAccent : Palette.VermilionDanger;
            }

            if (endStatsText != null)
            {
                int mins = Mathf.FloorToInt(elapsedSeconds / 60f);
                int secs = Mathf.FloorToInt(elapsedSeconds % 60f);
                endStatsText.text =
                    $"MONARCHS DEFEATED:  <b>{bossesFelled}</b>\n" +
                    $"LONGEST RALLY:  <b>{bestRally}</b>\n" +
                    $"PERFECT SMASHES:  <b>{perfectHits}</b>\n" +
                    $"DUEL TIME:  <b>{mins:00}:{secs:00}</b>";
            }
        }

        public void FlashScreen(Color color, float peakAlpha, float duration)
        {
            if (screenFlashOverlay == null || !gameObject.activeInHierarchy) return;
            if (flashRoutine != null) StopCoroutine(flashRoutine);
            flashRoutine = StartCoroutine(FlashCoroutine(color, peakAlpha, duration));
        }

        private IEnumerator FlashCoroutine(Color color, float peakAlpha, float duration)
        {
            screenFlashOverlay.gameObject.SetActive(true);
            yield return Ease.Tween(duration, t =>
            {
                if (screenFlashOverlay != null)
                    screenFlashOverlay.color = Palette.WithAlpha(color, Mathf.Lerp(peakAlpha, 0f, t));
            }, Ease.OutCubic, unscaled: true);
            if (screenFlashOverlay != null) screenFlashOverlay.gameObject.SetActive(false);
            flashRoutine = null;
        }

        public IEnumerator FadeTransition(float fromAlpha, float toAlpha, float duration)
        {
            if (fadeOverlay == null) yield break;
            fadeOverlay.gameObject.SetActive(true);
            yield return Ease.Tween(duration, t =>
            {
                if (fadeOverlay != null)
                    fadeOverlay.color = Palette.WithAlpha(Palette.UiScrim, Mathf.Lerp(fromAlpha, toAlpha, t));
            }, Ease.OutCubic, unscaled: true);
            if (toAlpha <= 0.001f && fadeOverlay != null)
                fadeOverlay.gameObject.SetActive(false);
        }

        private IEnumerator PopRect(RectTransform rt, float peakScale)
        {
            yield return Ease.Tween(0.12f, t =>
            {
                if (rt != null) rt.localScale = Vector3.one * Mathf.Lerp(1f, peakScale, t);
            }, Ease.OutBack, unscaled: true);
            yield return Ease.Tween(0.15f, t =>
            {
                if (rt != null) rt.localScale = Vector3.one * Mathf.Lerp(peakScale, 1f, t);
            }, Ease.OutCubic, unscaled: true);
            if (rt != null) rt.localScale = Vector3.one;
        }

        private IEnumerator AnimateBannerPop(RectTransform rt)
        {
            if (rt == null) yield break;
            yield return Ease.Tween(0.34f, t =>
            {
                if (rt != null) rt.localScale = Vector3.one * Mathf.Lerp(0.3f, 1.0f, t);
            }, Ease.OutBack, unscaled: true);
        }
    }
}
