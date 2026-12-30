using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using TextCoreAtlasPopulationMode = UnityEngine.TextCore.Text.AtlasPopulationMode;
using TextCoreFontAsset = UnityEngine.TextCore.Text.FontAsset;

namespace SaveRescue
{
    internal static class DynamicFontEdits
    {
        private static readonly HashSet<GUID> s_editedFonts = new HashSet<GUID>();

        [InitializeOnLoadMethod]
        private static void ListenForFontEdits() => ObjectChangeEvents.changesPublished += OnChangesPublished;

        public static bool HasOnlyGeneratedChanges(string path) =>
            IsFontType(AssetDatabase.GetMainAssetTypeAtPath(path))
            && IsDynamic(AssetDatabase.LoadMainAssetAtPath(path))
            && !s_editedFonts.Contains(AssetDatabase.GUIDFromAssetPath(path));

        public static void Forget(string path) => s_editedFonts.Remove(AssetDatabase.GUIDFromAssetPath(path));

        private static void OnChangesPublished(ref ObjectChangeEventStream stream)
        {
            for (int i = 0; i < stream.length; i++)
            {
                if (stream.GetEventType(i) != ObjectChangeKind.ChangeAssetObjectProperties)
                    continue;

                stream.GetChangeAssetObjectPropertiesEvent(i, out ChangeAssetObjectPropertiesEventArgs change);
                if (IsFontType(AssetDatabase.GetMainAssetTypeAtPath(AssetDatabase.GUIDToAssetPath(change.guid))))
                    s_editedFonts.Add(change.guid);
            }
        }

        private static bool IsFontType(Type assetType) =>
            typeof(TMP_FontAsset).IsAssignableFrom(assetType) || typeof(TextCoreFontAsset).IsAssignableFrom(assetType);

        private static bool IsDynamic(Object fontAsset) => fontAsset switch
        {
            TMP_FontAsset tmpFont => tmpFont.atlasPopulationMode is AtlasPopulationMode.Dynamic or AtlasPopulationMode.DynamicOS,
            TextCoreFontAsset textCoreFont => textCoreFont.atlasPopulationMode is TextCoreAtlasPopulationMode.Dynamic or TextCoreAtlasPopulationMode.DynamicOS,
            _ => false,
        };
    }
}
