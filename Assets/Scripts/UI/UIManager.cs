using System.Collections;
using TMPro;
using UnityEngine;

namespace RallyMonarch
{
    /// <summary>
    /// Full palette-styled architectural uGUI + TextMeshPro Shell & HUD controller.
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
            WireButtonsAndSliders();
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
            // Worked title prompt pulse (0.5 <-> 1.0 over ~1.6s on unscaled time per game-shell floor)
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

        public void RefreshBallHud(BallTypeData ball)
        {
            if (ball == null) return;
            if (ballTypeNameText != null)
            {
                ballTypeNameText.text = ball.displayName.ToUpperInvariant();
                ballTypeNameText.color = ball.GetColor();
            }
            if (ballTypeTraitText != null)
                ballTypeTraitText.text = ball.traitSummary;
            if (ballTypeAccentPip != null)
                ballTypeAccentPip.color = ball.GetColor();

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

        public void PopulateBossReward(BossData defeatedBoss, PaddleData rewardPaddle, float healAmount, int nextBossNumber = 2, int totalBosses = 4)
        {
            if (rewardTitleText != null)
                rewardTitleText.text = defeatedBoss != null ? $"{defeatedBoss.bossName} FELL!" : "MONARCH DEFEATED!";

            string nextLabel = nextBossNumber >= totalBosses ? "THE FINAL MONARCH" : $"BOSS {nextBossNumber} OF {totalBosses}";

            if (rewardBodyText != null && rewardPaddle != null)
            {
                rewardBodyText.text =
                    $"CLAIMED PADDLE: <color=#F2B830>{rewardPaddle.displayName.ToUpperInvariant()}</color>\n" +
                    $"ABILITY: <b>{rewardPaddle.abilityName}</b>\n" +
                    $"{rewardPaddle.abilityDescription}\n\n" +
                    $"<color=#3FB89A>+{Mathf.RoundToInt(healAmount)} HP RESTORED</color>  ·  NEXT: {nextLabel}";
            }

            if (rewardContinueButton != null)
            {
                var btnTmp = rewardContinueButton.GetComponentInChildren<TextMeshProUGUI>();
                if (btnTmp != null)
                    btnTmp.text = nextBossNumber >= totalBosses ? "EQUIP PADDLE & FACE FINAL BOSS" : $"EQUIP PADDLE & FACE BOSS {nextBossNumber}";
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
