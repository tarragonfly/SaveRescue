using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace SaveRescue
{
    [InitializeOnLoad]
    internal static class AutosaveTriggers
    {
        private const string NextSaveTimeKey = "SaveRescue.NextSaveTime";
        private const string EditorOpenedKey = "SaveRescue.EditorOpened";
        private const string EditorRunningFilePath = UnsavedSceneCopies.LocalFilesFolder + "/EditorIsRunning";
        private const double SecondsToReloadChangedFiles = 5.0;

        private static double s_nextSaveTime;
        private static bool s_isFocusLossSavePending;

        static AutosaveTriggers()
        {
            if (Application.isBatchMode || AssetDatabase.IsAssetImportWorkerProcess())
                return;

            s_nextSaveTime = SessionState.GetFloat(NextSaveTimeKey, 0f);
            EditorApplication.update += OnEditorUpdate;
            EditorApplication.focusChanged += OnFocusChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            EditorApplication.wantsToQuit += KeepUnsavedWork;
            EditorApplication.quitting += DeleteEditorRunningFile;

            if (!SessionState.GetBool(EditorOpenedKey, false))
                EditorApplication.update += OnEditorOpened;
        }

        public static void RestartTimer() =>
            SetNextSaveTime(EditorApplication.timeSinceStartup + SaveRescueSettings.instance.IntervalMinutes * 60.0);

        private static void SetNextSaveTime(double time)
        {
            s_nextSaveTime = time;
            SessionState.SetFloat(NextSaveTimeKey, (float)time);
        }

        private static void OnEditorOpened()
        {
            EditorApplication.update -= OnEditorOpened;
            SessionState.SetBool(EditorOpenedKey, true);
            RestartTimer();
            bool didLastSessionCrash = File.Exists(EditorRunningFilePath);
            Directory.CreateDirectory(UnsavedSceneCopies.LocalFilesFolder);
            File.WriteAllText(EditorRunningFilePath, string.Empty);

            UnsavedSceneCopies.DeleteExpired();
            if (didLastSessionCrash && UnsavedSceneCopies.FindPaths().Length > 0)
                RecoveredScenesWindow.Open();
        }

        private static void DeleteEditorRunningFile() => File.Delete(EditorRunningFilePath);

        private static void OnEditorUpdate()
        {
            bool isTimerDue = EditorApplication.isFocused && EditorApplication.timeSinceStartup >= s_nextSaveTime;
            if ((!isTimerDue && !s_isFocusLossSavePending) || IsEditorBusy())
                return;

            s_isFocusLossSavePending = false;
            RestartTimer();
            if (SaveRescueSettings.instance.Autosave)
                Save();
        }

        private static bool IsEditorBusy()
        {
            bool isChangingPlayMode = EditorApplication.isPlaying != EditorApplication.isPlayingOrWillChangePlaymode;
            bool isImporting = EditorApplication.isCompiling || EditorApplication.isUpdating;
            return isChangingPlayMode || isImporting || BuildPipeline.isBuildingPlayer || GUIUtility.hotControl != 0;
        }

        private static void Save()
        {
            if (!EditorApplication.isPlaying)
                UnsavedWorkSaver.SaveEverything();
            else if (SaveRescueSettings.instance.SaveAssetsInPlayMode)
                UnsavedWorkSaver.SaveAssetsInPlayMode();
        }

        private static void OnFocusChanged(bool hasFocus)
        {
            s_isFocusLossSavePending = !hasFocus && SaveRescueSettings.instance.SaveOnFocusLoss;
            if (hasFocus)
                SetNextSaveTime(Math.Max(s_nextSaveTime, EditorApplication.timeSinceStartup + SecondsToReloadChangedFiles));
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode && SaveRescueSettings.instance.SaveBeforePlayMode)
                UnsavedWorkSaver.SaveEverything();
        }

        private static bool KeepUnsavedWork()
        {
            if (SaveRescueSettings.instance.KeepUnsavedWorkOnQuit)
            {
                if (EditorApplication.isPlaying)
                    UnsavedWorkSaver.SaveAssetsInPlayMode();
                else
                    UnsavedWorkSaver.SaveAssetsAndCopyUnsavedScenes();
            }

            return true;
        }
    }
}
