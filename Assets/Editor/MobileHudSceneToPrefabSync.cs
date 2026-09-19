#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.IO;

namespace CapsuleArena.Editor
{
    [InitializeOnLoad]
    public static class MobileHudSceneToPrefabSync
    {
        static MobileHudSceneToPrefabSync()
        {
            EditorApplication.delayCall += AutoSyncIfNeeded;
        }

        private static void AutoSyncIfNeeded()
        {
            string prefabPath = "Assets/Prefabs/UI/MobileControlsHUD.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab != null)
            {
                bool hasFixedJoy = prefab.transform.Find("MobileControlsHUD/FixedJoystickLeft") != null ||
                                   prefab.transform.Find("FixedJoystickLeft") != null;
                bool hasLegacy = prefab.transform.Find("MobileControlsHUD/LeftJoyStick") != null ||
                                 prefab.transform.Find("LeftJoyStick") != null;

                if (!hasFixedJoy || hasLegacy)
                {
                    Debug.Log("[MobileHudSceneToPrefabSync] Prefab needs synchronization with MobileControlsHUD.unity...");
                    Sync();
                }
            }
        }

        [MenuItem("Tools/CapsuleArena/Sync MobileControlsHUD Scene To Prefab")]
        public static void Sync()
        {
            string scenePath = "Assets/Scenes/MobileControlsHUD.unity";
            string prefabPath = "Assets/Prefabs/UI/MobileControlsHUD.prefab";
            string resPrefabPath = "Assets/Resources/UI/MobileControlsHUD.prefab";

            Scene activeScene = SceneManager.GetActiveScene();
            bool openedScene = false;
            Scene hudScene = activeScene;

            if (activeScene.path != scenePath)
            {
                hudScene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                openedScene = true;
            }

            GameObject hudInstance = null;
            var roots = hudScene.GetRootGameObjects();
            foreach (var root in roots)
            {
                if (PrefabUtility.IsPartOfAnyPrefab(root))
                {
                    hudInstance = root;
                    break;
                }

                if (root.name == "Canvas" || root.name == "MobileControlsHUD")
                {
                    hudInstance = root;
                    break;
                }
            }

            if (hudInstance == null)
            {
                Debug.LogError("[MobileHudSceneToPrefabSync] Could not find MobileControlsHUD in scene " + scenePath);
                if (openedScene) EditorSceneManager.CloseScene(hudScene, true);
                return;
            }

            // Aplicar modificaciones de la instancia de la escena directamente sobre el prefab
            PrefabUtility.ApplyPrefabInstance(hudInstance, InteractionMode.AutomatedAction);
            AssetDatabase.SaveAssets();

            // Sincronizar copia en Resources/UI/
            if (File.Exists(prefabPath))
            {
                string resDir = Path.GetDirectoryName(resPrefabPath);
                if (!Directory.Exists(resDir)) Directory.CreateDirectory(resDir);
                File.Copy(prefabPath, resPrefabPath, true);
                AssetDatabase.ImportAsset(resPrefabPath, ImportAssetOptions.ForceUpdate);
            }

            AssetDatabase.Refresh();
            Debug.Log("[MobileHudSceneToPrefabSync] Successfully applied MobileControlsHUD overrides to prefab & resources!");

            if (openedScene)
            {
                EditorSceneManager.CloseScene(hudScene, true);
            }
        }
    }
}
#endif
