using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RallyMonarch.Editor
{
    /// <summary>
    /// One-click & automatic first-import setup for Boss #1: The Timekeeper.
    /// Remaps FBX models onto RallyMonarch/SurrealToon materials, creates prefabs & ScriptableObject assets,
    /// Wires Boss 1 (The Timekeeper) in MainArena.unity and configures TimekeeperArenaController cleanly.
    /// </summary>
    [InitializeOnLoad]
    public static class TimekeeperSetup
    {
        private const string BossAssetPath = "Assets/Data/Boss_01_Timekeeper.asset";
        private const string PaddleAssetPath = "Assets/Data/Paddle_Timekeeper.asset";
        private const string BallAssetPath = "Assets/Data/Ball_Timekeeper.asset";
        private const string StandardBallPath = "Assets/Data/Ball_Standard.asset";

        private const string BossFbxPath = "Assets/Models/Boss_Timekeeper.fbx";
        private const string PaddleFbxPath = "Assets/Models/Paddle_Timekeeper.fbx";
        private const string TableFbxPath = "Assets/Models/Table_Timekeeper.fbx";
        private const string ArenaFbxPath = "Assets/Models/Arena_Timekeeper.fbx";
        private const string BallFbxPath = "Assets/Models/Ball_ChronosOrb.fbx";

        private const string BossPrefabPath = "Assets/Prefabs/PF_Boss_Timekeeper.prefab";
        private const string PaddlePrefabPath = "Assets/Prefabs/PF_Paddle_Timekeeper.prefab";
        private const string TablePrefabPath = "Assets/Prefabs/PF_Table_Timekeeper.prefab";
        private const string ArenaPrefabPath = "Assets/Prefabs/PF_Arena_Timekeeper.prefab";
        private const string BallPrefabPath = "Assets/Prefabs/PF_Ball_ChronosOrb.prefab";

        private const string MainScenePath = "Assets/Scenes/MainArena.unity";

        static TimekeeperSetup()
        {
            EditorApplication.delayCall += AutoSetupOnceIfNeeded;
        }

        private static void AutoSetupOnceIfNeeded()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (AssetDatabase.LoadAssetAtPath<BossData>(BossAssetPath) == null)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(BossFbxPath) != null)
                    SetupTimekeeperAll();
                return;
            }

            // Auto-wire the sculpted Chronos Orb 3D prefab once after Ball_ChronosOrb.fbx imports
            BallTypeData timeBall = AssetDatabase.LoadAssetAtPath<BallTypeData>(BallAssetPath);
            if (timeBall != null && timeBall.customModelPrefab == null &&
                AssetDatabase.LoadAssetAtPath<GameObject>(BallFbxPath) != null)
            {
                SyncChronosOrbOnly();
            }

            // One-shot clean removal of deleted legacy bosses' scene objects (ManorChamber, RallyTable, PortalRails, MagmaHazards, GravityVortex)
            CleanLegacySceneObjectsIfNeeded();
        }

        [MenuItem("RallyMonarch/Clean Legacy Scene Objects")]
        public static void CleanLegacySceneObjectsIfNeeded()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid() || !activeScene.isLoaded) return;

            var legacySet = new HashSet<string>
            {
                "ManorChamber",
                "RallyTable",
                "PortalRail_Left",
                "PortalRail_Right",
                "MagmaHazards",
                "GravityVortexVisual"
            };

            bool dirty = false;
            foreach (GameObject rootGo in activeScene.GetRootGameObjects())
            {
                if (rootGo != null && legacySet.Contains(rootGo.name))
                {
                    Object.DestroyImmediate(rootGo);
                    dirty = true;
                }
            }

            GameManager gm = Object.FindAnyObjectByType<GameManager>();
            BossData timeBoss = AssetDatabase.LoadAssetAtPath<BossData>(BossAssetPath);
            if (gm != null && timeBoss != null)
            {
                if (gm.bossRoster == null || gm.bossRoster.Length != 1 || gm.bossRoster[0] != timeBoss)
                {
                    gm.bossRoster = new[] { timeBoss };
                    EditorUtility.SetDirty(gm);
                    dirty = true;
                }
            }

            if (dirty)
            {
                EditorSceneManager.MarkSceneDirty(activeScene);
                EditorSceneManager.SaveScene(activeScene);
                Debug.Log("[RallyMonarch] Removed legacy boss/manor scene objects and locked bossRoster to Boss #1: The Timekeeper!");
            }
        }

        [MenuItem("RallyMonarch/Setup Boss 1 - The Timekeeper")]
        public static void SetupTimekeeperAll()
        {
            // 1. Remap all 5 Blender FBX imports to existing RallyMonarch/SurrealToon materials
            RemapFbxMaterials(BossFbxPath);
            RemapFbxMaterials(PaddleFbxPath);
            RemapFbxMaterials(TableFbxPath);
            RemapFbxMaterials(ArenaFbxPath);
            RemapFbxMaterials(BallFbxPath);
            AssetDatabase.Refresh();

            // 2. Build/Update clean Prefabs
            GameObject bossPrefab = CreateOrUpdatePrefab(BossFbxPath, BossPrefabPath, "PF_Boss_Timekeeper");
            GameObject paddlePrefab = CreateOrUpdatePrefab(PaddleFbxPath, PaddlePrefabPath, "PF_Paddle_Timekeeper");
            GameObject tablePrefab = CreateOrUpdatePrefab(TableFbxPath, TablePrefabPath, "PF_Table_Timekeeper");
            GameObject arenaPrefab = CreateOrUpdatePrefab(ArenaFbxPath, ArenaPrefabPath, "PF_Arena_Timekeeper");
            GameObject ballPrefab = CreateOrUpdatePrefab(BallFbxPath, BallPrefabPath, "PF_Ball_ChronosOrb");

            // 3. Create/Update Data Assets (Ball, Paddle, Boss)
            BallTypeData timeBall = CreateOrUpdateBallAsset(ballPrefab);
            PaddleData timePaddle = CreateOrUpdatePaddleAsset(paddlePrefab);
            BossData timeBoss = CreateOrUpdateBossAsset(timeBall, timePaddle, bossPrefab);

            AssetDatabase.SaveAssets();

            // 4. Wire MainArena.unity scene cleanly
            WireMainArenaScene(timeBoss, arenaPrefab, tablePrefab);

            Debug.Log("[RallyMonarch] Boss #1: The Timekeeper assets, SurrealToon materials, prefabs, and MainArena scene wired successfully!");
        }

        private static void RemapFbxMaterials(string fbxPath)
        {
            ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogWarning($"[TimekeeperSetup] Missing FBX at {fbxPath}");
                return;
            }

            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;

            // Explicitly map every material name onto Assets/Materials/<Name>.mat
            string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/Materials" });
            var matByName = new Dictionary<string, Material>();
            foreach (string guid in matGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat != null && !matByName.ContainsKey(mat.name))
                    matByName[mat.name] = mat;
            }

            Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            foreach (Object obj in subAssets)
            {
                if (obj is Material embedded && matByName.TryGetValue(embedded.name, out Material projectMat))
                {
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(embedded), projectMat);
                }
            }

            importer.SaveAndReimport();
        }

        private static GameObject CreateOrUpdatePrefab(string fbxPath, string prefabPath, string rootName)
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbx == null)
            {
                Debug.LogError($"[TimekeeperSetup] Could not load FBX: {fbxPath}");
                return null;
            }

            // Ensure material slots on instantiated hierarchy match Assets/Materials/*.mat directly
            GameObject tempRoot = new GameObject(rootName);
            GameObject modelInst = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            modelInst.transform.SetParent(tempRoot.transform, false);
            modelInst.transform.localPosition = Vector3.zero;
            modelInst.transform.localRotation = Quaternion.identity;
            modelInst.transform.localScale = Vector3.one;

            ApplyProjectMaterialsToHierarchy(modelInst);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(tempRoot, prefabPath);
            Object.DestroyImmediate(tempRoot);
            return saved;
        }

        private static void ApplyProjectMaterialsToHierarchy(GameObject root)
        {
            string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/Materials" });
            var matByName = new Dictionary<string, Material>();
            foreach (string guid in matGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat != null && !matByName.ContainsKey(mat.name))
                    matByName[mat.name] = mat;
            }

            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string clean = mats[i].name.Replace(" (Instance)", "");
                    if (matByName.TryGetValue(clean, out Material projectMat))
                    {
                        mats[i] = projectMat;
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        [MenuItem("RallyMonarch/Sync Chronos Orb Model & Assets")]
        public static void SyncChronosOrbOnly()
        {
            RemapFbxMaterials(BallFbxPath);
            AssetDatabase.Refresh();
            GameObject ballPrefab = CreateOrUpdatePrefab(BallFbxPath, BallPrefabPath, "PF_Ball_ChronosOrb");
            CreateOrUpdateBallAsset(ballPrefab);

            TimekeeperArenaController tkArena = Object.FindAnyObjectByType<TimekeeperArenaController>();
            if (tkArena != null)
            {
                tkArena.fastZoneDelta = 0.75f;
                tkArena.slowZoneDelta = -0.25f;
                EditorUtility.SetDirty(tkArena);
                EditorSceneManager.MarkSceneDirty(tkArena.gameObject.scene);
                EditorSceneManager.SaveScene(tkArena.gameObject.scene);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[RallyMonarch] Chronos Orb FBX remapped, PF_Ball_ChronosOrb.prefab built, zones synced (+0.50x/-0.25x), and Ball_Timekeeper.asset updated!");
        }

        private static BallTypeData CreateOrUpdateBallAsset(GameObject ballPrefab)
        {
            BallTypeData asset = AssetDatabase.LoadAssetAtPath<BallTypeData>(BallAssetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<BallTypeData>();
                AssetDatabase.CreateAsset(asset, BallAssetPath);
            }

            asset.kind = BallKind.Timekeeper;
            asset.displayName = "Chronos Orb";
            asset.traitSummary = "Auto Forward / Back-Redirect Snap (4-5s)";
            asset.speedMultiplier = 1.0f;
            asset.maxSpeedMultiplier = 1.0f;
            asset.damageMultiplier = 1.0f;
            asset.gravityScale = 1.0f;
            asset.visualScale = 1.18f;
            asset.baseMinSpeed = 8.5f;
            asset.baseMaxSpeed = 26.0f;
            asset.minBounceVerticalVelocity = 4.25f;
            asset.maxBounceVerticalVelocity = 5.75f;
            asset.rallyDamagePerHit = 2.0f;
            asset.maxRallyDamageBonus = 12f;
            asset.perfectDamageMultiplier = 1.40f;
            asset.isTimelineSnapBall = true;
            asset.timelineGhostCount = 10;
            asset.snapCooldownMin = 4.0f;
            asset.snapCooldownMax = 5.0f;
            asset.customModelPrefab = ballPrefab;
            asset.colorHex = "#EAE2CE";
            asset.emissiveIntensity = 0.35f;

            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static PaddleData CreateOrUpdatePaddleAsset(GameObject paddlePrefab)
        {
            PaddleData asset = AssetDatabase.LoadAssetAtPath<PaddleData>(PaddleAssetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<PaddleData>();
                AssetDatabase.CreateAsset(asset, PaddleAssetPath);
            }

            asset.kind = PaddleKind.Timekeeper;
            asset.displayName = "The Timekeeper";
            asset.hasAbility = true;
            asset.abilityName = "Chrono Moveset";
            asset.abilityDescription = "Horological Kit: Time Stop (freeze boss) and Time Rewind (redirect angle).";
            asset.usesThreeMoveKit = true;
            asset.slot1Name = "Time Stop";
            asset.slot1Cooldown = 8.0f;
            asset.slot2Name = "Time Rewind";
            asset.slot2Cooldown = 7.0f;
            asset.slot3Name = "";
            asset.slot3Cooldown = 6.5f;
            asset.perfectHitCooldownRefund = 1.25f;
            asset.abilityDuration = 1.65f;
            asset.abilityTimeScale = 0.34f;
            asset.damageBonus = 5f;
            asset.hitRadiusBonus = 0.08f;
            asset.returnSpeedBonus = 0.8f;
            asset.modelPrefab = paddlePrefab;
            asset.accentHex = "#F2B830";

            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static BossData CreateOrUpdateBossAsset(BallTypeData timeBall, PaddleData timePaddle, GameObject bossPrefab)
        {
            BossData asset = AssetDatabase.LoadAssetAtPath<BossData>(BossAssetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<BossData>();
                AssetDatabase.CreateAsset(asset, BossAssetPath);
            }

            asset.bossIndex = 0;
            asset.bossName = "THE TIMEKEEPER";
            asset.bossTitle = "Sovereign of the Fractured Hour";
            asset.tableTwistLabel = "4 TIME ZONES (+0.75x / -0.25x) · STOP & REWIND";
            // Tuned cleanly for 6-20 shot rally exchanges (~2-2.5 min fight), 16-17 scoring hits & 5-6 hits player survival!
            asset.maxHp = 450f;
            asset.moveSpeed = 8.35f;
            asset.phaseTwoMoveSpeedBonus = 0.65f;
            asset.reactionLag = 0.05f;
            asset.trackingError = 0.08f;
            asset.maxTrackX = 2.45f; // Full sideline coverage — ZERO side blind spots!
            asset.returnSpeedBase = 11.6f;
            asset.returnDamage = 18f; // 5 hits = 90 DMG, 6th hit = 108 DMG lethal against 100 Player HP!
            asset.bossPaddleHitRadius = 0.56f;
            asset.bossPerfectGuardSlowMultiplier = 0.78f;
            asset.bossPerfectTrackingPenalty = 0.14f;

            // Fixed base speed (no silent rally escalation!)
            asset.enableRallySpeedRamp = false;
            asset.rallySpeedStep = 0f;
            asset.rallySpeedMaxBonus = 0f;

            // Timekeeper archetype flags
            asset.isTimekeeperBoss = true;
            asset.bossTimeStopScale = 0.36f;
            asset.timekeeperMoveCooldownP1 = 2.6f;
            asset.timekeeperMoveCooldownP1Min = 2.2f;
            asset.timekeeperMoveCooldownP1Max = 4.6f;
            asset.timekeeperMoveCooldownP2 = 1.73f;

            asset.signatureBall = timeBall;
            asset.bossPaddle = timePaddle;
            asset.rewardPaddle = timePaddle;
            asset.bossModelPrefab = bossPrefab;
            asset.accentHex = "#E5A93B";

            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static void WireMainArenaScene(BossData timeBoss, GameObject arenaPrefab, GameObject tablePrefab)
        {
            Scene activeScene = SceneManager.GetActiveScene();
            bool openedTemp = false;
            if (activeScene.path != MainScenePath)
            {
                activeScene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
                openedTemp = true;
            }

            GameManager gm = Object.FindAnyObjectByType<GameManager>();
            if (gm != null)
            {
                // Assign Boss 1: The Timekeeper strictly
                gm.bossRoster = new[] { timeBoss };

                BallTypeData stdBall = AssetDatabase.LoadAssetAtPath<BallTypeData>(StandardBallPath);
                if (stdBall != null) gm.starterBall = stdBall;

                // Ensure TimekeeperScreenEffects sits on Systems
                if (gm.GetComponent<TimekeeperScreenEffects>() == null)
                    gm.gameObject.AddComponent<TimekeeperScreenEffects>();

                // Ensure dedicated Timekeeper Observatory Arena & Clockwork Table exist cleanly in scene
                GameObject obsGo = GameObject.Find("TimekeeperObservatory");
                if (obsGo != null) Object.DestroyImmediate(obsGo);
                if (arenaPrefab != null)
                {
                    obsGo = (GameObject)PrefabUtility.InstantiatePrefab(arenaPrefab);
                    obsGo.name = "TimekeeperObservatory";
                    obsGo.transform.position = Vector3.zero;
                    obsGo.transform.rotation = Quaternion.identity;
                    obsGo.transform.localScale = Vector3.one;
                }

                GameObject tblGo = GameObject.Find("TimekeeperTable");
                if (tblGo != null) Object.DestroyImmediate(tblGo);
                if (tablePrefab != null)
                {
                    tblGo = (GameObject)PrefabUtility.InstantiatePrefab(tablePrefab);
                    tblGo.name = "TimekeeperTable";
                    tblGo.transform.position = Vector3.zero;
                    tblGo.transform.rotation = Quaternion.identity;
                    tblGo.transform.localScale = Vector3.one;
                }

                // Wire TimekeeperArenaController on Systems
                TimekeeperArenaController tkArena = gm.GetComponent<TimekeeperArenaController>();
                if (tkArena == null) tkArena = gm.gameObject.AddComponent<TimekeeperArenaController>();
                tkArena.fastZoneDelta = 0.75f;
                tkArena.slowZoneDelta = -0.25f;
                tkArena.phase1FlipInterval = 4.6f;
                tkArena.timekeeperArenaRoot = obsGo;
                tkArena.timekeeperTableRoot = tblGo;

                // Preview Timekeeper Arena immediately in Scene View!
                if (obsGo != null) obsGo.SetActive(true);
                if (tblGo != null) tblGo.SetActive(true);

                EditorUtility.SetDirty(gm);
                EditorUtility.SetDirty(tkArena);

                // Sync larger 4.10m x 6.50m court bounds, crisp non-exponential ball speed & regulated paddle feel
                if (gm.playerPaddle != null)
                {
                    gm.playerPaddle.paddlePlaneZ = -3.32f;
                    gm.playerPaddle.minX = -2.45f;
                    gm.playerPaddle.maxX = 2.45f;
                    gm.playerPaddle.minY = 0.92f;
                    gm.playerPaddle.maxY = 2.55f;
                    gm.playerPaddle.followSmooth = 22f;
                    gm.playerPaddle.swingDuration = 0.24f;
                    gm.playerPaddle.swingCooldown = 0.24f;
                    gm.playerPaddle.swingCooldownOnHit = 0.14f;
                    gm.playerPaddle.perfectWindow = 0.095f;
                    gm.playerPaddle.strikeRadiusXY = 0.60f;
                    gm.playerPaddle.passiveBlockRadiusXY = 0.46f;
                    gm.playerPaddle.baseReturnSpeed = 11.8f;
                    gm.playerPaddle.perfectReturnSpeed = 13.4f;
                    gm.playerPaddle.transform.position = new Vector3(0f, 1.42f, -3.32f);
                    EditorUtility.SetDirty(gm.playerPaddle);
                }

                if (gm.bossController != null)
                {
                    gm.bossController.bossStandZ = 4.05f;
                    gm.bossController.bossPaddleZ = 3.32f;
                    EditorUtility.SetDirty(gm.bossController);
                }

                if (gm.ball != null)
                {
                    gm.ball.baseGravity = 16.3f;
                    gm.ball.perfectSpeedMultiplier = 1.08f;
                    EditorUtility.SetDirty(gm.ball);
                }

                if (gm.arena != null && gm.arena.gameplayCamera != null)
                {
                    gm.arena.gameplayCamera.transform.position = new Vector3(0.0f, 3.15f, -6.55f);
                    EditorUtility.SetDirty(gm.arena.gameplayCamera.transform);
                }
            }

            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            if (openedTemp) AssetDatabase.Refresh();
        }
    }
}
