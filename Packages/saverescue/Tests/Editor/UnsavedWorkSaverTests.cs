using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.TextCore.LowLevel;
using Object = UnityEngine.Object;
using TextCoreFontAsset = UnityEngine.TextCore.Text.FontAsset;

namespace SaveRescue.Tests
{
    public class UnsavedWorkSaverTests
    {
        private const string TestFontPath = "Packages/saverescue/Tests/Editor/Fonts/LiberationSans.ttf";
        private const string TagManagerPath = "ProjectSettings/TagManager.asset";

        private string _testFolder;
        private string[] _copiesBeforeTest;

        private string ScenePath => _testFolder + "/Level.unity";
        private string MaterialPath => _testFolder + "/Stone.mat";
        private string PrefabPath => _testFolder + "/Chair.prefab";
        private string FontPath => _testFolder + "/Font.asset";

        [SetUp]
        public void CreateTestFolder()
        {
            if (EditorSettings.serializationMode != SerializationMode.ForceText)
                Assert.Ignore("Set Asset Serialization to Force Text to run these tests, they read the saved files as text.");

            _testFolder = AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder("Assets", "SaveRescueTests"));
            _copiesBeforeTest = UnsavedSceneCopies.FindPaths();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }

        [TearDown]
        public void DeleteTestFiles()
        {
            StageUtility.GoToMainStage();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            foreach (string copyPath in UnsavedSceneCopies.FindPaths().Except(_copiesBeforeTest))
                File.Delete(copyPath);
            foreach (string filePath in Directory.GetFiles(_testFolder))
                File.SetAttributes(filePath, FileAttributes.Normal);
            AssetDatabase.DeleteAsset(_testFolder);
        }

        [Test]
        public void ChangedSceneIsSavedInPlace()
        {
            Scene scene = CreateSavedScene();
            AddObject(scene, "New Lamp");

            UnsavedWorkSaver.SaveEverything();

            Assert.That(File.ReadAllText(ScenePath), Does.Contain("New Lamp"));
            Assert.That(scene.isDirty, Is.False);
            Assert.That(FindNewCopies(), Is.Empty);
        }

        [Test]
        public void EveryOpenSceneIsSaved()
        {
            Scene firstScene = CreateSavedScene();
            Scene secondScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            string secondScenePath = _testFolder + "/Lighting.unity";
            EditorSceneManager.SaveScene(secondScene, secondScenePath);
            AddObject(firstScene, "New Lamp");
            AddObject(secondScene, "New Sun");

            UnsavedWorkSaver.SaveEverything();

            Assert.That(File.ReadAllText(ScenePath), Does.Contain("New Lamp"));
            Assert.That(File.ReadAllText(secondScenePath), Does.Contain("New Sun"));
        }

        [Test]
        public void UntitledSceneKeepsOneUpToDateRecoveryCopy()
        {
            Scene scene = SceneManager.GetActiveScene();
            AddObject(scene, "First Tree");
            UnsavedWorkSaver.SaveEverything();
            AddObject(scene, "Second Tree");
            UnsavedWorkSaver.SaveEverything();

            string[] copies = FindNewCopies();
            Assert.That(copies, Has.Length.EqualTo(1));
            Assert.That(File.Exists(copies[0] + ".meta"), Is.False);
            Assert.That(File.ReadAllText(copies[0]), Does.Contain("First Tree").And.Contain("Second Tree"));
            Assert.That(scene.path, Is.Empty);
            Assert.That(scene.isDirty, Is.True);
        }

        [Test]
        public void SavingAnUntitledSceneDeletesItsRecoveryCopy()
        {
            Scene scene = SceneManager.GetActiveScene();
            AddObject(scene, "Tree");
            UnsavedWorkSaver.SaveEverything();

            EditorSceneManager.SaveScene(scene, ScenePath);

            Assert.That(FindNewCopies(), Is.Empty);
        }

        [Test]
        public void NewUntitledSceneKeepsTheCopyOfThePreviousOne()
        {
            AddObject(SceneManager.GetActiveScene(), "Tree");
            UnsavedWorkSaver.SaveEverything();
            string firstCopy = FindNewCopies().Single();
            string movedCopy = firstCopy.Replace("Untitled", "Untitled Earlier");
            Scene secondScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            File.Move(firstCopy, movedCopy);
            AddObject(secondScene, "Rock");
            UnsavedWorkSaver.SaveEverything();

            Assert.That(FindNewCopies(), Has.Length.EqualTo(2));
            Assert.That(File.ReadAllText(movedCopy), Does.Contain("Tree").And.Not.Contain("Rock"));
        }

        [Test]
        public void RecoveredSceneCanBeAddedToTheProject()
        {
            AddObject(SceneManager.GetActiveScene(), "Tree");
            UnsavedWorkSaver.SaveEverything();
            string copyPath = FindNewCopies().Single();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);

            UnsavedSceneCopies.AddToProject(copyPath, ScenePath);

            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(ScenePath));
            Assert.That(GameObject.Find("Tree"), Is.Not.Null);
            Assert.That(File.Exists(copyPath), Is.False);
        }

        [Test]
        public void QuittingWithoutSavingASceneKeepsACopyAndSavesAssets()
        {
            Material material = CreateMaterial();
            Scene scene = CreateSavedScene();
            AddObject(scene, "New Lamp");
            ChangeRenderQueue(material, 2345);

            UnsavedWorkSaver.SaveAssetsAndCopyUnsavedScenes();

            Assert.That(File.ReadAllText(ScenePath), Does.Not.Contain("New Lamp"));
            Assert.That(File.ReadAllText(FindNewCopies().Single()), Does.Contain("New Lamp"));
            Assert.That(File.ReadAllText(MaterialPath), Does.Contain("2345"));
        }

        [Test]
        public void ReadOnlySceneGetsARecoveryCopyInstead()
        {
            Scene scene = CreateSavedScene();
            File.SetAttributes(ScenePath, FileAttributes.ReadOnly);
            AddObject(scene, "New Lamp");
            LogAssert.Expect(LogType.Warning, new Regex("is read-only"));

            UnsavedWorkSaver.SaveEverything();

            Assert.That(File.ReadAllText(ScenePath), Does.Not.Contain("New Lamp"));
            Assert.That(File.GetAttributes(ScenePath) & FileAttributes.ReadOnly, Is.EqualTo(FileAttributes.ReadOnly));
            Assert.That(File.ReadAllText(FindNewCopies().Single()), Does.Contain("New Lamp"));
        }

        [Test]
        public void AnimationPreviewIsNotSavedIntoTheScene()
        {
            Scene scene = CreateSavedScene();
            string sceneBeforePreview = File.ReadAllText(ScenePath);
            AnimationMode.StartAnimationMode();
            try
            {
                AddObject(scene, "Previewed Pose");
                UnsavedWorkSaver.SaveEverything();
            }
            finally
            {
                AnimationMode.StopAnimationMode();
            }

            Assert.That(File.ReadAllText(ScenePath), Is.EqualTo(sceneBeforePreview));
            Assert.That(FindNewCopies(), Has.Length.EqualTo(1));

            UnsavedWorkSaver.SaveEverything();

            Assert.That(File.ReadAllText(ScenePath), Does.Contain("Previewed Pose"));
            Assert.That(FindNewCopies(), Is.Empty);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ChangedAssetIsSaved(bool isInPlayMode)
        {
            Material material = CreateMaterial();
            ChangeRenderQueue(material, 2345);

            if (isInPlayMode)
                UnsavedWorkSaver.SaveAssetsInPlayMode();
            else
                UnsavedWorkSaver.SaveEverything();

            Assert.That(File.ReadAllText(MaterialPath), Does.Contain("2345"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ReadOnlyAssetIsLeftUnsaved(bool isInPlayMode)
        {
            Material material = CreateMaterial();
            ChangeRenderQueue(material, 1234);
            UnsavedWorkSaver.SaveEverything();
            File.SetAttributes(MaterialPath, FileAttributes.ReadOnly);
            ChangeRenderQueue(material, 2345);
            LogAssert.Expect(LogType.Warning, new Regex("is read-only"));

            if (isInPlayMode)
                UnsavedWorkSaver.SaveAssetsInPlayMode();
            else
                UnsavedWorkSaver.SaveEverything();
            UnsavedWorkSaver.SaveEverything();

            Assert.That(File.ReadAllText(MaterialPath), Does.Not.Contain("2345"));
            Assert.That(File.GetAttributes(MaterialPath) & FileAttributes.ReadOnly, Is.EqualTo(FileAttributes.ReadOnly));
            Assert.That(EditorUtility.IsDirty(material), Is.True);
        }

        [Test]
        public void ProjectSettingsAreSavedOnlyOutsidePlayMode()
        {
            string settingsBeforeTest = File.ReadAllText(TagManagerPath);
            SerializedObject tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath(TagManagerPath)[0]);
            SerializedProperty tags = tagManager.FindProperty("tags");
            tags.InsertArrayElementAtIndex(tags.arraySize);
            tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = "SaveRescueTestTag";
            tagManager.ApplyModifiedProperties();
            try
            {
                UnsavedWorkSaver.SaveAssetsInPlayMode();
                Assert.That(File.ReadAllText(TagManagerPath), Is.EqualTo(settingsBeforeTest));

                UnsavedWorkSaver.SaveEverything();
                Assert.That(File.ReadAllText(TagManagerPath), Does.Contain("SaveRescueTestTag"));
            }
            finally
            {
                tags.DeleteArrayElementAtIndex(tags.arraySize - 1);
                tagManager.ApplyModifiedProperties();
                AssetDatabase.SaveAssets();
            }
        }

        [Test]
        public void PrefabOpenInPrefabModeIsSavedAndStaysOpen()
        {
            GameObject chair = new GameObject("Chair");
            PrefabUtility.SaveAsPrefabAsset(chair, PrefabPath);
            PrefabStage prefabStage = PrefabStageUtility.OpenPrefab(PrefabPath);
            GameObject contentsRoot = prefabStage.prefabContentsRoot;
            new GameObject("New Cushion").transform.SetParent(contentsRoot.transform);
            EditorSceneManager.MarkSceneDirty(prefabStage.scene);

            UnsavedWorkSaver.SaveEverything();

            Assert.That(File.ReadAllText(PrefabPath), Does.Contain("New Cushion"));
            Assert.That(prefabStage.scene.isDirty, Is.False);
            Assert.That(PrefabStageUtility.GetCurrentPrefabStage(), Is.EqualTo(prefabStage));
            Assert.That(contentsRoot != null, Is.True);
        }

        [Test]
        public void GeneratedGlyphsStayInMemoryAndOutOfTheFile([Values] bool isTextMeshPro, [Values] bool isInPlayMode)
        {
            Object font = CreateFont(isTextMeshPro);
            Material material = CreateMaterial();
            string fileBeforeGlyphs = File.ReadAllText(FontPath);
            AddCharacters(font, "abcd");
            bool wasMarkedAsChanged = IsMarkedAsChanged(FontPath);
            ChangeRenderQueue(material, 2345);

            if (isInPlayMode)
                UnsavedWorkSaver.SaveAssetsInPlayMode();
            else
                UnsavedWorkSaver.SaveEverything();

            Assert.That(File.ReadAllText(FontPath), Is.EqualTo(fileBeforeGlyphs));
            Assert.That(CountCharacters(font), Is.EqualTo(4));
            Assert.That(IsMarkedAsChanged(FontPath), Is.EqualTo(wasMarkedAsChanged));
            Assert.That(File.ReadAllText(MaterialPath), Does.Contain("2345"));
        }

        [UnityTest]
        public IEnumerator DynamicFontEditedInTheInspectorIsSaved([Values] bool isTextMeshPro)
        {
            Object font = CreateFont(isTextMeshPro);
            AddCharacters(font, "abcd");
            SerializedObject serializedFont = new SerializedObject(font);
            serializedFont.FindProperty("m_FaceInfo.m_LineHeight").floatValue = 98.5f;
            serializedFont.ApplyModifiedProperties();
            yield return null;
            yield return null;

            UnsavedWorkSaver.SaveEverything();

            Assert.That(File.ReadAllText(FontPath), Does.Contain("m_LineHeight: 98.5"));
        }

        private Scene CreateSavedScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            EditorSceneManager.SaveScene(scene, ScenePath);
            return scene;
        }

        private static void AddObject(Scene scene, string objectName)
        {
            SceneManager.MoveGameObjectToScene(new GameObject(objectName), scene);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private Material CreateMaterial()
        {
            Material material = new Material(Shader.Find("Hidden/InternalErrorShader"));
            AssetDatabase.CreateAsset(material, MaterialPath);
            AssetDatabase.SaveAssets();
            return material;
        }

        private static void ChangeRenderQueue(Material material, int renderQueue)
        {
            material.renderQueue = renderQueue;
            EditorUtility.SetDirty(material);
        }

        private string[] FindNewCopies() => UnsavedSceneCopies.FindPaths().Except(_copiesBeforeTest).ToArray();

        private Object CreateFont(bool isTextMeshPro)
        {
            Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(TestFontPath);
            if (!isTextMeshPro)
            {
                TextCoreFontAsset textCoreFont = TextCoreFontAsset.CreateFontAsset(sourceFont, 16, 2, GlyphRenderMode.SDFAA, 64, 64);
                CreateFontFile(textCoreFont, textCoreFont.atlasTexture, textCoreFont.material);
                return textCoreFont;
            }

            if (TMP_Settings.instance == null)
                Assert.Ignore("Import TMP Essential Resources to run the TextMeshPro cases.");

            TMP_FontAsset tmpFont = TMP_FontAsset.CreateFontAsset(sourceFont, 16, 2, GlyphRenderMode.SDFAA, 64, 64);
            CreateFontFile(tmpFont, tmpFont.atlasTexture, tmpFont.material);
            return tmpFont;
        }

        private void CreateFontFile(Object font, Texture2D atlas, Material material)
        {
            font.hideFlags = HideFlags.None;
            atlas.hideFlags = HideFlags.None;
            material.hideFlags = HideFlags.None;
            AssetDatabase.CreateAsset(font, FontPath);
            AssetDatabase.AddObjectToAsset(atlas, font);
            AssetDatabase.AddObjectToAsset(material, font);
            SerializedObject serializedFont = new SerializedObject(font);
            serializedFont.FindProperty("m_ClearDynamicDataOnBuild").boolValue = true;
            serializedFont.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        private static void AddCharacters(Object font, string characters)
        {
            bool areAdded = font is TMP_FontAsset tmpFont ? tmpFont.TryAddCharacters(characters) : ((TextCoreFontAsset)font).TryAddCharacters(characters);
            Assert.That(areAdded, Is.True);
        }

        private static bool IsMarkedAsChanged(string path) => AssetDatabase.LoadAllAssetsAtPath(path).Any(EditorUtility.IsDirty);

        private static int CountCharacters(Object font) =>
            new SerializedObject(font).FindProperty("m_CharacterTable").arraySize;
    }
}
