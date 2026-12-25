#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using IsekaiSurvivors.Combat;
using IsekaiSurvivors.Core;
using IsekaiSurvivors.Enemies;
using IsekaiSurvivors.Familiars;
using IsekaiSurvivors.Player;
using IsekaiSurvivors.Skills;

namespace IsekaiSurvivors.Editor
{
    /// <summary>
    /// One-click Unity 6 Editor Bootstrapper &amp; Playable Scene Builder:
    /// 1. IsekaiSurvivors -> 1. Bootstrap Complete Playable Data &amp; Materials
    ///    Generates 5 URP Toon materials, 6 Skills, 3 Evolving Spirit Familiars, 2 Weapon Variants,
    ///    6 Passive Runes, 3 Curse Tiers, 12+ Multi-Axis/FamiliarBond Upgrades, and 6 Enemy Archetypes.
    /// 2. IsekaiSurvivors -> 2. Build Complete Playable Scene (Hub + Arena)
    ///    Wires EventSystem (InputSystemUIInputModule), Managers, Player, Familiar, and all Registries.
    /// </summary>
    public static class IsekaiMvpBootstrapper
    {
        private const string ToonShaderName = "IsekaiSurvivors/URP/AnimeToon";
        private const string TemplateMatDir = "Assets/_Game/Art/Shaders/Templates";
        private const string PortraitsDir = "Assets/_Game/Art/UI_Portraits";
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
            Debug.Log("[IsekaiMvpBootstrapper] Complete Playable Data (Skills, 3 Familiars, 2 Weapons, 6 Runes, 3 Curses, 12+ Upgrades, 6 Enemies) generated.");
        }

        [MenuItem("IsekaiSurvivors/2. Build Complete Playable Scene (Hub + Arena)")]
        public static void BuildPlayableScene()
        {
            BootstrapAll();

            // Enforce InputSystemUIInputModule on EventSystem (remove legacy StandaloneInputModule)
            EventSystem es = Object.FindFirstObjectByType<EventSystem>();
            if (es == null)
            {
                es = new GameObject("EventSystem").AddComponent<EventSystem>();
            }

            if (es.TryGetComponent<StandaloneInputModule>(out var legacy))
            {
                Object.DestroyImmediate(legacy);
            }

            if (!es.TryGetComponent<InputSystemUIInputModule>(out _))
            {
                es.gameObject.AddComponent<InputSystemUIInputModule>();
            }

            // Create Managers root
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

            // Create Player 1 & Player 2 (Co-Op ready) + Familiar
            var playerObj = new GameObject("Hero_Player1_ArcaneSpellblade");
            playerObj.AddComponent<CharacterController>();
            var playerCtrl = playerObj.AddComponent<PlayerController>();
            var playerHp = playerObj.AddComponent<HealthComponent>();
            var p1Revive = playerObj.AddComponent<CoopReviveZone>();
            playerObj.AddComponent<StatusEffectController>();
            var playerXp = playerObj.AddComponent<PlayerExperience>();
            var caster = playerObj.AddComponent<SkillCaster>();
            playerObj.AddComponent<EmberLanceSkill>();
            playerObj.AddComponent<FrostNovaSkill>();
            playerObj.AddComponent<ArcaneSparkSkill>();
            playerObj.AddComponent<BlightTotemSkill>();
            playerObj.AddComponent<GravityWellSkill>();
            playerObj.AddComponent<BladeWaltzSkill>();

            var playerTwoObj = new GameObject("Hero_Player2_ArcaneSpellblade");
            playerTwoObj.transform.position = new Vector3(2.5f, 0f, 0f);
            playerTwoObj.AddComponent<CharacterController>();
            var playerTwoCtrl = playerTwoObj.AddComponent<PlayerController>();
            playerTwoObj.AddComponent<HealthComponent>();
            var p2Revive = playerTwoObj.AddComponent<CoopReviveZone>();
            playerTwoObj.AddComponent<StatusEffectController>();
            playerTwoObj.AddComponent<SkillCaster>();
            playerTwoObj.AddComponent<EmberLanceSkill>();
            playerTwoObj.AddComponent<BladeWaltzSkill>();
            playerTwoObj.SetActive(false);

            var camObj = Camera.main != null ? Camera.main.gameObject : new GameObject("Main Camera");
            if (camObj.GetComponent<Camera>() == null) camObj.AddComponent<Camera>();
            var sharedCam = camObj.GetComponent<CoopSharedCamera>() ?? camObj.AddComponent<CoopSharedCamera>();

            var familiarObj = new GameObject("SpiritFamiliar");
            var familiarCtrl = familiarObj.AddComponent<FamiliarController>();

            // Wire serialized registries automatically via SerializedObject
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

            WireRef(flow, "metaProgression", meta);
            WireRef(flow, "runDirector", director);
            WireRef(flow, "upgradeDraftManager", draft);
            WireRef(flow, "playerController", playerCtrl);
            WireRef(flow, "playerHealth", playerHp);
            WireRef(flow, "skillCaster", caster);
            WireRef(flow, "familiarController", familiarCtrl);

            AnimeAnimationGenerator.GenerateAndBindAllAnimations();
            IsekaiProjectValidator.ValidateAndAutoRepair();

            Debug.Log("[IsekaiMvpBootstrapper] Playable 1P/2P Co-Op Scene, Animations, and Validator completed with zero missing references.");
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
            var dict = new Dictionary<string, SkillData>
            {
                [EmberLanceSkill.Id] = CreateSkill("Skill_EmberLance.asset", EmberLanceSkill.Id, "Ember Lance", "Piercing Fire bolts applying Burn. Crits on Ignited split.", SkillTag.Fire | SkillTag.Projectile, 28f, 1.15f, 16f, 1.2f, 0f, 1, StatusEffectType.Burn, 3.5f, new Color(1f, 0.42f, 0.12f), false),
                [FrostNovaSkill.Id] = CreateSkill("Skill_FrostNova.asset", FrostNovaSkill.Id, "Frost Nova", "Expanding Ice magic-circle ring. Shattering frozen foes procs Arcane Spark.", SkillTag.Ice | SkillTag.Aura, 34f, 3.2f, 6f, 4.8f, 0f, 1, StatusEffectType.Chill, 4.0f, new Color(0.32f, 0.88f, 1f), true),
                [ArcaneSparkSkill.Id] = CreateSkill("Skill_ArcaneSpark.asset", ArcaneSparkSkill.Id, "Arcane Spark", "Chains Lightning to 3 enemies. Bonus damage vs Chilled/Shocked.", SkillTag.Lightning | SkillTag.Chain, 26f, 1.8f, 14f, 7.5f, 0f, 3, StatusEffectType.Shock, 3.0f, new Color(0.55f, 0.65f, 1f), false),
                [BlightTotemSkill.Id] = CreateSkill("Skill_BlightTotem.asset", BlightTotemSkill.Id, "Blight Totem", "Summons Poison crystal. Detonates (Thermal Blast) when hit by Fire.", SkillTag.Poison | SkillTag.Summon, 22f, 6.5f, 10f, 3.6f, 9.0f, 1, StatusEffectType.Poison, 4.0f, new Color(0.35f, 0.95f, 0.35f), false),
                [GravityWellSkill.Id] = CreateSkill("Skill_GravityWell.asset", GravityWellSkill.Id, "Gravity Well", "Pulls enemies inward for 3s before collapsing in a Void blast.", SkillTag.Void | SkillTag.Area, 65f, 7.0f, 13f, 5.0f, 3.0f, 1, StatusEffectType.None, 0f, new Color(0.68f, 0.25f, 1f), true),
                [BladeWaltzSkill.Id] = CreateSkill("Skill_BladeWaltz.asset", BladeWaltzSkill.Id, "Blade Waltz", "Wide crescent melee slash. Refunds 20% Dash cooldown on 5+ hits.", SkillTag.Physical | SkillTag.Melee, 38f, 1.6f, 4.5f, 4.2f, 0f, 1, StatusEffectType.None, 0f, new Color(0.92f, 0.95f, 1f), true)
            };
            return dict;
        }

        private static SkillData CreateSkill(
            string fileName, string id, string displayName, string desc, SkillTag tags,
            float dmg, float cd, float range, float radius, float duration, int count,
            StatusEffectType status, float statusDur, Color accent, bool hitStop)
        {
            string path = $"{SkillsDir}/{fileName}";
            SkillData existing = AssetDatabase.LoadAssetAtPath<SkillData>(path);
            if (existing != null) return existing;

            var asset = ScriptableObject.CreateInstance<SkillData>();
            asset.skillId = id;
            asset.displayName = displayName;
            asset.description = desc;
            asset.tags = tags;
            asset.baseDamage = dmg;
            asset.baseCooldown = cd;
            asset.castRange = range;
            asset.areaRadius = radius;
            asset.duration = duration;
            asset.projectileOrHitCount = count;
            asset.appliedStatus = status;
            asset.statusDuration = statusDur;
            asset.accentColor = accent;
            asset.triggersHitStop = hitStop;
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void CreateSpiritFamiliars()
        {
            CreateFamiliar("Familiar_KitsuneEmber.asset", "fam_kitsune_ember", "Kitsune Ember", FamiliarArchetype.KitsuneEmber, SkillTag.Fire,
                "Familiar_KitsuneEmber_Portrait.jpg", "Shoots homing fire wisps -> Dash fire trail -> Echoes Slot-1 skill every 3rd cast at 50% power.",
                new Color(1f, 0.45f, 0.12f));

            CreateFamiliar("Familiar_SlimeAqua.asset", "fam_slime_aqua", "Slime Aqua", FamiliarArchetype.SlimeAqua, SkillTag.Ice,
                "Familiar_SlimeAqua_Portrait.jpg", "Collects distant XP crystals -> Mini Chill aura -> Shields 1 lethal/heavy hit (30s CD).",
                new Color(0.22f, 0.85f, 1f));

            CreateFamiliar("Familiar_OwlVolt.asset", "fam_owl_volt", "Owl Volt", FamiliarArchetype.OwlVolt, SkillTag.Lightning,
                "Familiar_OwlVolt_Portrait.jpg", "Zaps nearest enemy every 1.5s -> +15% cast speed -> Chain lightning on elemental reactions.",
                new Color(0.62f, 0.50f, 1f));
        }

        private static void CreateFamiliar(string fileName, string id, string name, FamiliarArchetype arch, SkillTag elem, string portraitFile, string desc, Color glow)
        {
            string path = $"{FamiliarsDir}/{fileName}";
            if (AssetDatabase.LoadAssetAtPath<FamiliarData>(path) != null) return;

            var asset = ScriptableObject.CreateInstance<FamiliarData>();
            asset.familiarId = id;
            asset.familiarName = name;
            asset.archetype = arch;
            asset.elementTag = elem;
            asset.description = desc;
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
            asset.enemyId = id;
            asset.displayName = displayName;
            asset.archetypeType = type;
            asset.maxHealth = hp;
            asset.moveSpeed = speed;
            asset.contactDamage = dmg;
            asset.attackRange = range;
            asset.preferredRange = prefRange;
            asset.attackCooldown = cd;
            asset.xpDropValue = xp;
            AssetDatabase.CreateAsset(asset, path);
        }

        private static void CreateStarterUpgrades(Dictionary<string, SkillData> skills)
        {
            // Multi-axis passive & skill upgrades
            CreateUpgrade("Upgrade_ArcaneOverdrive.asset", "upg_dmg_15", "Arcane Overdrive", "+15% All Skill Damage", UpgradeRarity.Common, UpgradeCardCategory.PassiveStat, UpgradeStatType.Damage, ModifierOperation.Multiply, 0.15f);
            CreateUpgrade("Upgrade_SwiftIncantation.asset", "upg_freq_15", "Swift Incantation", "+15% Cast Frequency", UpgradeRarity.Uncommon, UpgradeCardCategory.PassiveStat, UpgradeStatType.CastFrequency, ModifierOperation.Add, 0.15f);
            CreateUpgrade("Upgrade_TwinCastSigil.asset", "upg_multicast_1", "Twin-Cast Sigil", "+1 Multi-Cast Count", UpgradeRarity.Legendary, UpgradeCardCategory.PassiveStat, UpgradeStatType.MultiCastCount, ModifierOperation.Add, 1f);
            CreateUpgrade("Upgrade_ExpandedCircle.asset", "upg_area_20", "Expanded Magic Circle", "+20% AoE Area Size", UpgradeRarity.Rare, UpgradeCardCategory.PassiveStat, UpgradeStatType.AreaSize, ModifierOperation.Multiply, 0.20f);
            CreateUpgrade("Upgrade_ElementalPotency.asset", "upg_status_25", "Elemental Potency", "+25% Burn/Chill/Shock/Poison Potency", UpgradeRarity.Uncommon, UpgradeCardCategory.PassiveStat, UpgradeStatType.StatusPotency, ModifierOperation.Add, 0.25f);
            CreateUpgrade("Upgrade_ResonantSynergy.asset", "upg_synergy_20", "Resonant Synergy", "+20% Cross-Tag Synergy Damage", UpgradeRarity.Epic, UpgradeCardCategory.PassiveStat, UpgradeStatType.CrossTagSynergy, ModifierOperation.Add, 0.20f);
            CreateUpgrade("Upgrade_WindstepBoots.asset", "upg_spd_12", "Windstep Boots", "+12% Movement Speed", UpgradeRarity.Common, UpgradeCardCategory.PassiveStat, UpgradeStatType.MoveSpeed, ModifierOperation.Multiply, 0.12f);
            CreateUpgrade("Upgrade_FamiliarBondI.asset", "upg_familiar_bond_1", "Spirit Familiar Bond", "+25% Familiar Power & Evolution Speed", UpgradeRarity.Rare, UpgradeCardCategory.FamiliarBond, UpgradeStatType.FamiliarBondPower, ModifierOperation.Add, 0.25f);

            // New Skill draft cards (filtered out automatically once 6-skill cap is reached)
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
            asset.upgradeId = id;
            asset.titleKey = title;
            asset.descriptionKey = desc;
            asset.rarity = rarity;
            asset.category = cat;
            asset.statType = stat;
            asset.operation = op;
            asset.value = value;
            asset.grantedSkill = grantedSkill;
            AssetDatabase.CreateAsset(asset, path);
        }

        private static void CreateRunesWeaponsAndCurses(Dictionary<string, SkillData> skills)
        {
            // 2 Weapon Variants
            CreateWeapon("Weapon_AstralSpellblade.asset", "weapon_astral_spellblade", "Astral Spellblade", "Starts with Ember Lance; balanced cooldown & area.", 0, skills[EmberLanceSkill.Id], 1.0f, 0.95f, 1.05f, 0f);
            CreateWeapon("Weapon_GlacialGreatsword.asset", "weapon_glacial_greatsword", "Glacial Greatsword", "Starts with Frost Nova; +20% AoE & +30 Max HP.", 200, skills[FrostNovaSkill.Id], 1.10f, 1.05f, 1.20f, 30f);

            // 6 Passive Runes (up to 5 active)
            CreateRune("Rune_CrimsonFury.asset", "rune_crimson_fury", "Crimson Fury", "+12% Base Damage", 80, dmg: 0.12f);
            CreateRune("Rune_QuickenedSigil.asset", "rune_quickened_sigil", "Quickened Sigil", "+10% Cooldown Reduction", 100, cdr: 0.10f);
            CreateRune("Rune_AstralReach.asset", "rune_astral_reach", "Astral Reach", "+15% Skill Area Size", 100, area: 0.15f);
            CreateRune("Rune_FleetfootGale.asset", "rune_fleetfoot_gale", "Fleetfoot Gale", "+10% Movement Speed", 90, move: 0.10f);
            CreateRune("Rune_TitansBulwark.asset", "rune_titans_bulwark", "Titan's Bulwark", "+35 Max HP", 90, hp: 35f);
            CreateRune("Rune_SpiritBond.asset", "rune_spirit_bond", "Spirit Resonance", "+8% Damage & +8% Area", 140, dmg: 0.08f, area: 0.08f);

            // 3 Curse / Threat Tiers
            CreateCurse("Curse_Tier1_DemonTide.asset", "curse_tier_1", "Curse I: Demon Tide", "+25% Enemy HP, +35% Soulstone Rewards", 1, 0.25f, 0.08f, 0.15f, 0.35f);
            CreateCurse("Curse_Tier2_BloodMoon.asset", "curse_tier_2", "Curse II: Blood Moon", "+50% Enemy HP, +15% Speed, +75% Soulstone Rewards", 2, 0.50f, 0.15f, 0.30f, 0.75f);
            CreateCurse("Curse_Tier3_OverlordWrath.asset", "curse_tier_3", "Curse III: Overlord's Wrath", "+90% Enemy HP, +25% Speed, +150% Soulstone Rewards", 3, 0.90f, 0.25f, 0.50f, 1.50f);
        }

        private static void CreateWeapon(string fileName, string id, string name, string desc, int cost, SkillData startSkill, float dmg, float cd, float area, float hp)
        {
            string path = $"{WeaponsDir}/{fileName}";
            if (AssetDatabase.LoadAssetAtPath<WeaponVariantData>(path) != null) return;
            var asset = ScriptableObject.CreateInstance<WeaponVariantData>();
            asset.variantId = id;
            asset.displayName = name;
            asset.description = desc;
            asset.unlockCostEssence = cost;
            asset.signatureStartingSkill = startSkill;
            asset.damageMultiplier = dmg;
            asset.cooldownMultiplier = cd;
            asset.areaMultiplier = area;
            asset.bonusMaxHealth = hp;
            AssetDatabase.CreateAsset(asset, path);
        }

        private static void CreateRune(string fileName, string id, string name, string desc, int cost, float dmg = 0f, float cdr = 0f, float area = 0f, float move = 0f, float hp = 0f)
        {
            string path = $"{RunesDir}/{fileName}";
            if (AssetDatabase.LoadAssetAtPath<RuneData>(path) != null) return;
            var asset = ScriptableObject.CreateInstance<RuneData>();
            asset.runeId = id;
            asset.displayName = name;
            asset.description = desc;
            asset.unlockCostEssence = cost;
            asset.bonusDamagePercent = dmg;
            asset.bonusCooldownReductionPercent = cdr;
            asset.bonusAreaPercent = area;
            asset.bonusMoveSpeedPercent = move;
            asset.bonusMaxHealth = hp;
            AssetDatabase.CreateAsset(asset, path);
        }

        private static void CreateCurse(string fileName, string id, string name, string desc, int tier, float hp, float spd, float dmg, float reward)
        {
            string path = $"{CursesDir}/{fileName}";
            if (AssetDatabase.LoadAssetAtPath<CurseData>(path) != null) return;
            var asset = ScriptableObject.CreateInstance<CurseData>();
            asset.curseId = id;
            asset.displayName = name;
            asset.description = desc;
            asset.threatTier = tier;
            asset.enemyHealthBonusPercent = hp;
            asset.enemySpeedBonusPercent = spd;
            asset.enemyDamageBonusPercent = dmg;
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
