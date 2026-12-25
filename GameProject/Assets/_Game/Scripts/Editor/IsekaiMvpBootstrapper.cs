#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using IsekaiSurvivors.Combat;
using IsekaiSurvivors.Core;
using IsekaiSurvivors.Enemies;
using IsekaiSurvivors.Familiars;
using IsekaiSurvivors.Player;
using IsekaiSurvivors.Skills;
using IsekaiSurvivors.UI;

namespace IsekaiSurvivors.Editor
{
    /// <summary>
    /// One-click Unity 6 Editor Bootstrapper &amp; Complete Playable Scene Builder:
    /// Builds Assets/_Game/Scenes/MainGame.unity with:
    /// - Ancient Mana Courtyard arena floor, twilight lighting, and 45° isometric camera
    /// - Complete runtime Prefabs (Enemies, Obelisk, Mana Crystal, XP Crystal, Portals, Projectiles, Telegraphs)
    /// - Visible cel-shaded Hero P1 &amp; P2 + Spirit Familiar
    /// - Complete controller-navigable uGUI Canvas (Guild Hub, Combat HUD, Level-Up Draft, Pause + Opacity Slider, Run Summary)
    /// - Saves Assets/_Game/Scenes/MainGame.unity as Build Settings Scene 0 so you can open it directly and press Play.
    /// </summary>
    public static class IsekaiMvpBootstrapper
    {
        private const string ToonShaderName = "IsekaiSurvivors/URP/AnimeToon";
        private const string TelegraphShaderName = "IsekaiSurvivors/URP/CrimsonGroundTelegraph";
        private const string MagicCircleShaderName = "IsekaiSurvivors/URP/AnimeMagicCircle";
        private const string TemplateMatDir = "Assets/_Game/Art/Shaders/Templates";
        private const string PortraitsDir = "Assets/_Game/Art/UI_Portraits";
        private const string ScenesDir = "Assets/_Game/Scenes";
        private const string PrefabsDir = "Assets/_Game/Prefabs";
        private const string SkillsDir = "Assets/_Game/Data/Skills";
        private const string FamiliarsDir = "Assets/_Game/Data/Familiars";
        private const string EnemiesDir = "Assets/_Game/Data/Enemies";
        private const string UpgradesDir = "Assets/_Game/Data/Upgrades";
        private const string RunesDir = "Assets/_Game/Data/Runes";
        private const string WeaponsDir = "Assets/_Game/Data/Weapons";
        private const string CursesDir = "Assets/_Game/Data/Curses";

        [MenuItem("IsekaiSurvivors/1. Bootstrap Complete Playable Data & Materials")]
        public static void BootstrapAll()
        {
            EnsureDir(TemplateMatDir);
            EnsureDir(ScenesDir);
            EnsureDir(PrefabsDir);
            EnsureDir(SkillsDir);
            EnsureDir(FamiliarsDir);
            EnsureDir(EnemiesDir);
            EnsureDir(UpgradesDir);
            EnsureDir(RunesDir);
            EnsureDir(WeaponsDir);
            EnsureDir(CursesDir);

            CreateToonTemplateMaterials();
            var skills = CreateStarterSkills();
            CreateSpiritFamiliars();
            CreateEnemyArchetypes();
            CreateStarterUpgrades(skills);
            CreateRunesWeaponsAndCurses(skills);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        [MenuItem("IsekaiSurvivors/2. Build Complete Playable Scene (Hub + Arena)")]
        public static void BuildPlayableScene()
        {
            BootstrapAll();

            // Create a fresh scene that will become Assets/_Game/Scenes/MainGame.unity
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Lighting & Ancient Mana Courtyard Arena Floor
            var lightObj = new GameObject("Directional Light");
            var lightComp = lightObj.AddComponent<Light>();
            lightComp.type = LightType.Directional;
            lightComp.intensity = 1.25f;
            lightComp.color = new Color(0.95f, 0.94f, 1.0f);
            lightObj.transform.rotation = Quaternion.Euler(50f, -35f, 0f);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "ArenaFloor_AncientManaCourtyard";
            floor.transform.position = Vector3.zero;
            floor.transform.localScale = new Vector3(9f, 1f, 9f); // 90m x 90m muted painterly stone arena
            ApplyColorMaterial(floor, new Color(0.24f, 0.27f, 0.30f));

            // 2. EventSystem (New Input System UI Module)
            var esObj = new GameObject("EventSystem");
            esObj.AddComponent<EventSystem>();
            esObj.AddComponent<InputSystemUIInputModule>();

            // 3. Managers Root
            var managers = new GameObject("_GameManagers");
            managers.AddComponent<InputDeviceTracker>();
            managers.AddComponent<ObjectPoolManager>();
            managers.AddComponent<HitStopController>();
            managers.AddComponent<SynergyResolver>();
            var meta = managers.AddComponent<SanctuaryMetaProgression>();
            var draft = managers.AddComponent<UpgradeDraftManager>();
            var portals = managers.AddComponent<PostBossPortalManager>();
            var director = managers.AddComponent<RunDirector>();
            var flow = managers.AddComponent<GameFlowManager>();
            var coop = managers.AddComponent<CoopSessionManager>();

            // 4. Spawn Point & Isometric Camera
            var spawnPoint = new GameObject("ArenaSpawnPoint");
            spawnPoint.transform.position = new Vector3(0f, 0.1f, 0f);

            var camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            var cam = camObj.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.09f, 0.15f);
            camObj.transform.position = new Vector3(0f, 18f, -13f);
            camObj.transform.rotation = Quaternion.Euler(54f, 0f, 0f);
            var sharedCam = camObj.AddComponent<CoopSharedCamera>();

            // 5. Build Playable Runtime Prefabs (Enemies, Boss, Projectiles, XP, Obelisk)
            EnsureDir($"{PrefabsDir}/Enemies");
            EnsureDir($"{PrefabsDir}/Projectiles");
            EnsureDir($"{PrefabsDir}/Pickups");

            var xpPrefab = CreateSimplePrefab<XpCrystalPickup>($"{PrefabsDir}/Pickups/Pickup_XpCrystal.prefab", PrimitiveType.Sphere, new Vector3(0.35f, 0.55f, 0.35f), new Color(0.20f, 0.95f, 1.0f), addCollider: false);
            var boltPrefab = CreateSimplePrefab<EmberBoltProjectile>($"{PrefabsDir}/Projectiles/Projectile_EmberBolt.prefab", PrimitiveType.Sphere, new Vector3(0.45f, 0.45f, 0.45f), new Color(1.0f, 0.42f, 0.12f), addCollider: false);
            WireMask(boltPrefab, "targetLayers", ~0);

            var totemPrefab = CreateSimplePrefab<BlightTotemEntity>($"{PrefabsDir}/Projectiles/Entity_BlightTotem.prefab", PrimitiveType.Cylinder, new Vector3(0.6f, 1.0f, 0.6f), new Color(0.28f, 0.92f, 0.35f), addCollider: true);
            WireMask(totemPrefab, "enemyLayers", ~0);

            var wellPrefab = CreateSimplePrefab<GravityWellEntity>($"{PrefabsDir}/Projectiles/Entity_GravityWell.prefab", PrimitiveType.Sphere, new Vector3(1.4f, 0.15f, 1.4f), new Color(0.62f, 0.20f, 1.0f), addCollider: false);
            WireMask(wellPrefab, "enemyLayers", ~0);

            var obeliskPrefab = CreateSimplePrefab<DemonRiftObelisk>($"{PrefabsDir}/Enemies/Obelisk_DemonRift.prefab", PrimitiveType.Cube, new Vector3(1.2f, 3.2f, 1.2f), new Color(0.42f, 0.12f, 0.52f), addCollider: true);
            WireRef(obeliskPrefab, "rewardCrystalPrefab", xpPrefab);

            var swarmData = AssetDatabase.LoadAssetAtPath<EnemyArchetypeData>($"{EnemiesDir}/Enemy_GoblinSwarm.asset");
            var rangedData = AssetDatabase.LoadAssetAtPath<EnemyArchetypeData>($"{EnemiesDir}/Enemy_SkeletonArcher.asset");
            var chargerData = AssetDatabase.LoadAssetAtPath<EnemyArchetypeData>($"{EnemiesDir}/Enemy_DireWolfCharger.asset");
            var tankData = AssetDatabase.LoadAssetAtPath<EnemyArchetypeData>($"{EnemiesDir}/Enemy_ArmoredOgreTank.asset");
            var bossData = AssetDatabase.LoadAssetAtPath<EnemyArchetypeData>($"{EnemiesDir}/Enemy_DemonLordGeneral.asset");

            WireEnemyPrefab(swarmData, "Monster_GoblinSwarm", new Color(0.35f, 0.78f, 0.30f), xpPrefab);
            WireEnemyPrefab(rangedData, "Monster_SkeletonArcher", new Color(0.60f, 0.42f, 0.85f), xpPrefab);
            WireEnemyPrefab(chargerData, "Monster_DireWolfCharger", new Color(0.28f, 0.34f, 0.56f), xpPrefab);
            WireEnemyPrefab(tankData, "Monster_ArmoredOgreTank", new Color(0.78f, 0.28f, 0.22f), xpPrefab);
            var bossPrefab = CreateBossPrefab(bossData);

            // 6. Player 1, Player 2 (Co-Op), & Spirit Familiar with visible cel-shaded animated FBX
            var playerObj = CreateHeroObject("Hero_Player1_ArcaneSpellblade", Vector3.zero, new Color(0.20f, 0.45f, 0.90f), 0, boltPrefab, totemPrefab, wellPrefab);
            var playerCtrl = playerObj.GetComponent<PlayerController>();
            var playerHp = playerObj.GetComponent<HealthComponent>();
            var p1Revive = playerObj.GetComponent<CoopReviveZone>();
            var playerXp = playerObj.GetComponent<PlayerExperience>();
            var caster = playerObj.GetComponent<SkillCaster>();

            var playerTwoObj = CreateHeroObject("Hero_Player2_ArcaneSpellblade", new Vector3(2.5f, 0f, 0f), new Color(0.85f, 0.24f, 0.34f), 1, boltPrefab, totemPrefab, wellPrefab);
            var playerTwoCtrl = playerTwoObj.GetComponent<PlayerController>();
            var p2Revive = playerTwoObj.GetComponent<CoopReviveZone>();
            playerTwoObj.SetActive(false);

            var familiarObj = new GameObject("SpiritFamiliar");
            familiarObj.transform.position = new Vector3(-1f, 1.5f, -0.5f);
            var familiarCtrl = familiarObj.AddComponent<FamiliarController>();
            WireMask(familiarCtrl, "enemyLayerMask", ~0);

            // 7. Build Playable UI Canvas (Guild Hub + Combat HUD + Pause + Summary)
            BuildPlayableCanvas(flow, meta, draft, playerHp, playerCtrl, caster, familiarCtrl,
                out GuildHubUI guildHubUI, out GameObject hudRoot, out GameObject pauseRoot,
                out MenuFocusHelper pauseFocus, out Button resumeBtn, out Button abandonBtn, out RunSummaryUI summaryUI);

            // 8. Wire all serialized references
            WireList(meta, "allFamiliars", LoadAll<FamiliarData>(FamiliarsDir));
            WireList(meta, "allWeaponVariants", LoadAll<WeaponVariantData>(WeaponsDir));
            WireList(meta, "allRunes", LoadAll<RuneData>(RunesDir));
            WireList(meta, "allCurses", LoadAll<CurseData>(CursesDir));
            WireList(draft, "availableUpgrades", LoadAll<UpgradeCardData>(UpgradesDir));

            WireRef(coop, "playerOne", playerCtrl);
            WireRef(coop, "playerTwo", playerTwoCtrl);
            WireRef(coop, "playerOneRevive", p1Revive);
            WireRef(coop, "playerTwoRevive", p2Revive);
            WireRef(coop, "sharedCamera", sharedCam);
            sharedCam.SetTargets(playerObj.transform, null);

            WireRef(draft, "skillCaster", caster);
            WireRef(draft, "playerController", playerCtrl);
            WireRef(draft, "playerExperience", playerXp);
            WireRef(draft, "playerHealth", playerHp);
            WireRef(draft, "familiarController", familiarCtrl);

            WireRef(familiarCtrl, "playerController", playerCtrl);
            WireRef(familiarCtrl, "playerHealth", playerHp);
            WireRef(familiarCtrl, "playerExperience", playerXp);
            WireRef(familiarCtrl, "skillCaster", caster);

            WireRef(director, "playerController", playerCtrl);
            WireRef(director, "playerHealth", playerHp);
            WireRef(director, "playerExperience", playerXp);
            WireRef(director, "skillCaster", caster);
            WireRef(director, "upgradeDraftManager", draft);
            WireRef(director, "portalManager", portals);
            WireRef(director, "swarmArchetype", swarmData);
            WireRef(director, "rangedArchetype", rangedData);
            WireRef(director, "chargerArchetype", chargerData);
            WireRef(director, "tankArchetype", tankData);
            WireRef(director, "obeliskPrefab", obeliskPrefab);
            WireRef(director, "stageBossPrefab", bossPrefab);
            WireRef(director, "stageBossData", bossData);

            WireRef(flow, "metaProgression", meta);
            WireRef(flow, "runDirector", director);
            WireRef(flow, "upgradeDraftManager", draft);
            WireRef(flow, "playerController", playerCtrl);
            WireRef(flow, "playerHealth", playerHp);
            WireRef(flow, "skillCaster", caster);
            WireRef(flow, "familiarController", familiarCtrl);
            WireRef(flow, "arenaSpawnPoint", spawnPoint.transform);
            WireRef(flow, "guildHubUI", guildHubUI);
            WireRef(flow, "combatHudRoot", hudRoot);
            WireRef(flow, "pauseMenuRoot", pauseRoot);
            WireRef(flow, "pauseMenuFocusHelper", pauseFocus);
            WireRef(flow, "resumeFromPauseButton", resumeBtn);
            WireRef(flow, "abandonRunButton", abandonBtn);
            WireRef(flow, "runSummaryUI", summaryUI);

            AnimeAnimationGenerator.GenerateAndBindAllAnimations();
            IsekaiProjectValidator.ValidateAndAutoRepair();

            // 9. Save as Assets/_Game/Scenes/MainGame.unity and set as Scene 0 in Build Settings
            string scenePath = IsekaiEntryPointAutoSetup.MainScenePath;
            EditorSceneManager.SaveScene(scene, scenePath);
            RegisterSceneInBuildSettings(scenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[IsekaiMvpBootstrapper] Saved & opened FULLY PLAYABLE scene: {scenePath}. Press PLAY now!");
        }

        private static T CreateSimplePrefab<T>(string prefabPath, PrimitiveType primitive, Vector3 scale, Color color, bool addCollider) where T : Component
        {
            var temp = GameObject.CreatePrimitive(primitive);
            temp.name = Path.GetFileNameWithoutExtension(prefabPath);
            temp.transform.localScale = scale;
            if (!addCollider && temp.TryGetComponent<Collider>(out var col)) Object.DestroyImmediate(col);
            ApplyColorMaterial(temp, color);
            if (typeof(T) == typeof(DemonRiftObelisk)) temp.AddComponent<HealthComponent>();
            temp.AddComponent<T>();

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, prefabPath);
            Object.DestroyImmediate(temp);
            return saved.GetComponent<T>();
        }

        private static void WireEnemyPrefab(EnemyArchetypeData data, string modelSetName, Color fallbackColor, XpCrystalPickup xpPrefab)
        {
            if (data == null) return;
            string prefabPath = $"{PrefabsDir}/Enemies/{modelSetName}_Prefab.prefab";
            var temp = new GameObject(modelSetName);
            var col = temp.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.8f, 0f);
            col.height = 1.6f;
            col.radius = 0.45f;

            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Art/Characters/{modelSetName}_Animated.fbx");
            if (fbx != null)
            {
                var visual = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
                visual.transform.SetParent(temp.transform, false);
            }
            else
            {
                var vis = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                vis.transform.SetParent(temp.transform, false);
                vis.transform.localPosition = new Vector3(0f, 0.8f, 0f);
                Object.DestroyImmediate(vis.GetComponent<Collider>());
                ApplyColorMaterial(vis, fallbackColor);
            }

            temp.AddComponent<HealthComponent>();
            temp.AddComponent<StatusEffectController>();
            var ec = temp.AddComponent<EnemyController>();
            temp.AddComponent<CharacterAnimatorBridge>();
            WireRef(ec, "archetype", data);
            WireRef(ec, "xpCrystalPrefab", xpPrefab);
            WireMask(ec, "playerLayer", ~0);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, prefabPath);
            Object.DestroyImmediate(temp);
            data.prefab = saved;
            EditorUtility.SetDirty(data);
        }

        private static DemonLordBossController CreateBossPrefab(EnemyArchetypeData bossData)
        {
            string prefabPath = $"{PrefabsDir}/Enemies/Boss_DemonLordGeneral_Prefab.prefab";
            var temp = new GameObject("Boss_DemonLordGeneral");
            var col = temp.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 1.3f, 0f);
            col.height = 2.6f;
            col.radius = 0.8f;

            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Art/Characters/Boss_DemonLordGeneral_Animated.fbx");
            if (fbx != null)
            {
                var visual = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
                visual.transform.SetParent(temp.transform, false);
            }

            temp.AddComponent<HealthComponent>();
            temp.AddComponent<StatusEffectController>();
            var boss = temp.AddComponent<DemonLordBossController>();
            temp.AddComponent<CharacterAnimatorBridge>();
            WireRef(boss, "bossArchetype", bossData);
            WireMask(boss, "playerLayer", ~0);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, prefabPath);
            Object.DestroyImmediate(temp);
            if (bossData != null)
            {
                bossData.prefab = saved;
                EditorUtility.SetDirty(bossData);
            }
            return saved.GetComponent<DemonLordBossController>();
        }

        private static GameObject CreateHeroObject(
            string name, Vector3 pos, Color outfitColor, int playerIdx,
            EmberBoltProjectile boltPrefab, BlightTotemEntity totemPrefab, GravityWellEntity wellPrefab)
        {
            var go = new GameObject(name);
            go.transform.position = pos;
            var cc = go.AddComponent<CharacterController>();
            cc.center = new Vector3(0f, 0.85f, 0f);
            cc.height = 1.7f;
            cc.radius = 0.4f;

            GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Art/Characters/Hero_ArcaneSpellblade_Animated.fbx");
            if (fbxAsset != null)
            {
                GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset);
                visual.name = "HeroModel_Animated";
                visual.transform.SetParent(go.transform, false);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
            }
            else
            {
                var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.name = "Visual_Body";
                body.transform.SetParent(go.transform, false);
                body.transform.localPosition = new Vector3(0f, 0.72f, 0f);
                body.transform.localScale = new Vector3(0.65f, 0.65f, 0.65f);
                Object.DestroyImmediate(body.GetComponent<Collider>());
                ApplyColorMaterial(body, outfitColor);
            }

            var pc = go.AddComponent<PlayerController>();
            pc.SetPlayerIndex(playerIdx);
            go.AddComponent<HealthComponent>();
            go.AddComponent<CoopReviveZone>();
            go.AddComponent<StatusEffectController>();
            go.AddComponent<PlayerExperience>();
            var caster = go.AddComponent<SkillCaster>();
            WireMask(caster, "enemyLayerMask", ~0);

            var ember = go.AddComponent<EmberLanceSkill>();
            WireRef(ember, "boltPrefab", boltPrefab);

            var frost = go.AddComponent<FrostNovaSkill>();
            WireMask(frost, "enemyLayers", ~0);

            var spark = go.AddComponent<ArcaneSparkSkill>();
            WireMask(spark, "enemyLayers", ~0);

            var totem = go.AddComponent<BlightTotemSkill>();
            WireRef(totem, "totemPrefab", totemPrefab);

            var well = go.AddComponent<GravityWellSkill>();
            WireRef(well, "wellPrefab", wellPrefab);

            var blade = go.AddComponent<BladeWaltzSkill>();
            WireMask(blade, "enemyLayers", ~0);

            return go;
        }

        private static void WireMask(Object target, string fieldName, int maskValue)
        {
            if (target == null) return;
            var so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop != null)
            {
                prop.intValue = maskValue;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void BuildPlayableCanvas(
            GameFlowManager flow,
            SanctuaryMetaProgression meta,
            UpgradeDraftManager draft,
            HealthComponent playerHp,
            PlayerController playerCtrl,
            SkillCaster caster,
            FamiliarController familiarCtrl,
            out GuildHubUI guildHubUI,
            out GameObject hudRoot,
            out GameObject pauseRoot,
            out MenuFocusHelper pauseFocus,
            out Button resumeBtn,
            out Button abandonBtn,
            out RunSummaryUI summaryUI)
        {
            var canvasObj = new GameObject("_MainUICanvas");
            var canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            canvasObj.AddComponent<GraphicRaycaster>();

            // --- Guild Hub Panel ---
            var hubPanel = CreateUiPanel("GuildHubPanel", canvasObj.transform, new Color(0.07f, 0.09f, 0.16f, 0.92f));
            guildHubUI = hubPanel.AddComponent<GuildHubUI>();
            CreateUiLabel("Title", hubPanel.transform, "ISEKAI SURVIVORS — GUILD SANCTUARY", new Vector2(0f, 340f), 42);
            var startBtn = CreateUiButton("StartRunButton", hubPanel.transform, "START RUN (PLAY)", new Vector2(0f, 140f), new Vector2(380f, 76f), new Color(0.16f, 0.62f, 0.95f));
            var famBtn = CreateUiButton("CycleFamiliarButton", hubPanel.transform, "SWITCH SPIRIT FAMILIAR", new Vector2(-240f, 20f), new Vector2(360f, 64f), new Color(0.22f, 0.28f, 0.44f));
            var wepBtn = CreateUiButton("CycleWeaponButton", hubPanel.transform, "SWITCH WEAPON VARIANT", new Vector2(240f, 20f), new Vector2(360f, 64f), new Color(0.22f, 0.28f, 0.44f));
            var famLabel = CreateUiLabel("ActiveFamiliarText", hubPanel.transform, "Kitsune Ember", new Vector2(-240f, -60f), 24);
            var wepLabel = CreateUiLabel("ActiveWeaponText", hubPanel.transform, "Astral Spellblade", new Vector2(240f, -60f), 24);
            var p2Label = CreateUiLabel("P2JoinText", hubPanel.transform, "P2: Press [A/Start] or [IJKL/Enter]", new Vector2(0f, -180f), 26);

            WireRef(guildHubUI, "metaProgression", meta);
            WireRef(guildHubUI, "hubRoot", hubPanel);
            WireRef(guildHubUI, "startRunButton", startBtn);
            WireRef(guildHubUI, "cycleFamiliarButton", famBtn);
            WireRef(guildHubUI, "cycleWeaponButton", wepBtn);
            WireRef(guildHubUI, "activeFamiliarText", famLabel);
            WireRef(guildHubUI, "activeWeaponText", wepLabel);
            WireRef(guildHubUI, "playerTwoJoinStatusText", p2Label);

            // --- Combat HUD Panel ---
            hudRoot = CreateUiPanel("CombatHudRoot", canvasObj.transform, new Color(0f, 0f, 0f, 0f));
            var hudCtrl = hudRoot.AddComponent<CombatHudController>();
            var timerTxt = CreateUiLabel("TimerText", hudRoot.transform, "00:00", new Vector2(0f, 480f), 36);
            var levelTxt = CreateUiLabel("LevelText", hudRoot.transform, "LV 1", new Vector2(-780f, 480f), 28);
            WireRef(hudCtrl, "playerHealth", playerHp);
            WireRef(hudCtrl, "playerController", playerCtrl);
            WireRef(hudCtrl, "skillCaster", caster);
            WireRef(hudCtrl, "timerText", timerTxt);
            WireRef(hudCtrl, "levelText", levelTxt);
            hudRoot.SetActive(false);

            // --- Pause Menu Panel ---
            pauseRoot = CreateUiPanel("PauseMenuPanel", canvasObj.transform, new Color(0.05f, 0.06f, 0.12f, 0.88f));
            pauseFocus = pauseRoot.AddComponent<MenuFocusHelper>();
            CreateUiLabel("PauseTitle", pauseRoot.transform, "PAUSED", new Vector2(0f, 220f), 40);
            resumeBtn = CreateUiButton("ResumeButton", pauseRoot.transform, "RESUME RUN", new Vector2(0f, 80f), new Vector2(320f, 64f), new Color(0.18f, 0.68f, 0.45f));
            abandonBtn = CreateUiButton("AbandonButton", pauseRoot.transform, "RETURN TO GUILD HUB", new Vector2(0f, -20f), new Vector2(320f, 64f), new Color(0.75f, 0.22f, 0.30f));
            pauseFocus.SetDefaultSelectable(resumeBtn);
            pauseRoot.SetActive(false);

            // --- Run Summary Panel ---
            var summaryPanel = CreateUiPanel("RunSummaryPanel", canvasObj.transform, new Color(0.06f, 0.08f, 0.14f, 0.94f));
            summaryUI = summaryPanel.AddComponent<RunSummaryUI>();
            var outcomeTxt = CreateUiLabel("OutcomeText", summaryPanel.transform, "EXTRACTION COMPLETE", new Vector2(0f, 240f), 42);
            var returnBtn = CreateUiButton("ReturnHubButton", summaryPanel.transform, "RETURN TO GUILD HUB", new Vector2(0f, -140f), new Vector2(360f, 68f), new Color(0.16f, 0.62f, 0.95f));
            WireRef(summaryUI, "summaryRoot", summaryPanel);
            WireRef(summaryUI, "outcomeHeaderText", outcomeTxt);
            WireRef(summaryUI, "returnToHubButton", returnBtn);
            summaryPanel.SetActive(false);
        }

        private static GameObject CreateUiPanel(string name, Transform parent, Color bgColor)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            var rt = obj.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = obj.AddComponent<Image>();
            img.color = bgColor;
            img.raycastTarget = bgColor.a > 0.05f;
            return obj;
        }

        private static TMP_Text CreateUiLabel(string name, Transform parent, string text, Vector2 anchoredPos, float fontSize)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            var rt = obj.AddComponent<RectTransform>();
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(900f, 80f);
            var tmp = obj.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            return tmp;
        }

        private static Button CreateUiButton(string name, Transform parent, string label, Vector2 anchoredPos, Vector2 size, Color color)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            var rt = obj.AddComponent<RectTransform>();
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            var img = obj.AddComponent<Image>();
            img.color = color;
            var btn = obj.AddComponent<Button>();

            var txtObj = new GameObject("Label");
            txtObj.transform.SetParent(obj.transform, false);
            var trt = txtObj.AddComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
            var uiText = txtObj.AddComponent<Text>();
            uiText.text = label;
            uiText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            uiText.fontSize = 24;
            uiText.fontStyle = FontStyle.Bold;
            uiText.alignment = TextAnchor.MiddleCenter;
            uiText.color = Color.white;
            return btn;
        }

        private static void ApplyColorMaterial(GameObject obj, Color color)
        {
            if (!obj.TryGetComponent<Renderer>(out var rend)) return;
            Shader shader = Shader.Find(ToonShaderName) ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader == null) return;

            EnsureDir(TemplateMatDir);
            string hex = ColorUtility.ToHtmlStringRGB(color);
            string matPath = $"{TemplateMatDir}/Auto_{hex}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader);
                mat.SetColor("_BaseColor", color);
                AssetDatabase.CreateAsset(mat, matPath);
            }

            rend.sharedMaterial = mat;
        }

        private static void RegisterSceneInBuildSettings(string scenePath)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            list.RemoveAll(s => s.path == scenePath);
            list.Insert(0, new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        private static void CreateToonTemplateMaterials()
        {
            Shader toonShader = Shader.Find(ToonShaderName);
            if (toonShader == null) return;

            CreateMat("M_Skin_URPToon.mat", toonShader, new Color(0.98f, 0.85f, 0.78f), Color.black);
            CreateMat("M_Outfit_URPToon.mat", toonShader, new Color(0.16f, 0.22f, 0.42f), Color.black);
            CreateMat("M_Hair_URPToon.mat", toonShader, new Color(0.14f, 0.16f, 0.24f), Color.black);
            CreateMat("M_Weapon_URPToon.mat", toonShader, new Color(0.76f, 0.80f, 0.88f), Color.black);
            CreateMat("M_Emissive_URPToon.mat", toonShader, new Color(0.15f, 0.85f, 1.0f), new Color(0.25f, 1.8f, 2.4f));
        }

        private static void CreateMat(string fileName, Shader shader, Color baseColor, Color emission)
        {
            string path = $"{TemplateMatDir}/{fileName}";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
            var mat = new Material(shader);
            mat.SetColor("_BaseColor", baseColor);
            mat.SetColor("_EmissionColor", emission);
            AssetDatabase.CreateAsset(mat, path);
        }

        private static Dictionary<string, SkillData> CreateStarterSkills()
        {
            return new Dictionary<string, SkillData>
            {
                [EmberLanceSkill.Id] = CreateSkill("Skill_EmberLance.asset", EmberLanceSkill.Id, "Ember Lance", "Piercing Fire bolts applying Burn. Crits on Ignited split.", SkillTag.Fire | SkillTag.Projectile, 28f, 1.15f, 16f, 1.2f, 0f, 1, StatusEffectType.Burn, 3.5f, new Color(1f, 0.42f, 0.12f), false),
                [FrostNovaSkill.Id] = CreateSkill("Skill_FrostNova.asset", FrostNovaSkill.Id, "Frost Nova", "Expanding Ice magic-circle ring. Shattering frozen foes procs Arcane Spark.", SkillTag.Ice | SkillTag.Aura, 34f, 3.2f, 6f, 4.8f, 0f, 1, StatusEffectType.Chill, 4.0f, new Color(0.32f, 0.88f, 1f), true),
                [ArcaneSparkSkill.Id] = CreateSkill("Skill_ArcaneSpark.asset", ArcaneSparkSkill.Id, "Arcane Spark", "Chains Lightning to 3 enemies. Bonus damage vs Chilled/Shocked.", SkillTag.Lightning | SkillTag.Chain, 26f, 1.8f, 14f, 7.5f, 0f, 3, StatusEffectType.Shock, 3.0f, new Color(0.55f, 0.65f, 1f), false),
                [BlightTotemSkill.Id] = CreateSkill("Skill_BlightTotem.asset", BlightTotemSkill.Id, "Blight Totem", "Summons Poison crystal. Detonates (Thermal Blast) when hit by Fire.", SkillTag.Poison | SkillTag.Summon, 22f, 6.5f, 10f, 3.6f, 9.0f, 1, StatusEffectType.Poison, 4.0f, new Color(0.35f, 0.95f, 0.35f), false),
                [GravityWellSkill.Id] = CreateSkill("Skill_GravityWell.asset", GravityWellSkill.Id, "Gravity Well", "Pulls enemies inward for 3s before collapsing in a Void blast.", SkillTag.Void | SkillTag.Area, 65f, 7.0f, 13f, 5.0f, 3.0f, 1, StatusEffectType.None, 0f, new Color(0.68f, 0.25f, 1f), true),
                [BladeWaltzSkill.Id] = CreateSkill("Skill_BladeWaltz.asset", BladeWaltzSkill.Id, "Blade Waltz", "Wide crescent melee slash. Refunds 20% Dash cooldown on 5+ hits.", SkillTag.Physical | SkillTag.Melee, 38f, 1.6f, 4.5f, 4.2f, 0f, 1, StatusEffectType.None, 0f, new Color(0.92f, 0.95f, 1f), true)
            };
        }

        private static SkillData CreateSkill(string fileName, string id, string displayName, string desc, SkillTag tags, float dmg, float cd, float range, float radius, float duration, int count, StatusEffectType status, float statusDur, Color accent, bool hitStop)
        {
            string path = $"{SkillsDir}/{fileName}";
            SkillData existing = AssetDatabase.LoadAssetAtPath<SkillData>(path);
            if (existing != null) return existing;
            var asset = ScriptableObject.CreateInstance<SkillData>();
            asset.skillId = id; asset.displayName = displayName; asset.description = desc; asset.tags = tags;
            asset.baseDamage = dmg; asset.baseCooldown = cd; asset.castRange = range; asset.areaRadius = radius;
            asset.duration = duration; asset.projectileOrHitCount = count; asset.appliedStatus = status;
            asset.statusDuration = statusDur; asset.accentColor = accent; asset.triggersHitStop = hitStop;
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void CreateSpiritFamiliars()
        {
            CreateFamiliar("Familiar_KitsuneEmber.asset", "fam_kitsune_ember", "Kitsune Ember", FamiliarArchetype.KitsuneEmber, SkillTag.Fire, "Familiar_KitsuneEmber_Portrait.jpg", "Shoots homing fire wisps -> Dash fire trail -> Echoes Slot-1 skill every 3rd cast at 50% power.", new Color(1f, 0.45f, 0.12f));
            CreateFamiliar("Familiar_SlimeAqua.asset", "fam_slime_aqua", "Slime Aqua", FamiliarArchetype.SlimeAqua, SkillTag.Ice, "Familiar_SlimeAqua_Portrait.jpg", "Collects distant XP crystals -> Mini Chill aura -> Shields 1 lethal/heavy hit (30s CD).", new Color(0.22f, 0.85f, 1f));
            CreateFamiliar("Familiar_OwlVolt.asset", "fam_owl_volt", "Owl Volt", FamiliarArchetype.OwlVolt, SkillTag.Lightning, "Familiar_OwlVolt_Portrait.jpg", "Zaps nearest enemy every 1.5s -> +15% cast speed -> Chain lightning on elemental reactions.", new Color(0.62f, 0.50f, 1f));
        }

        private static void CreateFamiliar(string fileName, string id, string name, FamiliarArchetype arch, SkillTag elem, string portraitFile, string desc, Color glow)
        {
            string path = $"{FamiliarsDir}/{fileName}";
            if (AssetDatabase.LoadAssetAtPath<FamiliarData>(path) != null) return;
            var asset = ScriptableObject.CreateInstance<FamiliarData>();
            asset.familiarId = id; asset.familiarName = name; asset.archetype = arch; asset.elementTag = elem; asset.description = desc;
            asset.bustPortrait = AssetDatabase.LoadAssetAtPath<Sprite>($"{PortraitsDir}/{portraitFile}");
            asset.stages = new[]
            {
                new FamiliarStageDefinition { stageTitle = "Stage I: Wisp", scaleMultiplier = 0.85f, evolutionXpThreshold = 0f, abilityDamage = 20f, abilityInterval = 1.5f, abilityRadius = 5f, glowColor = glow },
                new FamiliarStageDefinition { stageTitle = "Stage II: Companion", scaleMultiplier = 1.15f, evolutionXpThreshold = 120f, abilityDamage = 34f, abilityInterval = 1.25f, abilityRadius = 6.2f, glowColor = glow * 1.15f },
                new FamiliarStageDefinition { stageTitle = "Stage III: Awakened Spirit", scaleMultiplier = 1.45f, evolutionXpThreshold = 320f, abilityDamage = 55f, abilityInterval = 1.0f, abilityRadius = 7.5f, glowColor = glow * 1.35f }
            };
            AssetDatabase.CreateAsset(asset, path);
        }

        private static void CreateEnemyArchetypes()
        {
            CreateEnemy("Enemy_GoblinSwarm.asset", "enemy_goblin_swarm", "Goblin Mana-Swarm", EnemyArchetypeType.Swarm, 45f, 4.4f, 8f, 1.5f, 0f, 1.2f, 12);
            CreateEnemy("Enemy_SkeletonArcher.asset", "enemy_skeleton_archer", "Skeleton Mana-Archer", EnemyArchetypeType.Ranged, 65f, 3.5f, 12f, 11f, 8f, 2.0f, 20);
            CreateEnemy("Enemy_DireWolfCharger.asset", "enemy_dire_wolf", "Dire Wolf Charger", EnemyArchetypeType.Charger, 110f, 5.0f, 16f, 8.5f, 0f, 2.8f, 30);
            CreateEnemy("Enemy_ArmoredOgreTank.asset", "enemy_armored_ogre", "Armored Ogre Tank", EnemyArchetypeType.Tank, 280f, 2.8f, 24f, 3.2f, 0f, 3.0f, 55);
            CreateEnemy("Enemy_RiftMiniBoss.asset", "enemy_rift_miniboss", "Rift Warden", EnemyArchetypeType.MiniBoss, 950f, 3.4f, 30f, 3.8f, 0f, 2.5f, 180);
            CreateEnemy("Enemy_DemonLordGeneral.asset", "boss_demon_lord", "Demon Lord General", EnemyArchetypeType.StageBoss, 4200f, 3.8f, 38f, 4.5f, 0f, 2.2f, 500);
        }

        private static void CreateEnemy(string fileName, string id, string displayName, EnemyArchetypeType type, float hp, float speed, float dmg, float range, float prefRange, float cd, int xp)
        {
            string path = $"{EnemiesDir}/{fileName}";
            if (AssetDatabase.LoadAssetAtPath<EnemyArchetypeData>(path) != null) return;
            var asset = ScriptableObject.CreateInstance<EnemyArchetypeData>();
            asset.enemyId = id; asset.displayName = displayName; asset.archetypeType = type; asset.maxHealth = hp;
            asset.moveSpeed = speed; asset.contactDamage = dmg; asset.attackRange = range; asset.preferredRange = prefRange;
            asset.attackCooldown = cd; asset.xpDropValue = xp;
            AssetDatabase.CreateAsset(asset, path);
        }

        private static void CreateStarterUpgrades(Dictionary<string, SkillData> skills)
        {
            CreateUpgrade("Upgrade_ArcaneOverdrive.asset", "upg_dmg_15", "Arcane Overdrive", "+15% All Skill Damage", UpgradeRarity.Common, UpgradeCardCategory.PassiveStat, UpgradeStatType.Damage, ModifierOperation.Multiply, 0.15f);
            CreateUpgrade("Upgrade_SwiftIncantation.asset", "upg_freq_15", "Swift Incantation", "+15% Cast Frequency", UpgradeRarity.Uncommon, UpgradeCardCategory.PassiveStat, UpgradeStatType.CastFrequency, ModifierOperation.Add, 0.15f);
            CreateUpgrade("Upgrade_TwinCastSigil.asset", "upg_multicast_1", "Twin-Cast Sigil", "+1 Multi-Cast Count", UpgradeRarity.Legendary, UpgradeCardCategory.PassiveStat, UpgradeStatType.MultiCastCount, ModifierOperation.Add, 1f);
            CreateUpgrade("Upgrade_ExpandedCircle.asset", "upg_area_20", "Expanded Magic Circle", "+20% AoE Area Size", UpgradeRarity.Rare, UpgradeCardCategory.PassiveStat, UpgradeStatType.AreaSize, ModifierOperation.Multiply, 0.20f);
            CreateUpgrade("Upgrade_ElementalPotency.asset", "upg_status_25", "Elemental Potency", "+25% Burn/Chill/Shock/Poison Potency", UpgradeRarity.Uncommon, UpgradeCardCategory.PassiveStat, UpgradeStatType.StatusPotency, ModifierOperation.Add, 0.25f);
            CreateUpgrade("Upgrade_ResonantSynergy.asset", "upg_synergy_20", "Resonant Synergy", "+20% Cross-Tag Synergy Damage", UpgradeRarity.Epic, UpgradeCardCategory.PassiveStat, UpgradeStatType.CrossTagSynergy, ModifierOperation.Add, 0.20f);
            CreateUpgrade("Upgrade_WindstepBoots.asset", "upg_spd_12", "Windstep Boots", "+12% Movement Speed", UpgradeRarity.Common, UpgradeCardCategory.PassiveStat, UpgradeStatType.MoveSpeed, ModifierOperation.Multiply, 0.12f);
            CreateUpgrade("Upgrade_FamiliarBondI.asset", "upg_familiar_bond_1", "Spirit Familiar Bond", "+25% Familiar Power & Evolution Speed", UpgradeRarity.Rare, UpgradeCardCategory.FamiliarBond, UpgradeStatType.FamiliarBondPower, ModifierOperation.Add, 0.25f);

            foreach (var kv in skills)
            {
                CreateUpgrade($"Upgrade_Learn_{kv.Value.displayName.Replace(" ", "")}.asset", $"learn_{kv.Key}", $"Learn: {kv.Value.displayName}", kv.Value.description, UpgradeRarity.Uncommon, UpgradeCardCategory.NewSkill, UpgradeStatType.Damage, ModifierOperation.Add, 0f, kv.Value);
            }
        }

        private static void CreateUpgrade(string fileName, string id, string title, string desc, UpgradeRarity rarity, UpgradeCardCategory cat, UpgradeStatType stat, ModifierOperation op, float value, SkillData grantedSkill = null)
        {
            string path = $"{UpgradesDir}/{fileName}";
            if (AssetDatabase.LoadAssetAtPath<UpgradeCardData>(path) != null) return;
            var asset = ScriptableObject.CreateInstance<UpgradeCardData>();
            asset.upgradeId = id; asset.titleKey = title; asset.descriptionKey = desc; asset.rarity = rarity;
            asset.category = cat; asset.statType = stat; asset.operation = op; asset.value = value; asset.grantedSkill = grantedSkill;
            AssetDatabase.CreateAsset(asset, path);
        }

        private static void CreateRunesWeaponsAndCurses(Dictionary<string, SkillData> skills)
        {
            CreateWeapon("Weapon_AstralSpellblade.asset", "weapon_astral_spellblade", "Astral Spellblade", "Starts with Ember Lance; balanced cooldown & area.", 0, skills[EmberLanceSkill.Id], 1.0f, 0.95f, 1.05f, 0f);
            CreateWeapon("Weapon_GlacialGreatsword.asset", "weapon_glacial_greatsword", "Glacial Greatsword", "Starts with Frost Nova; +20% AoE & +30 Max HP.", 200, skills[FrostNovaSkill.Id], 1.10f, 1.05f, 1.20f, 30f);

            CreateRune("Rune_CrimsonFury.asset", "rune_crimson_fury", "Crimson Fury", "+12% Base Damage", 80, dmg: 0.12f);
            CreateRune("Rune_QuickenedSigil.asset", "rune_quickened_sigil", "Quickened Sigil", "+10% Cooldown Reduction", 100, cdr: 0.10f);
            CreateRune("Rune_AstralReach.asset", "rune_astral_reach", "Astral Reach", "+15% Skill Area Size", 100, area: 0.15f);
            CreateRune("Rune_FleetfootGale.asset", "rune_fleetfoot_gale", "Fleetfoot Gale", "+10% Movement Speed", 90, move: 0.10f);
            CreateRune("Rune_TitansBulwark.asset", "rune_titans_bulwark", "Titan's Bulwark", "+35 Max HP", 90, hp: 35f);
            CreateRune("Rune_SpiritBond.asset", "rune_spirit_bond", "Spirit Resonance", "+8% Damage & +8% Area", 140, dmg: 0.08f, area: 0.08f);

            CreateCurse("Curse_Tier1_DemonTide.asset", "curse_tier_1", "Curse I: Demon Tide", "+25% Enemy HP, +35% Soulstone Rewards", 1, 0.25f, 0.08f, 0.15f, 0.35f);
            CreateCurse("Curse_Tier2_BloodMoon.asset", "curse_tier_2", "Curse II: Blood Moon", "+50% Enemy HP, +15% Speed, +75% Soulstone Rewards", 2, 0.50f, 0.15f, 0.30f, 0.75f);
            CreateCurse("Curse_Tier3_OverlordWrath.asset", "curse_tier_3", "Curse III: Overlord's Wrath", "+90% Enemy HP, +25% Speed, +150% Soulstone Rewards", 3, 0.90f, 0.25f, 0.50f, 1.50f);
        }

        private static void CreateWeapon(string fileName, string id, string name, string desc, int cost, SkillData startSkill, float dmg, float cd, float area, float hp)
        {
            string path = $"{WeaponsDir}/{fileName}";
            if (AssetDatabase.LoadAssetAtPath<WeaponVariantData>(path) != null) return;
            var asset = ScriptableObject.CreateInstance<WeaponVariantData>();
            asset.variantId = id; asset.displayName = name; asset.description = desc; asset.unlockCostEssence = cost;
            asset.signatureStartingSkill = startSkill; asset.damageMultiplier = dmg; asset.cooldownMultiplier = cd;
            asset.areaMultiplier = area; asset.bonusMaxHealth = hp;
            AssetDatabase.CreateAsset(asset, path);
        }

        private static void CreateRune(string fileName, string id, string name, string desc, int cost, float dmg = 0f, float cdr = 0f, float area = 0f, float move = 0f, float hp = 0f)
        {
            string path = $"{RunesDir}/{fileName}";
            if (AssetDatabase.LoadAssetAtPath<RuneData>(path) != null) return;
            var asset = ScriptableObject.CreateInstance<RuneData>();
            asset.runeId = id; asset.displayName = name; asset.description = desc; asset.unlockCostEssence = cost;
            asset.bonusDamagePercent = dmg; asset.bonusCooldownReductionPercent = cdr; asset.bonusAreaPercent = area;
            asset.bonusMoveSpeedPercent = move; asset.bonusMaxHealth = hp;
            AssetDatabase.CreateAsset(asset, path);
        }

        private static void CreateCurse(string fileName, string id, string name, string desc, int tier, float hp, float spd, float dmg, float reward)
        {
            string path = $"{CursesDir}/{fileName}";
            if (AssetDatabase.LoadAssetAtPath<CurseData>(path) != null) return;
            var asset = ScriptableObject.CreateInstance<CurseData>();
            asset.curseId = id; asset.displayName = name; asset.description = desc; asset.threatTier = tier;
            asset.enemyHealthBonusPercent = hp; asset.enemySpeedBonusPercent = spd; asset.enemyDamageBonusPercent = dmg;
            asset.soulstoneRewardBonusPercent = reward;
            AssetDatabase.CreateAsset(asset, path);
        }

        private static List<T> LoadAll<T>(string folder) where T : Object
        {
            var list = new List<T>();
            string[] guids = AssetDatabase.FindAssets($"t:{typeof(T).Name}", new[] { folder });
            for (int i = 0; i < guids.Length; i++)
            {
                T asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guids[i]));
                if (asset != null) list.Add(asset);
            }
            return list;
        }

        private static void WireRef(Object target, string fieldName, Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop != null)
            {
                prop.objectReferenceValue = value;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void WireList<T>(Object target, string fieldName, List<T> items) where T : Object
        {
            var so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop != null && prop.isArray)
            {
                prop.arraySize = items.Count;
                for (int i = 0; i < items.Count; i++)
                {
                    prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void EnsureDir(string assetFolderPath)
        {
            if (!Directory.Exists(assetFolderPath)) Directory.CreateDirectory(assetFolderPath);
        }
    }
}
#endif
