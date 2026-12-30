using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace SaveRescue
{
    internal static class UnsavedWorkSaver
    {
        private static readonly HashSet<string> s_reportedReadOnlyPaths = new HashSet<string>();

        public static void SaveEverything()
        {
            List<string> savedPaths = new List<string>();
            SaveOpenPrefab(savedPaths);
            SaveOpenScenes(savedPaths);
            SaveAssetsAndProjectSettings(savedPaths);
            LogSavedPaths(savedPaths);
        }

        public static void SaveAssetsAndCopyUnsavedScenes()
        {
            foreach (Scene scene in FindUnsavedScenes())
                UnsavedSceneCopies.Write(scene);

            List<string> savedPaths = new List<string>();
            SaveAssetsAndProjectSettings(savedPaths);
            LogSavedPaths(savedPaths);
        }

        public static void SaveAssetsInPlayMode()
        {
            List<Object> unsavedObjects = FindUnsavedAssetObjects();
            unsavedObjects.RemoveAll(unsavedObject => IsProjectSettingsPath(AssetDatabase.GetAssetPath(unsavedObject)));
            RemoveObjectsToLeaveUnsaved(unsavedObjects);

            foreach (string path in GetDistinctPaths(unsavedObjects))
                AssetDatabase.SaveAssetIfDirty(AssetDatabase.GUIDFromAssetPath(path));

            List<string> savedPaths = new List<string>();
            AddSavedPaths(unsavedObjects, savedPaths);
            LogSavedPaths(savedPaths);
        }

        private static void SaveOpenPrefab(List<string> savedPaths)
        {
            PrefabStage prefabStage = PrefabStageUtility.GetCurrentPrefabStage();
            if (prefabStage == null || !prefabStage.scene.isDirty || !CanOverwrite(prefabStage.assetPath))
                return;

            PrefabUtility.SaveAsPrefabAsset(prefabStage.prefabContentsRoot, prefabStage.assetPath, out bool isSaved);
            if (!isSaved)
            {
                Debug.LogError($"[Save Rescue] Couldn't save the prefab '{prefabStage.assetPath}'. Save it yourself before closing it.");
                return;
            }

            prefabStage.ClearDirtiness();
            savedPaths.Add(prefabStage.assetPath);
        }

        private static void SaveOpenScenes(List<string> savedPaths)
        {
            foreach (Scene scene in FindUnsavedScenes())
            {
                bool canSaveInPlace = !string.IsNullOrEmpty(scene.path) && !AnimationMode.InAnimationMode() && CanOverwrite(scene.path);
                if (canSaveInPlace && EditorSceneManager.SaveScene(scene))
                    savedPaths.Add(scene.path);
                else
                    UnsavedSceneCopies.Write(scene);
            }
        }

        private static List<Scene> FindUnsavedScenes()
        {
            List<Scene> unsavedScenes = new List<Scene>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded && scene.isDirty)
                    unsavedScenes.Add(scene);
            }

            return unsavedScenes;
        }

        private static void SaveAssetsAndProjectSettings(List<string> savedPaths)
        {
            List<Object> unsavedObjects = FindUnsavedAssetObjects();
            List<Object> objectsToLeaveUnsaved = RemoveObjectsToLeaveUnsaved(unsavedObjects);
            if (unsavedObjects.Count == 0)
                return;

            foreach (Object objectToLeaveUnsaved in objectsToLeaveUnsaved)
                EditorUtility.ClearDirty(objectToLeaveUnsaved);

            try
            {
                AssetDatabase.SaveAssets();
            }
            finally
            {
                foreach (Object objectToLeaveUnsaved in objectsToLeaveUnsaved)
                    EditorUtility.SetDirty(objectToLeaveUnsaved);
            }

            AddSavedPaths(unsavedObjects, savedPaths);
        }

        private static List<Object> FindUnsavedAssetObjects()
        {
            List<Object> unsavedObjects = new List<Object>();
            foreach (Object loadedObject in Resources.FindObjectsOfTypeAll<Object>())
            {
                if (EditorUtility.IsDirty(loadedObject) && EditorUtility.IsPersistent(loadedObject) && IsProjectPath(AssetDatabase.GetAssetPath(loadedObject)))
                    unsavedObjects.Add(loadedObject);
            }

            return unsavedObjects;
        }

        private static List<Object> RemoveObjectsToLeaveUnsaved(List<Object> unsavedObjects)
        {
            HashSet<string> pathsToLeaveUnsaved = new HashSet<string>();
            foreach (string path in GetDistinctPaths(unsavedObjects))
            {
                if (DynamicFontEdits.HasOnlyGeneratedChanges(path) || !CanOverwrite(path))
                    pathsToLeaveUnsaved.Add(path);
            }

            List<Object> objectsToLeaveUnsaved = unsavedObjects.FindAll(unsavedObject => pathsToLeaveUnsaved.Contains(AssetDatabase.GetAssetPath(unsavedObject)));
            unsavedObjects.RemoveAll(unsavedObject => pathsToLeaveUnsaved.Contains(AssetDatabase.GetAssetPath(unsavedObject)));
            return objectsToLeaveUnsaved;
        }

        private static HashSet<string> GetDistinctPaths(List<Object> assetObjects)
        {
            HashSet<string> paths = new HashSet<string>();
            foreach (Object assetObject in assetObjects)
                paths.Add(AssetDatabase.GetAssetPath(assetObject));
            return paths;
        }

        private static void AddSavedPaths(List<Object> assetObjects, List<string> savedPaths)
        {
            foreach (string path in GetDistinctPaths(assetObjects.FindAll(assetObject => assetObject != null && !EditorUtility.IsDirty(assetObject))))
            {
                savedPaths.Add(path);
                DynamicFontEdits.Forget(path);
            }
        }

        private static bool IsProjectPath(string path) =>
            path.StartsWith("Assets/", StringComparison.Ordinal) || path.StartsWith("Packages/", StringComparison.Ordinal) || IsProjectSettingsPath(path);

        private static bool IsProjectSettingsPath(string path) => path.StartsWith("ProjectSettings/", StringComparison.Ordinal);

        private static bool CanOverwrite(string path)
        {
            string fullPath = Path.GetFullPath(FileUtil.GetPhysicalPath(path));
            if (!File.Exists(fullPath) || (File.GetAttributes(fullPath) & FileAttributes.ReadOnly) == 0)
            {
                s_reportedReadOnlyPaths.Remove(path);
                return true;
            }

            if (s_reportedReadOnlyPaths.Add(path))
                Debug.LogWarning($"[Save Rescue] '{path}' is read-only, so your changes to it aren't being saved. Lock or check out the file, then save it.");
            return false;
        }

        private static void LogSavedPaths(List<string> savedPaths)
        {
            if (savedPaths.Count == 0 || !SaveRescueSettings.instance.LogSaves)
                return;

            Debug.Log($"[Save Rescue] Saved {string.Join(", ", savedPaths.ConvertAll(Path.GetFileNameWithoutExtension))}");
        }
    }
}
