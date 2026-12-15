using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace SlotMachineGame.Editor
{
    /// <summary>
    /// Editor helper for Step 3: generates the 4 SymbolData assets, creates SymbolItem.prefab,
    /// attaches ReelController to each reel window, and wires the Step 3 scroll test harness.
    /// </summary>
    public static class SlotMachineStep3SetupTool
    {
        private const string SpritesFolder = "Assets/Sprites";
        private const string PrefabsFolder = "Assets/Prefabs";
        private const string SymbolsFolder = "Assets/Prefabs/Symbols";
        private const string SymbolPrefabPath = "Assets/Prefabs/SymbolItem.prefab";

        private const string ReelsContainerPath = "SlotMachineCanvas/SlotMachineContainer/ReelsContainer";
        private const string LeverButtonPath = "SlotMachineCanvas/SlotMachineContainer/LeverPullButton";

        [MenuItem("Tools/Slot Machine/Step 3: Setup SymbolData, Prefab & Reel Strips", false, 2)]
        public static void RunStep3Setup()
        {
            EnsureFolder(PrefabsFolder);
            EnsureFolder(SymbolsFolder);

            List<SymbolData> symbolAssets = CreateOrUpdateSymbolAssets();
            if (symbolAssets.Count == 0)
            {
                EditorUtility.DisplayDialog(
                    "Sprites Missing",
                    "Could not load slot-symbol1..4.png from Assets/Sprites/. Please run Step 2 first.",
                    "OK");
                return;
            }

            Image symbolPrefab = CreateOrUpdateSymbolPrefab(symbolAssets[0].Sprite);
            if (!WireSceneReels(symbolAssets, symbolPrefab))
            {
                return;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("[SlotMachineStep3] SymbolData assets, SymbolItem.prefab, and ReelControllers wired! Press Ctrl+S to save.");
        }

        private static List<SymbolData> CreateOrUpdateSymbolAssets()
        {
            var definitions = new (string fileName, SymbolType type, string displayName, string spriteFile, int multiplier)[]
            {
                ("Symbol_Seven.asset",  SymbolType.Seven,  "Lucky 7",     "slot-symbol1.png", 10),
                ("Symbol_Cherry.asset", SymbolType.Cherry, "Cherry",      "slot-symbol2.png", 3),
                ("Symbol_Bell.asset",   SymbolType.Bell,   "Golden Bell", "slot-symbol3.png", 5),
                ("Symbol_Bar.asset",    SymbolType.Bar,    "Triple BAR",  "slot-symbol4.png", 7)
            };

            var results = new List<SymbolData>(definitions.Length);

            foreach (var def in definitions)
            {
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{SpritesFolder}/{def.spriteFile}");
                if (sprite == null)
                {
                    Debug.LogWarning($"[SlotMachineStep3] Missing sprite {SpritesFolder}/{def.spriteFile}");
                    continue;
                }

                string assetPath = $"{SymbolsFolder}/{def.fileName}";
                SymbolData asset = AssetDatabase.LoadAssetAtPath<SymbolData>(assetPath);
                if (asset == null)
                {
                    asset = ScriptableObject.CreateInstance<SymbolData>();
                    AssetDatabase.CreateAsset(asset, assetPath);
                }

                SerializedObject so = new SerializedObject(asset);
                so.FindProperty("symbolType").enumValueIndex = (int)def.type;
                so.FindProperty("displayName").stringValue = def.displayName;
                so.FindProperty("sprite").objectReferenceValue = sprite;
                so.FindProperty("basePayoutMultiplier").intValue = def.multiplier;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);

                results.Add(asset);
            }

            return results;
        }

        private static Image CreateOrUpdateSymbolPrefab(Sprite defaultSprite)
        {
            GameObject tempGo = new GameObject("SymbolItem");
            RectTransform rt = tempGo.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(66f, 66f);

            Image img = tempGo.AddComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.sprite = defaultSprite;

            PrefabUtility.SaveAsPrefabAsset(tempGo, SymbolPrefabPath);
            Object.DestroyImmediate(tempGo);

            return AssetDatabase.LoadAssetAtPath<Image>(SymbolPrefabPath);
        }

        private static bool WireSceneReels(List<SymbolData> symbolAssets, Image symbolPrefab)
        {
            GameObject reelsContainer = GameObject.Find(ReelsContainerPath);
            GameObject leverButtonGo = GameObject.Find(LeverButtonPath);

            if (reelsContainer == null || leverButtonGo == null)
            {
                EditorUtility.DisplayDialog(
                    "Step 2 Scene Layout Not Found",
                    "Could not find SlotMachineCanvas/SlotMachineContainer/ReelsContainer or LeverPullButton.\n\n" +
                    "Please run 'Tools -> Slot Machine -> Step 2: Configure Sprites & Build Scene Layout' first.",
                    "OK");
                return false;
            }

            Button leverButton = leverButtonGo.GetComponent<Button>();
            var controllers = new ReelController[3];

            for (int i = 0; i < 3; i++)
            {
                Transform reelWindow = reelsContainer.transform.Find($"ReelWindow_{i}");
                if (reelWindow == null)
                {
                    Debug.LogError($"[SlotMachineStep3] Missing ReelWindow_{i} under {ReelsContainerPath}.");
                    return false;
                }

                Transform stripTransform = reelWindow.Find("ReelStrip");
                if (stripTransform == null)
                {
                    Debug.LogError($"[SlotMachineStep3] Missing ReelStrip child under ReelWindow_{i}.");
                    return false;
                }

                ReelController controller = reelWindow.GetComponent<ReelController>();
                if (controller == null)
                {
                    controller = Undo.AddComponent<ReelController>(reelWindow.gameObject);
                }

                SerializedObject so = new SerializedObject(controller);
                so.FindProperty("reelStrip").objectReferenceValue = stripTransform.GetComponent<RectTransform>();
                so.FindProperty("symbolItemPrefab").objectReferenceValue = symbolPrefab;
                so.FindProperty("visibleRowCount").intValue = 3;
                so.FindProperty("bufferPerSide").intValue = 1;
                so.FindProperty("rowSpacing").floatValue = 70f;
                so.FindProperty("scrollSpeed").floatValue = 900f;
                so.FindProperty("startingSymbolOffset").intValue = i;

                SerializedProperty symbolsProp = so.FindProperty("availableSymbols");
                symbolsProp.arraySize = symbolAssets.Count;
                for (int s = 0; s < symbolAssets.Count; s++)
                {
                    symbolsProp.GetArrayElementAtIndex(s).objectReferenceValue = symbolAssets[s];
                }

                so.ApplyModifiedProperties();
                controllers[i] = controller;
            }

            ReelScrollTester tester = reelsContainer.GetComponent<ReelScrollTester>();
            if (tester == null)
            {
                tester = Undo.AddComponent<ReelScrollTester>(reelsContainer);
            }

            SerializedObject testerSo = new SerializedObject(tester);
            SerializedProperty reelsProp = testerSo.FindProperty("reels");
            reelsProp.arraySize = controllers.Length;
            for (int i = 0; i < controllers.Length; i++)
            {
                reelsProp.GetArrayElementAtIndex(i).objectReferenceValue = controllers[i];
            }
            testerSo.FindProperty("leverPullButton").objectReferenceValue = leverButton;
            testerSo.ApplyModifiedProperties();

            Selection.activeGameObject = reelsContainer;
            return true;
        }

        private static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath))
            {
                return;
            }

            int lastSlash = folderPath.LastIndexOf('/');
            string parent = folderPath.Substring(0, lastSlash);
            string child = folderPath.Substring(lastSlash + 1);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, child);
        }
    }
}
