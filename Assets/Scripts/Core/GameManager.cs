using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace RallyMonarch
{
    public enum GameState
    {
        Title,
        PreFightLoadout,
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
    /// persistent unlocked Paddle & Ball collections, Pre-Fight Loadout flow, and Cloud/Local save.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Scene References")]
        public BallController ball;
        public PlayerPaddleController playerPaddle;
        public BossController bossController;
        public ArenaController arena;

        [Header("Content Roster")]
        public PaddleData starterPaddle;
        public BallTypeData starterBall;
        public BossData[] bossRoster;
        public BallTypeData fallbackBall;

        [Header("Balance Tunables")]
        public float playerMaxHp = 100f;
        public float basePlayerDamage = 20f;
        public float bossRewardHealAmount = 100f;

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

        // Persistent run loadout collections (never discard previously collected gear)
        public List<PaddleData> UnlockedPaddles { get; } = new List<PaddleData>();
        public List<BallTypeData> UnlockedBalls { get; } = new List<BallTypeData>();
        public PaddleData SelectedPlayerPaddle { get; private set; }
        public BallTypeData SelectedPlayerBall { get; private set; }

        private bool transitioning;
        private RunProgressData savedRecord = new RunProgressData();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            if (TimekeeperScreenEffects.Instance == null && GetComponent<TimekeeperScreenEffects>() == null)
                gameObject.AddComponent<TimekeeperScreenEffects>();
            RestoreTimeScaleSafe();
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

        private void RestoreTimeScaleSafe()
        {
            if (FeelManager.Instance != null)
                FeelManager.Instance.RestoreTimeScale();
            else
                Time.timeScale = 1f;
        }

        private void SetPausedTimeScaleSafe(bool paused)
        {
            if (FeelManager.Instance != null)
                FeelManager.Instance.SetPaused(paused);
            else
                Time.timeScale = paused ? 0f : 1f;
        }

        private BallTypeData GetStarterBall()
        {
            return starterBall != null ? starterBall : fallbackBall;
        }

        private float GetEquippedPaddleDamageBonus()
        {
            if (playerPaddle != null && playerPaddle.EquippedPaddle != null)
                return playerPaddle.EquippedPaddle.damageBonus;
            return SelectedPlayerPaddle != null ? SelectedPlayerPaddle.damageBonus : 0f;
        }

        private float ComputeServeDisplayDamage()
        {
            float paddleBonus = GetEquippedPaddleDamageBonus();
            BallTypeData playerBall = SelectedPlayerBall != null ? SelectedPlayerBall : GetStarterBall();
            if (ball != null)
                return ball.ComputeCurrentDamage(basePlayerDamage, paddleBonus, playerBall);

            float mult = playerBall != null ? playerBall.damageMultiplier : 1f;
            return Mathf.Round((basePlayerDamage + paddleBonus) * mult);
        }

        private void HandleGlobalInput()
        {
            if (transitioning) return;

            Keyboard kb = Keyboard.current;

            if (State == GameState.Title)
            {
                bool keyStart = kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame);
                if (keyStart)
                {
                    StartNewRun();
                }
            }
            else if (State == GameState.PreFightLoadout)
            {
                if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                {
                    ConfirmLoadoutAndStartFight();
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
            RestoreTimeScaleSafe();
            if (AudioManager.Instance != null) AudioManager.Instance.SetPausedDuck(false);
            if (ball != null)
            {
                ball.HoldAt(new Vector3(0f, 1.38f, 0f));
            }
            if (bossController != null)
            {
                bossController.StopServe();
                bossController.ClearBossTimeEffects();
                if (bossRoster != null && bossRoster.Length > 0)
                {
                    bossController.LoadBoss(bossRoster[0]);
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
                RestoreTimeScaleSafe();
                if (AudioManager.Instance != null) AudioManager.Instance.SetPausedDuck(false);

                CurrentBossIndex = 0;
                BossesDefeated = 0;
                BestRallyThisRun = 0;
                PerfectHitsThisRun = 0;
                RunElapsedSeconds = 0f;
                PlayerHp = playerMaxHp;

                // Initialize persistent run collections with Starter Paddle & Starter Ball
                UnlockedPaddles.Clear();
                if (starterPaddle != null) UnlockedPaddles.Add(starterPaddle);

                UnlockedBalls.Clear();
                BallTypeData baseBall = GetStarterBall();
                if (baseBall != null) UnlockedBalls.Add(baseBall);

                SelectedPlayerPaddle = starterPaddle;
                SelectedPlayerBall = baseBall;

                OpenPreFightLoadoutInternal();
            }));
        }

        private void OpenPreFightLoadoutInternal()
        {
            RestoreTimeScaleSafe();

            if (bossController != null)
            {
                bossController.StopServe();
                bossController.ClearBossTimeEffects();
                if (ActiveBoss != null) bossController.LoadBoss(ActiveBoss);
            }
            if (ActiveBoss != null)
            {
                if (arena != null)
                {
                    arena.ApplyBossAtmosphere(ActiveBoss);
                    arena.SetCameraMode(titleMode: true);
                }
            }
            if (playerPaddle != null && SelectedPlayerPaddle != null)
            {
                playerPaddle.EquipPaddle(SelectedPlayerPaddle);
                playerPaddle.ResetForRound(resetCharge: true);
            }
            if (ball != null)
            {
                ball.SetMatchBalls(SelectedPlayerBall, ActiveBoss != null ? ActiveBoss.GetSignatureBall(fallbackBall) : fallbackBall);
                ball.HoldAt(new Vector3(0f, 1.38f, 0f));
            }

            if (UIManager.Instance != null)
            {
                int total = bossRoster != null ? bossRoster.Length : 1;
                UIManager.Instance.PopulatePreFightLoadout(
                    ActiveBoss,
                    CurrentBossIndex + 1,
                    total,
                    UnlockedPaddles,
                    UnlockedBalls,
                    SelectedPlayerPaddle,
                    SelectedPlayerBall
                );
            }

            SetState(GameState.PreFightLoadout);
        }

        public void SelectPlayerPaddle(PaddleData paddle)
        {
            if (paddle == null || !UnlockedPaddles.Contains(paddle)) return;
            SelectedPlayerPaddle = paddle;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUiClick();

            if (playerPaddle != null)
                playerPaddle.EquipPaddle(SelectedPlayerPaddle);

            if (State == GameState.PreFightLoadout && UIManager.Instance != null)
            {
                int total = bossRoster != null ? bossRoster.Length : 1;
                UIManager.Instance.PopulatePreFightLoadout(
                    ActiveBoss,
                    CurrentBossIndex + 1,
                    total,
                    UnlockedPaddles,
                    UnlockedBalls,
                    SelectedPlayerPaddle,
                    SelectedPlayerBall
                );
            }
        }

        public void SelectPlayerBall(BallTypeData ballData)
        {
            if (ballData == null || !UnlockedBalls.Contains(ballData)) return;
            SelectedPlayerBall = ballData;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUiClick();

            if (ball != null)
                ball.SetMatchBalls(SelectedPlayerBall, ActiveBoss != null ? ActiveBoss.GetSignatureBall(fallbackBall) : fallbackBall);

            if (State == GameState.PreFightLoadout && UIManager.Instance != null)
            {
                int total = bossRoster != null ? bossRoster.Length : 1;
                UIManager.Instance.PopulatePreFightLoadout(
                    ActiveBoss,
                    CurrentBossIndex + 1,
                    total,
                    UnlockedPaddles,
                    UnlockedBalls,
                    SelectedPlayerPaddle,
                    SelectedPlayerBall
                );
            }
        }

        public void ConfirmLoadoutAndStartFight()
        {
            if (State != GameState.PreFightLoadout || transitioning) return;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUiClick();

            StartCoroutine(TransitionRoutine(() =>
            {
                RestoreTimeScaleSafe();
                if (AudioManager.Instance != null) AudioManager.Instance.SetPausedDuck(false);
                if (arena != null) arena.SetCameraMode(titleMode: false);

                if (playerPaddle != null && SelectedPlayerPaddle != null)
                {
                    playerPaddle.EquipPaddle(SelectedPlayerPaddle);
                    playerPaddle.ResetForRound(resetCharge: true);
                }

                SetupCurrentBoss();
                SetState(GameState.Playing);
                ServeNextBall(announceBossBall: true);
            }));
        }

        private void SetupCurrentBoss()
        {
            BossData boss = ActiveBoss;
            if (boss == null) return;

            PlayerHp = playerMaxHp;
            BossMaxHp = boss.maxHp;
            BossHp = boss.maxHp;

            BallTypeData playerBall = SelectedPlayerBall != null ? SelectedPlayerBall : GetStarterBall();
            BallTypeData bossBall = boss.GetSignatureBall(fallbackBall);

            if (bossController != null) bossController.LoadBoss(boss);
            if (ball != null)
            {
                ball.ConfigureArenaRules(boss);
                ball.SetMatchBalls(playerBall, bossBall);
                ball.ResetSnapCooldownsForMatch();
            }
            if (arena != null) arena.ApplyBossAtmosphere(boss);
            if (playerPaddle != null) playerPaddle.ResetForRound(resetCharge: true);

            if (UIManager.Instance != null)
            {
                int total = bossRoster != null ? bossRoster.Length : 1;
                UIManager.Instance.RefreshBossHud(boss, BossHp, BossMaxHp, instant: true, bossNumber: CurrentBossIndex + 1, totalBosses: total);
                UIManager.Instance.RefreshPlayerHp(PlayerHp, playerMaxHp, instant: true);
                UIManager.Instance.RefreshBallHud(bossBall, playerBall);
                UIManager.Instance.RefreshRallyHud(0, ComputeServeDisplayDamage());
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
                SetPausedTimeScaleSafe(true);
                SetState(GameState.Paused);
            }
            else if (State == GameState.Paused)
            {
                if (AudioManager.Instance != null)
                {
                    AudioManager.Instance.PlayUiClick();
                    AudioManager.Instance.SetPausedDuck(false);
                }
                SetPausedTimeScaleSafe(false);
                SetState(GameState.Playing);
            }
        }

        public void RegisterPerfectHit()
        {
            PerfectHitsThisRun++;
        }

        /// <summary>
        /// Called by BallController whenever a point ends. Scoring deals HP damage!
        /// </summary>
        public void OnPointScored(bool playerScored, Vector3 impactPos)
        {
            if (State != GameState.Playing) return;
            if (bossController != null) bossController.ClearBossTimeEffects();

            if (ball != null && ball.RallyCount > BestRallyThisRun)
                BestRallyThisRun = ball.RallyCount;

            if (playerScored)
            {
                float paddleBonus = GetEquippedPaddleDamageBonus();
                float dmg = ball != null
                    ? ball.ComputeCurrentDamage(basePlayerDamage, paddleBonus)
                    : ComputeServeDisplayDamage();
                ApplyBossDamage(dmg, impactPos);
            }
            else
            {
                float bossDmg = ActiveBoss != null ? ActiveBoss.returnDamage : 20f;
                BallTypeData bossBall = ball != null && ball.BossBallType != null
                    ? ball.BossBallType
                    : (ActiveBoss != null ? ActiveBoss.GetSignatureBall(fallbackBall) : null);
                if (bossBall != null)
                    bossDmg = Mathf.Round(bossDmg * Mathf.Lerp(1f, bossBall.damageMultiplier, 0.5f));
                ApplyPlayerDamage(bossDmg, impactPos);
            }
        }

        public void ApplyBossDamage(float damage, Vector3 impactPos)
        {
            if (State != GameState.Playing) return;
            BossHp = Mathf.Max(0f, BossHp - damage);

            if (bossController != null)
            {
                bossController.TriggerDamageRecoil();
                bossController.OnBossHpChanged(BossHp, BossMaxHp);
            }
            if (AudioManager.Instance != null) AudioManager.Instance.PlayDamage(playerDamaged: false);
            if (FeelManager.Instance != null) FeelManager.Instance.OnDamageImpact(impactPos, bossDamaged: true);
            if (UIManager.Instance != null)
            {
                int total = bossRoster != null ? bossRoster.Length : 1;
                UIManager.Instance.RefreshBossHud(ActiveBoss, BossHp, BossMaxHp, instant: false, bossNumber: CurrentBossIndex + 1, totalBosses: total);
                UIManager.Instance.ShowCallout($"-{Mathf.RoundToInt(damage)} HP!", Palette.GiltAccent);
            }

            if (BossHp <= 0f)
            {
                OnBossDefeated();
            }
            else
            {
                if (playerPaddle != null) playerPaddle.ResetForRound(resetCharge: false);
                ServeNextBall(announceBossBall: false);
            }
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
                if (playerPaddle != null) playerPaddle.ResetForRound(resetCharge: false);
                ServeNextBall(announceBossBall: false);
            }
        }

        private void ServeNextBall(bool announceBossBall)
        {
            BallTypeData playerBall = SelectedPlayerBall != null ? SelectedPlayerBall : GetStarterBall();
            BallTypeData bossBall = ActiveBoss != null ? ActiveBoss.GetSignatureBall(fallbackBall) : fallbackBall;

            if (ball != null)
                ball.SetMatchBalls(playerBall, bossBall);

            if (UIManager.Instance != null)
            {
                UIManager.Instance.RefreshBallHud(bossBall, playerBall);
                UIManager.Instance.RefreshRallyHud(0, ComputeServeDisplayDamage());
            }

            if (bossController != null)
                bossController.BeginTelegraphedServe(bossBall, announceBossBall);
        }

        private void OnBossDefeated()
        {
            BossesDefeated++;

            if (ball != null)
            {
                ball.HoldAt(new Vector3(0f, 1.4f, 0f));
            }
            if (bossController != null)
            {
                bossController.StopServe();
                bossController.ClearBossTimeEffects();
            }
            if (playerPaddle != null) playerPaddle.ClearAllMoveStates();
            RestoreTimeScaleSafe();
            if (AudioManager.Instance != null) AudioManager.Instance.PlayVictorySting();
            if (VfxManager.Instance != null) VfxManager.Instance.EmitMilestoneConfetti(new Vector3(0f, 1.5f, 1.2f), 46);

            // Unlock defeated boss's Paddle AND Signature Ball into persistent run collections
            PaddleData lootPaddle = ActiveBoss != null ? ActiveBoss.rewardPaddle : null;
            BallTypeData lootBall = ActiveBoss != null ? ActiveBoss.GetSignatureBall(null) : null;

            if (lootPaddle != null && !UnlockedPaddles.Contains(lootPaddle))
                UnlockedPaddles.Add(lootPaddle);
            if (lootBall != null && !UnlockedBalls.Contains(lootBall))
                UnlockedBalls.Add(lootBall);

            // Pre-select newly earned gear for convenience (player can switch freely in Pre-Fight Loadout!)
            if (lootPaddle != null) SelectedPlayerPaddle = lootPaddle;
            if (lootBall != null) SelectedPlayerBall = lootBall;

            SaveProgressAsync();

            bool hasMoreBosses = bossRoster != null && (CurrentBossIndex + 1) < bossRoster.Length;
            if (hasMoreBosses)
            {
                if (UIManager.Instance != null)
                    UIManager.Instance.PopulateBossReward(ActiveBoss, lootPaddle, lootBall, bossRewardHealAmount, nextBossNumber: CurrentBossIndex + 2, totalBosses: bossRoster.Length);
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

            StartCoroutine(TransitionRoutine(() =>
            {
                CurrentBossIndex++;
                PlayerHp = playerMaxHp;
                OpenPreFightLoadoutInternal();
            }));
        }

        public void TriggerWin()
        {
            if (State == GameState.Won) return;
            if (bossController != null)
            {
                bossController.StopServe();
                bossController.ClearBossTimeEffects();
            }
            if (playerPaddle != null) playerPaddle.ClearAllMoveStates();
            RestoreTimeScaleSafe();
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
            if (bossController != null)
            {
                bossController.StopServe();
                bossController.ClearBossTimeEffects();
            }
            if (playerPaddle != null) playerPaddle.ClearAllMoveStates();
            RestoreTimeScaleSafe();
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
                RestoreTimeScaleSafe();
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
