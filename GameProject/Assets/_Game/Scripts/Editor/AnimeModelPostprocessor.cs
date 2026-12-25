#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace IsekaiSurvivors.Editor
{
    /// <summary>
    /// Automatically configures imported character FBX models under Assets/_Game/Art/Characters:
    /// - Sets Animation Type to Humanoid and generates an Avatar definition
    /// - Bakes root motion into pose on imported animation clips
    /// - Remaps the 5 standardized toon material slots (M_Skin, M_Outfit, M_Hair, M_Weapon, M_Emissive)
    ///   to URP Toon template materials if present.
    /// </summary>
    public sealed class AnimeModelPostprocessor : AssetPostprocessor
    {
        private const string CharactersFolder = "Assets/_Game/Art/Characters/";
        private const string ToonTemplateFolder = "Assets/_Game/Art/Shaders/Templates/";

        private static readonly HashSet<string> StandardToonSlots = new HashSet<string>(StringComparer.Ordinal)
        {
            "M_Skin",
            "M_Outfit",
            "M_Hair",
            "M_Weapon",
            "M_Emissive"
        };

        private bool IsCharacterAsset =>
            assetPath.Replace('\\', '/').StartsWith(CharactersFolder, StringComparison.OrdinalIgnoreCase);

        private void OnPreprocessModel()
        {
            if (!IsCharacterAsset)
            {
                return;
            }

            var importer = (ModelImporter)assetImporter;
            importer.globalScale = 1.0f;
            importer.useFileScale = true;
            importer.importBlendShapes = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;

            // Use Generic rig for Blender-exported *_Animated.fbx (plays all 6 skeletal clips cleanly)
            // and Humanoid for external Mixamo/AccuRIG characters
            bool isProceduralRig = assetPath.Contains("_Animated.fbx") || assetPath.Contains("TestHero");
            importer.animationType = isProceduralRig
                ? ModelImporterAnimationType.Generic
                : ModelImporterAnimationType.Human;
            if (!isProceduralRig)
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.autoGenerateAvatarMappingIfUnspecified = true;
            }
        }

        private void OnPreprocessAnimation()
        {
            if (!IsCharacterAsset)
            {
                return;
            }

            var importer = (ModelImporter)assetImporter;
            ModelImporterClipAnimation[] clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0)
            {
                clips = importer.defaultClipAnimations;
            }

            for (int i = 0; i < clips.Length; i++)
            {
                // Disable root motion (Bake Into Pose) for crisp top-down arcade movement
                clips[i].lockRootRotation = true;
                clips[i].lockRootHeightY = true;
                clips[i].lockRootPositionXZ = true;
                clips[i].keepOriginalOrientation = true;
                clips[i].keepOriginalPositionY = true;
                clips[i].keepOriginalPositionXZ = true;

                // Loop locomotion clips automatically
                string lowerName = clips[i].name.ToLowerInvariant();
                if (lowerName.Contains("idle") || lowerName.Contains("run"))
                {
                    clips[i].loopTime = true;
                }
            }

            importer.clipAnimations = clips;
        }

        private Material OnAssignMaterialModel(Material material, Renderer renderer)
        {
            if (!IsCharacterAsset || material == null)
            {
                return null;
            }

            string cleanName = material.name;
            if (!StandardToonSlots.Contains(cleanName))
            {
                return null;
            }

            string templatePath = $"{ToonTemplateFolder}{cleanName}_URPToon.mat";
            Material templateMat = AssetDatabase.LoadAssetAtPath<Material>(templatePath);
            if (templateMat != null)
            {
                return templateMat;
            }

            return null;
        }
    }
}
#endif
