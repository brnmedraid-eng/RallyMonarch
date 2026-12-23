using System;
using System.Collections;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace RallyMonarch
{
    public enum GameState
    {
        Title,
        Playing,
        Paused,
        BossReward,
        Won,
        Lost
    }

    [Serializable]
    public class RunProgressData
    {
        public int bestBossesCleared;
        public int longestRally;
        public int totalPerfectHits;
    }

    /// <summary>
    /// Single owner of RallyMonarch's run state, Boss Rush progression, HP combat,
    /// per-damage random ball switching, paddle reward claiming, and Cloud/Local save.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Scene References")]
        public BallController ball;
        public PlayerPaddleController playerPaddle;
        public BossController bossController;
        public RisingNetController risingNet;
        public ArenaController arena;

        [Header("Content Roster")]
        public PaddleData starterPaddle;
        public BossData[] bossRoster;
        public BallTypeData fallbackBall;

        [Header("Balance Tunables")]
        public float playerMaxHp = 100f;
        public float basePlayerDamage = 20f;
        public float bossRewardHealAmount = 40f;

        // Live Run State
        public GameState State { get; private set; } = GameState.Title;
        public event Action<GameState> StateChanged;

        public int CurrentBossIndex { get; private set; }
        public BossData ActiveBoss => (bossRoster != null && CurrentBossIndex >= 0 && CurrentBossIndex < bossRoster.Length)
            ? bossRoster[CurrentBossIndex] : null;

        public float PlayerHp { get; private set; }
        public float BossHp { get; private set; }
        public float BossMaxHp { get; private set; }
        public int BossesDefeated { get; private set; }
        public int BestRallyThisRun { get; private set; }
        public int PerfectHitsThisRun { get; private set; }
        public float RunElapsedSeconds { get; private set; }

        private BallTypeData lastServedBall;
        private bool transitioning;
        private Coroutine burnRoutine;
        private RunProgressData savedRecord = new RunProgressData();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            Time.timeScale = 1f;
        }

        private void Start()
        {
            LoadBestRecordAsync();
            EnterTitleState();
        }

        private void Update()
        {
            if (State == GameState.Playing)
            {
                RunElapsedSeconds += Time.deltaTime;
                if (ball != null && ball.RallyCount > BestRallyThisRun)
                    BestRallyThisRun = ball.RallyCount;
            }

            HandleGlobalInput();
        }

        private void HandleGlobalInput()
        {
            if (transitioning) return;

            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;

            if (State == GameState.Title)
            {
                bool keyStart = kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame);
                if (keyStart)
                {
                    StartNewRun();
                }
            }
            else if (State == GameState.Playing || State == GameState.Paused)
            {
                if (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame))
                {
                    TogglePause();
                }
            }
            else if (State == GameState.Won || State == GameState.Lost)
            {
                if (kb != null && kb.rKey.wasPressedThisFrame)
                {
                    RestartRun();
                }
            }
            else if (State == GameState.BossReward)
            {
                if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                {
                    ClaimRewardAndContinue();
                }
            }
        }

        private void SetState(GameState newState)
        {
            State = newState;
            StateChanged?.Invoke(newState);
            if (UIManager.Instance != null)
                UIManager.Instance.OnGameStateChanged(newState);
        }

        public void EnterTitleState()
        {
            Time.timeScale = 1f;
            if (FeelManager.Instance != null) FeelManager.Instance.RestoreTimeScale();
            if (AudioManager.Instance != null) AudioManager.Instance.SetPausedDuck(false);
            if (ball != null)
            {
                ball.ClearAllDecoys();
                ball.HoldAt(new Vector3(0f, 1.38f, 0f));
            }
            if (bossController != null)
            {
                bossController.StopServe();
                if (bossRoster != null && bossRoster.Length > 0)
                {
                    bossController.LoadBoss(bossRoster[0]);
                    if (risingNet != null) risingNet.ConfigureForBoss(bossRoster[0]);
                    if (arena != null) arena.ApplyBossAtmosphere(bossRoster[0]);
                }
            }
            if (playerPaddle != null && starterPaddle != null)
                playerPaddle.EquipPaddle(starterPaddle);
            if (arena != null) arena.SetCameraMode(titleMode: true);

            SetState(GameState.Title);
        }

        public void StartNewRun()
        {
            if (transitioning) return;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUiClick();
            StartCoroutine(TransitionRoutine(() =>
            {
                Time.timeScale = 1f;
                if (FeelManager.Instance != null) FeelManager.Instance.RestoreTimeScale();
                if (AudioManager.Instance != null) AudioManager.Instance.SetPausedDuck(false);

                CurrentBossIndex = 0;
                BossesDefeated = 0;
                BestRallyThisRun = 0;
                PerfectHitsThisRun = 0;
                RunElapsedSeconds = 0f;
                PlayerHp = playerMaxHp;
                lastServedBall = null;

                // First fight ALWAYS begins with the Plain Starter Paddle (no abilities!)
                if (playerPaddle != null && starterPaddle != null)
                {
                    playerPaddle.EquipPaddle(starterPaddle);
                    playerPaddle.ResetForRound();
                }

                if (arena != null) arena.SetCameraMode(titleMode: false);

                SetupCurrentBoss();
                SetState(GameState.Playing);
                ServeNextBall(announceShift: false);
            }));
        }

        private void SetupCurrentBoss()
        {
            BossData boss = ActiveBoss;
            if (boss == null) return;
            if (burnRoutine != null) { StopCoroutine(burnRoutine); burnRoutine = null; }

            BossMaxHp = boss.maxHp;
            BossHp = boss.maxHp;

            if (bossController != null) bossController.LoadBoss(boss);
            if (risingNet != null) risingNet.ConfigureForBoss(boss);
            if (ball != null) ball.ConfigureArenaRules(boss);
            if (arena != null) arena.ApplyBossAtmosphere(boss);

            if (UIManager.Instance != null)
            {
                int total = bossRoster != null ? bossRoster.Length : 1;
                UIManager.Instance.RefreshBossHud(boss, BossHp, BossMaxHp, instant: true, bossNumber: CurrentBossIndex + 1, totalBosses: total);
                UIManager.Instance.RefreshPlayerHp(PlayerHp, playerMaxHp, instant: true);
                UIManager.Instance.RefreshRallyHud(0, basePlayerDamage);
            }
        }

        public void TogglePause()
        {
            if (State == GameState.Playing)
            {
                if (AudioManager.Instance != null)
                {
                    AudioManager.Instance.PlayUiClick();
                    AudioManager.Instance.SetPausedDuck(true);
                }
                Time.timeScale = 0f;
                SetState(GameState.Paused);
            }
            else if (State == GameState.Paused)
            {
                if (AudioManager.Instance != null)
                {
                    AudioManager.Instance.PlayUiClick();
                    AudioManager.Instance.SetPausedDuck(false);
                }
                Time.timeScale = 1f;
                SetState(GameState.Playing);
            }
        }

        public void RegisterPerfectHit()
        {
            PerfectHitsThisRun++;
        }

        /// <summary>
        /// Called by BallController whenever a point ends. Scoring deals HP damage!
        /// Every time the player damages a boss, the boss switches to a random new ball type on their serve.
        /// </summary>
        public void OnPointScored(bool playerScored, Vector3 impactPos)
        {
            if (State != GameState.Playing) return;

            if (ball != null && ball.RallyCount > BestRallyThisRun)
                BestRallyThisRun = ball.RallyCount;

            if (playerScored)
            {
                float paddleBonus = (playerPaddle != null && playerPaddle.EquippedPaddle != null)
                    ? playerPaddle.EquippedPaddle.damageBonus
                    : 0f;
                bool applyBurn = ball != null && ball.IsMoltenIgnited;
                float dmg = ball != null ? ball.ComputeCurrentDamage(basePlayerDamage, paddleBonus) : basePlayerDamage;
                ApplyBossDamage(dmg, impactPos, applyBurn);
            }
            else
            {
                float bossDmg = ActiveBoss != null ? ActiveBoss.returnDamage : 20f;
                if (ball != null && ball.CurrentBallType != null)
                    bossDmg = Mathf.Round(bossDmg * Mathf.Lerp(1f, ball.CurrentBallType.damageMultiplier, 0.5f));
                ApplyPlayerDamage(bossDmg, impactPos);
            }
        }

        public void ApplyBossDamage(float damage, Vector3 impactPos, bool igniteBurn = false)
        {
            if (State != GameState.Playing) return;
            BossHp = Mathf.Max(0f, BossHp - damage);

            if (bossController != null) bossController.TriggerDamageRecoil();
            if (AudioManager.Instance != null) AudioManager.Instance.PlayDamage(playerDamaged: false);
            if (FeelManager.Instance != null) FeelManager.Instance.OnDamageImpact(impactPos, bossDamaged: true);
            if (UIManager.Instance != null)
            {
                int total = bossRoster != null ? bossRoster.Length : 1;
                UIManager.Instance.RefreshBossHud(ActiveBoss, BossHp, BossMaxHp, instant: false, bossNumber: CurrentBossIndex + 1, totalBosses: total);
                UIManager.Instance.ShowCallout($"-{Mathf.RoundToInt(damage)} HP!", igniteBurn ? Palette.MagmaGlow : Palette.GiltAccent);
            }

            if (BossHp <= 0f)
            {
                OnBossDefeated();
            }
            else
            {
                if (igniteBurn)
                {
                    if (burnRoutine != null) StopCoroutine(burnRoutine);
                    burnRoutine = StartCoroutine(BossBurnDotCoroutine());
                }
                // User's core twist: every time you damage a boss and it's their turn,
                // the ball randomly shifts to another ball type from the boss's pool!
                if (playerPaddle != null) playerPaddle.ResetForRound();
                ServeNextBall(announceShift: true);
            }
        }

        private IEnumerator BossBurnDotCoroutine()
        {
            for (int tick = 0; tick < 3; tick++)
            {
                float wait = 0f;
                while (wait < 1.25f)
                {
                    if (State == GameState.Playing) wait += Time.deltaTime;
                    else if (State != GameState.Paused) { burnRoutine = null; yield break; }
                    yield return null;
                }
                if (State != GameState.Playing || BossHp <= 0f) { burnRoutine = null; yield break; }

                BossHp = Mathf.Max(0f, BossHp - 4f);
                if (VfxManager.Instance != null && bossController != null)
                    VfxManager.Instance.EmitBurst(bossController.characterAnchor.position + Vector3.up * 1.4f, Palette.MagmaGlow, 10, 1.0f, 0.9f);
                if (UIManager.Instance != null)
                {
                    int total = bossRoster != null ? bossRoster.Length : 1;
                    UIManager.Instance.RefreshBossHud(ActiveBoss, BossHp, BossMaxHp, instant: false, bossNumber: CurrentBossIndex + 1, totalBosses: total);
                }
                if (BossHp <= 0f)
                {
                    burnRoutine = null;
                    OnBossDefeated();
                    yield break;
                }
            }
            burnRoutine = null;
        }

        public void ApplyPlayerDamage(float damage, Vector3 impactPos)
        {
            if (State != GameState.Playing) return;
            PlayerHp = Mathf.Max(0f, PlayerHp - damage);

            if (AudioManager.Instance != null) AudioManager.Instance.PlayDamage(playerDamaged: true);
            if (FeelManager.Instance != null) FeelManager.Instance.OnDamageImpact(impactPos, bossDamaged: false);
            if (UIManager.Instance != null)
            {
                UIManager.Instance.RefreshPlayerHp(PlayerHp, playerMaxHp, instant: false);
                UIManager.Instance.ShowCallout($"OUCH! -{Mathf.RoundToInt(damage)} HP", Palette.VermilionDanger);
            }

            if (PlayerHp <= 0f)
            {
                TriggerLose();
            }
            else
            {
                if (playerPaddle != null) playerPaddle.ResetForRound();
                ServeNextBall(announceShift: false);
            }
        }

        private void ServeNextBall(bool announceShift)
        {
            BallTypeData chosen = PickNextBall(announceShift);
            lastServedBall = chosen;
            if (UIManager.Instance != null)
                UIManager.Instance.RefreshRallyHud(0, basePlayerDamage);
            if (bossController != null)
                bossController.BeginTelegraphedServe(chosen, announceShift);
        }

        private BallTypeData PickNextBall(bool randomizeForBossDamage)
        {
            BossData boss = ActiveBoss;
            if (boss == null || boss.ballPool == null || boss.ballPool.Length == 0)
                return fallbackBall;

            // Start every new boss fight with the first pool ball (Standard) so players read the table twist first
            if (!randomizeForBossDamage && lastServedBall == null)
                return boss.ballPool[0];

            if (!randomizeForBossDamage && lastServedBall != null)
                return lastServedBall;

            // Pick a random ball from the pool, avoiding repeating the same one twice when pool has > 1
            if (boss.ballPool.Length == 1)
                return boss.ballPool[0];

            for (int tries = 0; tries < 6; tries++)
            {
                BallTypeData candidate = boss.ballPool[UnityEngine.Random.Range(0, boss.ballPool.Length)];
                if (candidate != null && candidate != lastServedBall)
                    return candidate;
            }
            return boss.ballPool[0];
        }

        private void OnBossDefeated()
        {
            BossesDefeated++;
            if (ball != null)
            {
                ball.ClearAllDecoys();
                ball.HoldAt(new Vector3(0f, 1.4f, 0f));
            }
            if (bossController != null) bossController.StopServe();
            if (FeelManager.Instance != null) FeelManager.Instance.RestoreTimeScale();
            if (AudioManager.Instance != null) AudioManager.Instance.PlayVictorySting();
            if (VfxManager.Instance != null) VfxManager.Instance.EmitMilestoneConfetti(new Vector3(0f, 1.5f, 1.2f), 46);

            SaveProgressAsync();

            bool hasMoreBosses = bossRoster != null && (CurrentBossIndex + 1) < bossRoster.Length;
            if (hasMoreBosses)
            {
                PaddleData loot = ActiveBoss != null ? ActiveBoss.rewardPaddle : null;
                if (UIManager.Instance != null)
                    UIManager.Instance.PopulateBossReward(ActiveBoss, loot, bossRewardHealAmount, nextBossNumber: CurrentBossIndex + 2, totalBosses: bossRoster.Length);
                SetState(GameState.BossReward);
            }
            else
            {
                TriggerWin();
            }
        }

        public void ClaimRewardAndContinue()
        {
            if (State != GameState.BossReward || transitioning) return;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUiClick();

            PaddleData reward = ActiveBoss != null ? ActiveBoss.rewardPaddle : null;
            StartCoroutine(TransitionRoutine(() =>
            {
                CurrentBossIndex++;
                PlayerHp = Mathf.Min(playerMaxHp, PlayerHp + bossRewardHealAmount);
                lastServedBall = null;

                if (playerPaddle != null && reward != null)
                {
                    playerPaddle.EquipPaddle(reward);
                    playerPaddle.ResetForRound();
                }

                SetupCurrentBoss();
                SetState(GameState.Playing);
                ServeNextBall(announceShift: false);
            }));
        }

        public void TriggerWin()
        {
            if (State == GameState.Won) return;
            if (ball != null) ball.ClearAllDecoys();
            if (bossController != null) bossController.StopServe();
            if (FeelManager.Instance != null) FeelManager.Instance.RestoreTimeScale();
            if (AudioManager.Instance != null) AudioManager.Instance.PlayVictorySting();
            if (VfxManager.Instance != null) VfxManager.Instance.EmitMilestoneConfetti(new Vector3(0f, 1.8f, 0f), 50);

            SaveProgressAsync();
            if (UIManager.Instance != null)
                UIManager.Instance.PopulateEndScreen(true, BossesDefeated, BestRallyThisRun, PerfectHitsThisRun, RunElapsedSeconds);
            SetState(GameState.Won);
        }

        public void TriggerLose()
        {
            if (State == GameState.Lost) return;
            if (ball != null) ball.ClearAllDecoys();
            if (bossController != null) bossController.StopServe();
            if (FeelManager.Instance != null) FeelManager.Instance.RestoreTimeScale();
            if (AudioManager.Instance != null) AudioManager.Instance.PlayDefeatSting();

            SaveProgressAsync();
            if (UIManager.Instance != null)
                UIManager.Instance.PopulateEndScreen(false, BossesDefeated, BestRallyThisRun, PerfectHitsThisRun, RunElapsedSeconds);
            SetState(GameState.Lost);
        }

        public void RestartRun()
        {
            if (transitioning) return;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUiClick();
            StartCoroutine(TransitionRoutine(() =>
            {
                Time.timeScale = 1f;
                if (FeelManager.Instance != null) FeelManager.Instance.RestoreTimeScale();
                Scene active = SceneManager.GetActiveScene();
                SceneManager.LoadScene(active.buildIndex >= 0 ? active.buildIndex : 0);
            }));
        }

        public void ReturnToTitle()
        {
            if (transitioning) return;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUiClick();
            StartCoroutine(TransitionRoutine(EnterTitleState));
        }

        private IEnumerator TransitionRoutine(Action midAction)
        {
            transitioning = true;
            if (UIManager.Instance != null)
                yield return UIManager.Instance.FadeTransition(0f, 1f, 0.16f);

            midAction?.Invoke();

            if (UIManager.Instance != null)
                yield return UIManager.Instance.FadeTransition(1f, 0f, 0.22f);
            transitioning = false;
        }

        private async void LoadBestRecordAsync()
        {
            try
            {
                int localBosses = PlayerPrefs.GetInt("RM_BestBosses", 0);
                int localRally = PlayerPrefs.GetInt("RM_BestRally", 0);
                savedRecord.bestBossesCleared = localBosses;
                savedRecord.longestRally = localRally;

                RunProgressData cloud = await PlayerSave.LoadAsync<RunProgressData>(null);
                if (cloud != null)
                {
                    savedRecord.bestBossesCleared = Mathf.Max(savedRecord.bestBossesCleared, cloud.bestBossesCleared);
                    savedRecord.longestRally = Mathf.Max(savedRecord.longestRally, cloud.longestRally);
                    savedRecord.totalPerfectHits = Mathf.Max(savedRecord.totalPerfectHits, cloud.totalPerfectHits);
                }
            }
            catch
            {
                // Cloud Save is optional offline; local PlayerPrefs fallback stays intact
            }
        }

        private async void SaveProgressAsync()
        {
            try
            {
                savedRecord.bestBossesCleared = Mathf.Max(savedRecord.bestBossesCleared, BossesDefeated);
                savedRecord.longestRally = Mathf.Max(savedRecord.longestRally, BestRallyThisRun);
                savedRecord.totalPerfectHits += PerfectHitsThisRun;

                PlayerPrefs.SetInt("RM_BestBosses", savedRecord.bestBossesCleared);
                PlayerPrefs.SetInt("RM_BestRally", savedRecord.longestRally);
                PlayerPrefs.Save();

                await PlayerSave.SaveAsync(savedRecord);
            }
            catch
            {
                // Local save already persisted cleanly
            }
        }
    }
}
