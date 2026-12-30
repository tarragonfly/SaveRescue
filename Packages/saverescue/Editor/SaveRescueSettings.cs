using UnityEditor;
using UnityEngine;

namespace SaveRescue
{
    [FilePath("SaveRescue/SaveRescueSettings.asset", FilePathAttribute.Location.PreferencesFolder)]
    internal sealed class SaveRescueSettings : ScriptableSingleton<SaveRescueSettings>
    {
        public const string PreferencesPath = "Preferences/Save Rescue";

        [SerializeField, Tooltip("Turns every automatic save below on or off.")]
        private bool autosave = true;

        [SerializeField, Range(1, 60), Tooltip("Minutes between automatic saves while you work.")]
        private int intervalMinutes = 2;

        [SerializeField, Tooltip("Save when you switch from Unity to another program.")]
        private bool saveOnFocusLoss = true;

        [SerializeField, Tooltip("Save before the game starts in the Editor, so a crash in Play Mode doesn't lose scene changes.")]
        private bool saveBeforePlayMode = true;

        [SerializeField, Tooltip("Keep saving assets you change while the game runs, such as materials and ScriptableObjects. Unity undoes scene changes when Play Mode ends, so those are never saved.")]
        private bool saveAssetsInPlayMode = true;

        [SerializeField, Tooltip("When you close Unity, save changed assets and keep a recovery copy of every scene you chose not to save.")]
        private bool keepUnsavedWorkOnQuit = true;

        [SerializeField, Tooltip("Write the name of each saved scene, prefab and asset to the Console.")]
        private bool logSaves = true;

        public bool Autosave => autosave;
        public int IntervalMinutes => intervalMinutes;
        public bool SaveOnFocusLoss => autosave && saveOnFocusLoss;
        public bool SaveBeforePlayMode => autosave && saveBeforePlayMode;
        public bool SaveAssetsInPlayMode => autosave && saveAssetsInPlayMode;
        public bool KeepUnsavedWorkOnQuit => autosave && keepUnsavedWorkOnQuit;
        public bool LogSaves => logSaves;

        [SettingsProvider]
        private static SettingsProvider CreatePreferencesPage()
        {
            SerializedObject serializedSettings = null;
            return new SettingsProvider(PreferencesPath, SettingsScope.User)
            {
                activateHandler = (_, _) =>
                {
                    instance.hideFlags &= ~HideFlags.NotEditable;
                    serializedSettings = new SerializedObject(instance);
                },
                guiHandler = _ => DrawPreferences(serializedSettings),
                keywords = new[] { "autosave", "auto save", "scene", "prefab", "crash", "recover", "interval", "quit" },
            };
        }

        private static void DrawPreferences(SerializedObject serializedSettings)
        {
            serializedSettings.Update();
            float previousLabelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 240f;
            EditorGUILayout.Space();

            SerializedProperty autosaveProperty = serializedSettings.FindProperty(nameof(autosave));
            EditorGUILayout.PropertyField(autosaveProperty);
            using (new EditorGUI.DisabledScope(!autosaveProperty.boolValue))
            {
                EditorGUILayout.PropertyField(serializedSettings.FindProperty(nameof(intervalMinutes)), new GUIContent("Minutes Between Saves"));
                EditorGUILayout.PropertyField(serializedSettings.FindProperty(nameof(saveOnFocusLoss)), new GUIContent("Save When Switching Programs"));
                EditorGUILayout.PropertyField(serializedSettings.FindProperty(nameof(saveBeforePlayMode)));
                EditorGUILayout.PropertyField(serializedSettings.FindProperty(nameof(saveAssetsInPlayMode)), new GUIContent("Save Assets in Play Mode"));
                EditorGUILayout.PropertyField(serializedSettings.FindProperty(nameof(keepUnsavedWorkOnQuit)), new GUIContent("Keep Unsaved Work When Closing"));
                EditorGUILayout.PropertyField(serializedSettings.FindProperty(nameof(logSaves)), new GUIContent("Log Saves to the Console"));
            }

            EditorGUIUtility.labelWidth = previousLabelWidth;
            EditorGUILayout.Space();
            if (GUILayout.Button("Recovered Scenes", GUILayout.Width(160f)))
                RecoveredScenesWindow.Open();

            if (!serializedSettings.ApplyModifiedProperties())
                return;

            instance.Save(true);
            AutosaveTriggers.RestartTimer();
        }
    }
}
