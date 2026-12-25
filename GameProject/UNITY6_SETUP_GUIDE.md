# Unity 6 URP Assembly & Art-to-Unity Pipeline Guide

## 1. Create / Open the Unity 6 URP Project
1. Open **Unity Hub** and create a new **Unity 6 (6000.x) Universal 3D (URP)** project.
2. Copy the `GameProject/Assets/_Game/` folder into your Unity project's `Assets/` directory.
3. Ensure these packages are installed via **Window -> Package Manager**:
   - **Universal RP** (`com.unity.render-pipelines.universal`)
   - **Input System** (`com.unity.inputsystem`) — set Active Input Handling to **Input System Package (New)**
   - **TextMeshPro** (included in Unity 6 `com.unity.ugui`)

## 2. One-Click MVP Bootstrapper
1. In the Unity Editor top menu bar, click:
   **`IsekaiSurvivors -> Bootstrap MVP Data & Materials`**
2. This automatically generates:
   - 5 standardized URP Toon template materials under `Assets/_Game/Art/Shaders/Templates/` (`M_Skin_URPToon.mat`, `M_Outfit_URPToon.mat`, `M_Hair_URPToon.mat`, `M_Weapon_URPToon.mat`, `M_Emissive_URPToon.mat`)
   - All 6 starter `SkillData` ScriptableObjects under `Assets/_Game/Data/Skills/`
   - All 4 Monster Archetype SOs + Mini-Boss + Demon Lord General Boss SO under `Assets/_Game/Data/Enemies/`
   - Starter `UpgradeCardData`, `RuneData`, and `WeaponVariantData` assets

## 3. Art-to-Unity Automated Pipeline (2D -> 3D -> Headless Blender -> Mixamo -> Unity)
1. **Generate 3D Meshes:** Upload any turnaround sheet from `Art_Concepts/` into Hunyuan3D or Tripo and save the raw `.glb` into `Art_Raw/`.
2. **Run Headless Blender Cleanup:**
   ```bash
   blender --background --python-exit-code 1 --python Scripts_Blender/process_unity_anime_asset.py -- \
     --input Art_Raw/hero_raw.glb \
     --output GameProject/Assets/_Game/Art/Characters/Hero_ArcaneSpellblade.fbx \
     --output-glb Art_GameReady/Hero_ArcaneSpellblade.glb \
     --asset-type hero
   ```
   *(Use `--asset-type monster` for 5k-tri monsters or `--asset-type prop` for 1.5k-tri arena props.)*
3. **Auto-Rigging (Mixamo / AccuRIG):**
   - Upload the `.fbx` to Adobe Mixamo, rig humanoid, and download `Idle`, `Run`, `Dash`, `HitReact`, and `Death` clips.
   - Drop the rigged `.fbx` into `Assets/_Game/Art/Characters/`.
   - `AnimeModelPostprocessor.cs` automatically configures **Humanoid** rig, generates the **Avatar**, bakes root motion into pose, loops `Idle`/`Run`, and remaps the 5 toon material slots to the URP Toon template materials.

## 4. Arena Scene Setup (`Ancient Mana Courtyard`)
1. **Managers GameObject:** Add `ObjectPoolManager`, `HitStopController`, `SynergyResolver`, `WaveDirector`, `UpgradeDraftManager`, and `SanctuaryMetaProgression`.
2. **Player Prefab:** Add `CharacterController`, `PlayerController` (assign `Move` = WASD/Left-Stick and `Dash` = Space/South-Button), `HealthComponent`, `StatusEffectController`, `PlayerExperience`, `SkillCaster`, and all 6 skill executor components (`EmberLanceSkill`, `FrostNovaSkill`, `ArcaneSparkSkill`, `BlightTotemSkill`, `GravityWellSkill`, `BladeWaltzSkill`).
3. **Isometric Camera:** Position at `45°–60°` pitch following the Player with muted, low-contrast stone courtyard floor tiles so bright anime spells and `#FF2A4B` telegraphs pop clearly.
4. **UI Canvas:** Attach `CombatHudController`, `LevelUpDraftUI` (assign `Hero_ArcaneSpellblade_Portrait.jpg`), `BossBannerAndBarUI` (assign `Boss_DemonLordGeneral_Portrait.jpg`), and `SpellOpacityController` (`10%–100%` slider).
