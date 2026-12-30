using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SaveRescue
{
    internal static class UnsavedSceneCopies
    {
        public const string LocalFilesFolder = "UserSettings/SaveRescue";
        private const string CopiesFolder = LocalFilesFolder + "/RecoveredScenes";
        private const string CopyPathKeyPrefix = "SaveRescue.SceneCopy.";
        private const int DaysToKeep = 30;

        private static bool s_isWritingCopy;

        [InitializeOnLoadMethod]
        private static void ListenForSceneChanges()
        {
            EditorSceneManager.sceneSaved += OnSceneSaved;
            EditorSceneManager.newSceneCreated += (_, _, _) => SessionState.EraseString(CopyPathKeyPrefix);
        }

        public static void Write(Scene scene)
        {
            string copyPathKey = CopyPathKeyPrefix + scene.path;
            string copyPath = SessionState.GetString(copyPathKey, string.Empty);
            bool isFirstCopy = string.IsNullOrEmpty(copyPath);
            if (isFirstCopy)
            {
                string sceneName = string.IsNullOrEmpty(scene.path) ? "Untitled" : scene.name;
                copyPath = $"{CopiesFolder}/{sceneName} {DateTime.Now:yyyy-MM-dd HH-mm-ss}.unity";
            }

            Directory.CreateDirectory(CopiesFolder);
            s_isWritingCopy = true;
            bool isWritten = EditorSceneManager.SaveScene(scene, copyPath, saveAsCopy: true);
            s_isWritingCopy = false;
            if (!isWritten)
            {
                Debug.LogError($"[Save Rescue] Couldn't write a recovery copy to '{copyPath}'. Save the scene yourself.");
                return;
            }

            File.Delete(copyPath + ".meta");
            SessionState.SetString(copyPathKey, copyPath);
            if (isFirstCopy && SaveRescueSettings.instance.LogSaves)
                Debug.Log($"[Save Rescue] '{Path.GetFileNameWithoutExtension(copyPath)}' holds scene changes that aren't saved in the project. Find it in Tools > Save Rescue > Recovered Scenes.");
        }

        public static string[] FindPaths()
        {
            if (!Directory.Exists(CopiesFolder))
                return Array.Empty<string>();

            string[] copyPaths = Directory.GetFiles(CopiesFolder, "*.unity");
            Array.Sort(copyPaths, (a, b) => File.GetLastWriteTime(b).CompareTo(File.GetLastWriteTime(a)));
            return copyPaths;
        }

        public static void AddToProject(string copyPath, string scenePath)
        {
            File.Copy(copyPath, scenePath, overwrite: true);
            AssetDatabase.ImportAsset(scenePath);
            EditorSceneManager.OpenScene(scenePath);
            File.Delete(copyPath);
        }

        public static void DeleteExpired()
        {
            foreach (string copyPath in FindPaths())
            {
                if (File.GetLastWriteTime(copyPath) < DateTime.Now.AddDays(-DaysToKeep))
                    File.Delete(copyPath);
            }
        }

        private static void OnSceneSaved(Scene savedScene)
        {
            if (s_isWritingCopy)
                return;

            DeleteCopyOf(savedScene.path);
            if (!IsUntitledSceneOpen())
                DeleteCopyOf(string.Empty);
        }

        private static bool IsUntitledSceneOpen()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                if (string.IsNullOrEmpty(SceneManager.GetSceneAt(i).path))
                    return true;
            }

            return false;
        }

        private static void DeleteCopyOf(string scenePath)
        {
            string copyPath = SessionState.GetString(CopyPathKeyPrefix + scenePath, string.Empty);
            if (string.IsNullOrEmpty(copyPath))
                return;

            File.Delete(copyPath);
            SessionState.EraseString(CopyPathKeyPrefix + scenePath);
        }
    }
}
