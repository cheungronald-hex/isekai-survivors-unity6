#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using IsekaiSurvivors.Combat;
using IsekaiSurvivors.Enemies;
using IsekaiSurvivors.Familiars;
using IsekaiSurvivors.Player;

namespace IsekaiSurvivors.Editor
{
    /// <summary>
    /// Automates Step 2:
    /// - Audits all .fbx models in Assets/_Game/Art/ (Humanoid rig, Loop Time on Idle/Run, root motion baked)
    /// - Procedurally generates clean keyframed .anim clips (Idle, Run, Dash, Attack, HitReact, Death)
    ///   for Hero, 4 Monsters (Swarm, Ranged, Charger, Tank), Stage Boss, and Spirit Familiars
    /// - Builds working AnimatorControllers and auto-binds CharacterAnimatorBridge on scene characters.
    /// </summary>
    public static class AnimeAnimationGenerator
    {
        private const string ArtRoot = "Assets/_Game/Art";
        private const string AnimOutputRoot = "Assets/_Game/Art/Animations";

        private static readonly string[] CharacterSets =
        {
            "Hero_ArcaneSpellblade",
            "Monster_GoblinSwarm",
            "Monster_SkeletonArcher",
            "Monster_DireWolfCharger",
            "Monster_ArmoredOgreTank",
            "Boss_DemonLordGeneral",
            "SpiritFamiliar"
        };

        [MenuItem("IsekaiSurvivors/3. Generate & Bind All Animations")]
        public static void GenerateAndBindAllAnimations()
        {
            if (!Directory.Exists(AnimOutputRoot))
            {
                Directory.CreateDirectory(AnimOutputRoot);
            }

            int fbxFixed = AuditAndConfigureFbxImports();
            int controllersBuilt = 0;

            for (int i = 0; i < CharacterSets.Length; i++)
            {
                BuildAnimationSetAndController(CharacterSets[i]);
                controllersBuilt++;
            }

            int boundInScene = BindSceneCharacters();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[AnimeAnimationGenerator] Configured {fbxFixed} FBX files, built {controllersBuilt} AnimatorControllers + procedural clips, and bound {boundInScene} scene characters.");
        }

        private static int AuditAndConfigureFbxImports()
        {
            int count = 0;
            string[] guids = AssetDatabase.FindAssets("t:Model", new[] { ArtRoot });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (!path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase)) continue;

                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) continue;

                bool changed = false;
                bool isProceduralRig = path.Contains("_Animated.fbx") || path.Contains("TestHero");
                ModelImporterAnimationType desiredType = isProceduralRig
                    ? ModelImporterAnimationType.Generic
                    : ModelImporterAnimationType.Human;

                if (importer.animationType != desiredType)
                {
                    importer.animationType = desiredType;
                    if (desiredType == ModelImporterAnimationType.Human)
                    {
                        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    }
                    changed = true;
                }

                ModelImporterClipAnimation[] clips = importer.clipAnimations;
                if (clips == null || clips.Length == 0) clips = importer.defaultClipAnimations;

                if (clips != null && clips.Length > 0)
                {
                    for (int c = 0; c < clips.Length; c++)
                    {
                        clips[c].lockRootRotation = true;
                        clips[c].lockRootHeightY = true;
                        clips[c].lockRootPositionXZ = true;
                        string n = clips[c].name.ToLowerInvariant();
                        if (n.Contains("idle") || n.Contains("run") || n.Contains("move"))
                        {
                            clips[c].loopTime = true;
                        }
                    }
                    importer.clipAnimations = clips;
                    changed = true;
                }

                if (changed)
                {
                    importer.SaveAndReimport();
                    count++;
                }
            }

            return count;
        }

        private static AnimationClip FindEmbeddedFbxClip(string setName, string clipKeyword)
        {
            string fbxPath = $"Assets/_Game/Art/Characters/{setName}_Animated.fbx";
            Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            if (subAssets == null) return null;

            for (int i = 0; i < subAssets.Length; i++)
            {
                if (subAssets[i] is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    if (clip.name.IndexOf(clipKeyword, System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return clip;
                    }
                }
            }

            return null;
        }

        private static AnimatorController BuildAnimationSetAndController(string setName)
        {
            string folder = $"{AnimOutputRoot}/{setName}";
            if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);

            // Prefer full skeletal clips embedded in *_Animated.fbx; fall back to procedural clips if none exist
            AnimationClip idle = FindEmbeddedFbxClip(setName, "Idle") ?? CreateOrLoadProceduralClip($"{folder}/{setName}_Idle.anim", loop: true, duration: 1.2f, bobY: 0.04f, tiltZ: 1.5f, scaleZ: 1.0f);
            AnimationClip run = FindEmbeddedFbxClip(setName, "Run") ?? CreateOrLoadProceduralClip($"{folder}/{setName}_Run.anim", loop: true, duration: 0.45f, bobY: 0.12f, tiltZ: 5.5f, scaleZ: 1.04f);
            AnimationClip dash = FindEmbeddedFbxClip(setName, "Dash") ?? CreateOrLoadProceduralClip($"{folder}/{setName}_Dash.anim", loop: false, duration: 0.22f, bobY: 0.06f, tiltZ: 0f, scaleZ: 1.25f);
            AnimationClip attack = FindEmbeddedFbxClip(setName, "Attack") ?? CreateOrLoadProceduralClip($"{folder}/{setName}_Attack.anim", loop: false, duration: 0.30f, bobY: 0.08f, tiltZ: -8f, scaleZ: 1.15f);
            AnimationClip hit = FindEmbeddedFbxClip(setName, "Hit") ?? CreateOrLoadProceduralClip($"{folder}/{setName}_HitReact.anim", loop: false, duration: 0.20f, bobY: -0.05f, tiltZ: 10f, scaleZ: 0.90f);
            AnimationClip death = FindEmbeddedFbxClip(setName, "Death") ?? CreateOrLoadDeathClip($"{folder}/{setName}_Death.anim");

            string ctrlPath = $"{folder}/{setName}_Controller.controller";
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath) != null)
            {
                AssetDatabase.DeleteAsset(ctrlPath);
            }

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("IsDashing", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsDowned", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Dead", AnimatorControllerParameterType.Bool);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState idleState = sm.AddState("Idle");
            idleState.motion = idle;
            sm.defaultState = idleState;

            AnimatorState runState = sm.AddState("Run");
            runState.motion = run;

            AnimatorState dashState = sm.AddState("Dash");
            dashState.motion = dash;

            AnimatorState attackState = sm.AddState("Attack");
            attackState.motion = attack;

            AnimatorState hitState = sm.AddState("HitReact");
            hitState.motion = hit;

            AnimatorState deathState = sm.AddState("Death");
            deathState.motion = death;

            // Idle <-> Run
            var toRun = idleState.AddTransition(runState);
            toRun.AddCondition(AnimatorConditionMode.Greater, 0.2f, "Speed");
            toRun.hasExitTime = false;
            toRun.duration = 0.08f;

            var toIdle = runState.AddTransition(idleState);
            toIdle.AddCondition(AnimatorConditionMode.Less, 0.15f, "Speed");
            toIdle.hasExitTime = false;
            toIdle.duration = 0.10f;

            // AnyState -> Dash / Attack / HitReact / Death
            var toDash = sm.AddAnyStateTransition(dashState);
            toDash.AddCondition(AnimatorConditionMode.If, 0, "IsDashing");
            toDash.hasExitTime = false;
            toDash.duration = 0.04f;

            var dashOut = dashState.AddTransition(idleState);
            dashOut.AddCondition(AnimatorConditionMode.IfNot, 0, "IsDashing");
            dashOut.hasExitTime = false;
            dashOut.duration = 0.06f;

            var toAttack = sm.AddAnyStateTransition(attackState);
            toAttack.AddCondition(AnimatorConditionMode.If, 0, "Attack");
            toAttack.hasExitTime = false;
            toAttack.duration = 0.04f;
            attackState.AddTransition(idleState).hasExitTime = true;

            var toHit = sm.AddAnyStateTransition(hitState);
            toHit.AddCondition(AnimatorConditionMode.If, 0, "Hit");
            toHit.hasExitTime = false;
            toHit.duration = 0.03f;
            hitState.AddTransition(idleState).hasExitTime = true;

            var toDeath = sm.AddAnyStateTransition(deathState);
            toDeath.AddCondition(AnimatorConditionMode.If, 0, "Dead");
            toDeath.hasExitTime = false;
            toDeath.canTransitionToSelf = false;
            toDeath.duration = 0.05f;

            return controller;
        }

        private static AnimationClip CreateOrLoadProceduralClip(string path, bool loop, float duration, float bobY, float tiltZ, float scaleZ)
        {
            AnimationClip existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (existing != null) return existing;

            var clip = new AnimationClip { frameRate = 60f };
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            float mid = duration * 0.5f;
            AnimationCurve posY = new AnimationCurve(
                new Keyframe(0f, 0f),
                new Keyframe(mid, bobY),
                new Keyframe(duration, 0f)
            );
            AnimationCurve rotZ = new AnimationCurve(
                new Keyframe(0f, 0f),
                new Keyframe(duration * 0.25f, tiltZ),
                new Keyframe(duration * 0.75f, -tiltZ),
                new Keyframe(duration, 0f)
            );
            AnimationCurve sclZ = new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(mid, scaleZ),
                new Keyframe(duration, 1f)
            );

            clip.SetCurve(string.Empty, typeof(Transform), "localPosition.y", posY);
            clip.SetCurve(string.Empty, typeof(Transform), "localEulerAnglesRaw.z", rotZ);
            clip.SetCurve(string.Empty, typeof(Transform), "localScale.z", sclZ);

            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        private static AnimationClip CreateOrLoadDeathClip(string path)
        {
            AnimationClip existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (existing != null) return existing;

            var clip = new AnimationClip { frameRate = 60f };
            AnimationCurve fallX = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.35f, -85f));
            AnimationCurve shrink = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.45f, 0.05f));
            clip.SetCurve(string.Empty, typeof(Transform), "localEulerAnglesRaw.x", fallX);
            clip.SetCurve(string.Empty, typeof(Transform), "localScale.y", shrink);

            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        private static int BindSceneCharacters()
        {
            int bound = 0;
            AnimatorController heroCtrl = AssetDatabase.LoadAssetAtPath<AnimatorController>($"{AnimOutputRoot}/Hero_ArcaneSpellblade/Hero_ArcaneSpellblade_Controller.controller");
            foreach (PlayerController pc in Object.FindObjectsByType<PlayerController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                BindAnimator(pc.gameObject, heroCtrl);
                bound++;
            }

            AnimatorController famCtrl = AssetDatabase.LoadAssetAtPath<AnimatorController>($"{AnimOutputRoot}/SpiritFamiliar/SpiritFamiliar_Controller.controller");
            foreach (FamiliarController fc in Object.FindObjectsByType<FamiliarController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                BindAnimator(fc.gameObject, famCtrl);
                bound++;
            }

            return bound;
        }

        private static void BindAnimator(GameObject go, AnimatorController controller)
        {
            if (go == null || controller == null) return;
            Animator anim = go.GetComponentInChildren<Animator>(true);
            if (anim == null) anim = go.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;

            if (go.GetComponent<CharacterAnimatorBridge>() == null)
            {
                go.AddComponent<CharacterAnimatorBridge>();
            }
        }
    }
}
#endif
