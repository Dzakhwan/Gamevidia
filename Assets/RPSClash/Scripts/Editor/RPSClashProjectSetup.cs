using System.Collections.Generic;
using System.IO;
using RPSClash.Data;
using RPSClash.Runtime;
using RPSClash.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RPSClash.Editor
{
    /// <summary>
    /// Generates all ScriptableObject data assets and assembles the playable RPSClash_Main.unity scene.
    /// </summary>
    public static class RPSClashProjectSetup
    {
        private const string DataRoot = "Assets/RPSClash/DataAssets";
        private const string UpgradesDir = DataRoot + "/Upgrades";
        private const string OpponentsDir = DataRoot + "/Opponents";
        private const string ScenesDir = "Assets/RPSClash/Scenes";
        private const string MainMenuScenePath = ScenesDir + "/MainMenu.unity";
        private const string GameplayScenePath = ScenesDir + "/Gameplay.unity";

        [MenuItem("RPS Clash/Setup Complete Project (Data + Scene)")]
        public static void SetupCompleteProject()
        {
            EnsureFolders();

            GameBalanceConfigSO balance = CreateOrLoadAsset<GameBalanceConfigSO>($"{DataRoot}/GameBalanceConfig.asset");
            ActionVisualSetSO visuals = CreateOrLoadAsset<ActionVisualSetSO>($"{DataRoot}/ActionVisualSet.asset");
            List<UpgradeDefinitionSO> upgrades = GenerateUpgradeAssets();
            List<OpponentProfileSO> opponents = GenerateOpponentAssets(upgrades);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            BuildAndSaveScenes(balance, visuals, opponents, upgrades);
            Debug.Log("[RPS Clash] Setup Complete! DataAssets, MainMenu.unity, and Gameplay.unity are ready.");
        }

        private static List<UpgradeDefinitionSO> GenerateUpgradeAssets()
        {
            List<UpgradeDefinitionSO> defaults = DefaultDataFactory.CreateDefaultUpgrades();
            var saved = new List<UpgradeDefinitionSO>();

            foreach (UpgradeDefinitionSO def in defaults)
            {
                string path = $"{UpgradesDir}/Upgrade_{def.id}.asset";
                UpgradeDefinitionSO existing = AssetDatabase.LoadAssetAtPath<UpgradeDefinitionSO>(path);
                if (existing == null)
                {
                    AssetDatabase.CreateAsset(def, path);
                    saved.Add(def);
                }
                else
                {
                    EditorUtility.CopySerialized(def, existing);
                    EditorUtility.SetDirty(existing);
                    Object.DestroyImmediate(def);
                    saved.Add(existing);
                }
            }

            return saved;
        }

        private static List<OpponentProfileSO> GenerateOpponentAssets(List<UpgradeDefinitionSO> upgrades)
        {
            List<OpponentProfileSO> defaults = DefaultDataFactory.CreateDefaultOpponents(upgrades);
            var saved = new List<OpponentProfileSO>();

            for (int i = 0; i < defaults.Count; i++)
            {
                OpponentProfileSO def = defaults[i];
                string path = $"{OpponentsDir}/Stage{i + 1}_{def.opponentName}.asset";
                OpponentProfileSO existing = AssetDatabase.LoadAssetAtPath<OpponentProfileSO>(path);
                if (existing == null)
                {
                    AssetDatabase.CreateAsset(def, path);
                    saved.Add(def);
                }
                else
                {
                    EditorUtility.CopySerialized(def, existing);
                    EditorUtility.SetDirty(existing);
                    Object.DestroyImmediate(def);
                    saved.Add(existing);
                }
            }

            return saved;
        }

        private static void BuildAndSaveScenes(
            GameBalanceConfigSO balance,
            ActionVisualSetSO visuals,
            List<OpponentProfileSO> opponents,
            List<UpgradeDefinitionSO> upgrades)
        {
            // 1. Gameplay Scene
            Scene gameplayScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RPSClashSceneBootstrap.BuildGameplayHierarchy(balance, visuals, opponents, upgrades);
            EditorSceneManager.MarkSceneDirty(gameplayScene);
            EditorSceneManager.SaveScene(gameplayScene, GameplayScenePath);

            // 2. Main Menu Scene (left open so pressing Play starts at Main Menu)
            Scene menuScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RPSClashSceneBootstrap.BuildMainMenuHierarchy("Gameplay");
            EditorSceneManager.MarkSceneDirty(menuScene);
            EditorSceneManager.SaveScene(menuScene, MainMenuScenePath);

            RegisterBuildScenes(MainMenuScenePath, GameplayScenePath);
        }

        private static T CreateOrLoadAsset<T>(string assetPath) where T : ScriptableObject
        {
            T existing = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            if (existing != null) return existing;

            T instance = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(instance, assetPath);
            return instance;
        }

        private static void RegisterBuildScenes(string mainMenuPath, string gameplayPath)
        {
            var scenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(mainMenuPath, true),
                new EditorBuildSettingsScene(gameplayPath, true)
            };

            foreach (EditorBuildSettingsScene existing in EditorBuildSettings.scenes)
            {
                if (existing.path != mainMenuPath && existing.path != gameplayPath)
                {
                    scenes.Add(existing);
                }
            }

            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void EnsureFolders()
        {
            string[] dirs = { "Assets/RPSClash", DataRoot, UpgradesDir, OpponentsDir, ScenesDir };
            foreach (string dir in dirs)
            {
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
            }
            AssetDatabase.Refresh();
        }
    }
}
