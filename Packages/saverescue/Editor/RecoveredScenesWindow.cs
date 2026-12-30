using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SaveRescue
{
    internal sealed class RecoveredScenesWindow : EditorWindow
    {
        private Vector2 _scrollPosition;

        [MenuItem("Tools/Save Rescue/Recovered Scenes")]
        public static void Open()
        {
            RecoveredScenesWindow window = GetWindow<RecoveredScenesWindow>(utility: true, "Recovered Scenes");
            window.minSize = new Vector2(480f, 220f);
        }

        [MenuItem("Tools/Save Rescue/Preferences")]
        private static void OpenPreferences() => SettingsService.OpenUserPreferences(SaveRescueSettings.PreferencesPath);

        private void OnGUI()
        {
            string[] copyPaths = UnsavedSceneCopies.FindPaths();
            string message = copyPaths.Length == 0
                ? "There are no recovered scenes."
                : "These scenes were never saved in the project, or had changes that couldn't be saved. Add the ones you want to keep.";
            EditorGUILayout.HelpBox(message, MessageType.Info);

            _scrollPosition = EditorGUILayout.BeginScrollView(_scrollPosition);
            foreach (string copyPath in copyPaths)
                DrawCopy(copyPath);
            EditorGUILayout.EndScrollView();
        }

        private static void DrawCopy(string copyPath)
        {
            string copyName = Path.GetFileNameWithoutExtension(copyPath);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(new GUIContent(copyName, $"Last change: {File.GetLastWriteTime(copyPath):g}"));
            bool isAddClicked;
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                isAddClicked = GUILayout.Button("Add to Project", GUILayout.Width(110f));
            bool isDeleteClicked = GUILayout.Button("Delete", GUILayout.Width(60f));
            EditorGUILayout.EndHorizontal();

            if (isAddClicked)
                AskWhereToAdd(copyPath, copyName);
            else if (isDeleteClicked && EditorUtility.DisplayDialog("Delete recovered scene?", $"'{copyName}' can't be brought back after this.", "Delete", "Cancel"))
                File.Delete(copyPath);

            if (isAddClicked || isDeleteClicked)
                GUIUtility.ExitGUI();
        }

        private static void AskWhereToAdd(string copyPath, string copyName)
        {
            string scenePath = EditorUtility.SaveFilePanelInProject("Add recovered scene to the project", copyName, "unity", "Choose where to save the recovered scene.");
            if (!string.IsNullOrEmpty(scenePath) && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                UnsavedSceneCopies.AddToProject(copyPath, scenePath);
        }
    }
}
