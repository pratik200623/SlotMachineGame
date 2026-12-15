using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SlotMachineGame.Editor
{
    /// <summary>
    /// Editor helper for Step 5: populates default weighted RNG entries
    /// (Cherry=40, Bell=30, Bar=20, Seven=10) on SlotMachineController and updates settle parameters.
    /// </summary>
    public static class SlotMachineStep5SetupTool
    {
        private const string SymbolsFolder = "Assets/Prefabs/Symbols";
        private const string MachineContainerPath = "SlotMachineCanvas/SlotMachineContainer";
        private const string ReelsContainerPath = "SlotMachineCanvas/SlotMachineContainer/ReelsContainer";

        [MenuItem("Tools/Slot Machine/Step 5: Setup RNG & Controlled Stops", false, 4)]
        public static void RunStep5Setup()
        {
            GameObject machineContainer = GameObject.Find(MachineContainerPath);
            GameObject reelsContainer = GameObject.Find(ReelsContainerPath);

            if (machineContainer == null || reelsContainer == null)
            {
                EditorUtility.DisplayDialog(
                    "Scene Layout Missing",
                    "Could not find SlotMachineCanvas/SlotMachineContainer or ReelsContainer.\n\n" +
                    "Please make sure Steps 2–4 are set up in the active scene.",
                    "OK");
                return;
            }

            SlotMachineController controller = machineContainer.GetComponent<SlotMachineController>();
            if (controller == null)
            {
                EditorUtility.DisplayDialog(
                    "SlotMachineController Missing",
                    "Could not find SlotMachineController on SlotMachineContainer.\n\n" +
                    "Please run Step 4 setup first.",
                    "OK");
                return;
            }

            var weightedEntries = new (string assetName, int weight)[]
            {
                ("Symbol_Cherry.asset", 40),
                ("Symbol_Bell.asset",   30),
                ("Symbol_Bar.asset",    20),
                ("Symbol_Seven.asset",  10)
            };

            SymbolData sevenAsset = AssetDatabase.LoadAssetAtPath<SymbolData>($"{SymbolsFolder}/Symbol_Seven.asset");

            SerializedObject mcSo = new SerializedObject(controller);
            SerializedProperty rngProp = mcSo.FindProperty("slotRng");
            SerializedProperty weightsProp = rngProp.FindPropertyRelative("symbolWeights");
            weightsProp.arraySize = weightedEntries.Length;

            for (int i = 0; i < weightedEntries.Length; i++)
            {
                string path = $"{SymbolsFolder}/{weightedEntries[i].assetName}";
                SymbolData symbol = AssetDatabase.LoadAssetAtPath<SymbolData>(path);
                if (symbol == null)
                {
                    Debug.LogWarning($"[SlotMachineStep5] Missing SymbolData asset at {path}");
                }

                SerializedProperty entryProp = weightsProp.GetArrayElementAtIndex(i);
                entryProp.FindPropertyRelative("symbol").objectReferenceValue = symbol;
                entryProp.FindPropertyRelative("weight").intValue = weightedEntries[i].weight;
            }

            rngProp.FindPropertyRelative("forceAllSameSymbol").boolValue = false;
            rngProp.FindPropertyRelative("forcedSymbol").objectReferenceValue = sevenAsset;
            mcSo.ApplyModifiedProperties();

            // Sync updated settle timing on ReelControllers so target landing velocity matches steady speed.
            for (int i = 0; i < 3; i++)
            {
                Transform reelWindow = reelsContainer.transform.Find($"ReelWindow_{i}");
                ReelController rc = reelWindow != null ? reelWindow.GetComponent<ReelController>() : null;
                if (rc == null)
                {
                    continue;
                }

                SerializedObject rcSo = new SerializedObject(rc);
                rcSo.FindProperty("scrollSpeed").floatValue = 1150f;
                rcSo.FindProperty("accelDuration").floatValue = 0.22f;
                rcSo.FindProperty("settleDuration").floatValue = 0.65f;
                rcSo.FindProperty("overshootStrength").floatValue = 1.45f;
                rcSo.ApplyModifiedProperties();
            }

            EditorUtility.SetDirty(controller);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Selection.activeGameObject = machineContainer;

            Debug.Log("[SlotMachineStep5] Weighted RNG (Cherry=40, Bell=30, Bar=20, Seven=10) configured! Press Ctrl+S to save.");
        }
    }
}
