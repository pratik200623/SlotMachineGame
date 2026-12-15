using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace SlotMachineGame.Editor
{
    /// <summary>
    /// Editor helper for Step 6: sets SymbolData payout multipliers, attaches EconomyManager
    /// and SlotUIManager, and wires all HUD, bet, and popup references in SampleScene.
    /// </summary>
    public static class SlotMachineStep6SetupTool
    {
        private const string SymbolsFolder = "Assets/Prefabs/Symbols";
        private const string CanvasName = "SlotMachineCanvas";

        [MenuItem("Tools/Slot Machine/Step 6: Setup Economy, Win Logic & UI", false, 5)]
        public static void RunStep6Setup()
        {
            UpdateSymbolMultipliers();

            GameObject canvasGo = GameObject.Find(CanvasName);
            if (canvasGo == null)
            {
                EditorUtility.DisplayDialog(
                    "Canvas Not Found",
                    "Could not find SlotMachineCanvas in the active scene.\n\nPlease make sure Steps 2–5 are set up first.",
                    "OK");
                return;
            }

            Transform canvasRoot = canvasGo.transform;
            Transform machineTransform = canvasRoot.Find("SlotMachineContainer");
            if (machineTransform == null)
            {
                EditorUtility.DisplayDialog(
                    "SlotMachineContainer Not Found",
                    "Could not find SlotMachineContainer under SlotMachineCanvas.",
                    "OK");
                return;
            }

            SlotMachineController machineController = machineTransform.GetComponent<SlotMachineController>();
            if (machineController == null)
            {
                EditorUtility.DisplayDialog(
                    "SlotMachineController Missing",
                    "Please run Step 4 and Step 5 setup before Step 6.",
                    "OK");
                return;
            }

            EconomyManager economyManager = machineTransform.GetComponent<EconomyManager>();
            if (economyManager == null)
            {
                economyManager = Undo.AddComponent<EconomyManager>(machineTransform.gameObject);
            }

            ConfigureEconomyDefaults(economyManager);

            SlotUIManager uiManager = canvasGo.GetComponent<SlotUIManager>();
            if (uiManager == null)
            {
                uiManager = Undo.AddComponent<SlotUIManager>(canvasGo);
            }

            if (!WireUiManager(uiManager, economyManager, canvasRoot))
            {
                return;
            }

            WireControllerManagers(machineController, economyManager, uiManager);

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Selection.activeGameObject = machineTransform.gameObject;

            Debug.Log("[SlotMachineStep6] EconomyManager, PaytableEvaluator, and SlotUIManager wired! Press Ctrl+S to save.");
        }

        private static void UpdateSymbolMultipliers()
        {
            var multipliers = new (string fileName, int multiplier)[]
            {
                ("Symbol_Seven.asset",  10),
                ("Symbol_Bar.asset",    6),
                ("Symbol_Bell.asset",   4),
                ("Symbol_Cherry.asset", 3)
            };

            foreach (var item in multipliers)
            {
                string path = $"{SymbolsFolder}/{item.fileName}";
                SymbolData asset = AssetDatabase.LoadAssetAtPath<SymbolData>(path);
                if (asset == null)
                {
                    Debug.LogWarning($"[SlotMachineStep6] Missing SymbolData asset at {path}");
                    continue;
                }

                SerializedObject so = new SerializedObject(asset);
                so.FindProperty("basePayoutMultiplier").intValue = item.multiplier;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
            }
        }

        private static void ConfigureEconomyDefaults(EconomyManager economyManager)
        {
            SerializedObject so = new SerializedObject(economyManager);
            so.FindProperty("startingBalance").intValue = 1000;
            so.FindProperty("defaultBetIndex").intValue = 0;

            SerializedProperty betsProp = so.FindProperty("betOptions");
            betsProp.arraySize = 3;
            betsProp.GetArrayElementAtIndex(0).intValue = 10;
            betsProp.GetArrayElementAtIndex(1).intValue = 50;
            betsProp.GetArrayElementAtIndex(2).intValue = 100;

            so.ApplyModifiedProperties();
        }

        private static bool WireUiManager(SlotUIManager uiManager, EconomyManager economyManager, Transform canvasRoot)
        {
            TextMeshProUGUI balanceText = FindComponent<TextMeshProUGUI>(canvasRoot, "BottomHudBar/BalancePanel/BalanceText");
            TextMeshProUGUI betText = FindComponent<TextMeshProUGUI>(canvasRoot, "BottomHudBar/BetPanel/BetText");
            TextMeshProUGUI winText = FindComponent<TextMeshProUGUI>(canvasRoot, "BottomHudBar/WinPanel/WinText");

            Button betDecreaseBtn = FindComponent<Button>(canvasRoot, "BottomHudBar/BetPanel/BetDecreaseButton");
            Button betIncreaseBtn = FindComponent<Button>(canvasRoot, "BottomHudBar/BetPanel/BetIncreaseButton");
            Button bet10Btn = FindComponent<Button>(canvasRoot, "BottomHudBar/BetPanel/Bet10Button");
            Button bet50Btn = FindComponent<Button>(canvasRoot, "BottomHudBar/BetPanel/Bet50Button");
            Button bet100Btn = FindComponent<Button>(canvasRoot, "BottomHudBar/BetPanel/Bet100Button");

            Transform popupOverlayTf = canvasRoot.Find("WinPopupOverlay");
            TextMeshProUGUI popupTitleText = FindComponent<TextMeshProUGUI>(canvasRoot, "WinPopupOverlay/WinPopupPanel/WinPopupTitleText");
            TextMeshProUGUI popupMsgText = FindComponent<TextMeshProUGUI>(canvasRoot, "WinPopupOverlay/WinPopupPanel/WinPopupMessageText");
            Button popupYesBtn = FindComponent<Button>(canvasRoot, "WinPopupOverlay/WinPopupPanel/PopupYesButton");
            Button popupNoBtn = FindComponent<Button>(canvasRoot, "WinPopupOverlay/WinPopupPanel/PopupNoButton");
            Button popupCloseBtn = FindComponent<Button>(canvasRoot, "WinPopupOverlay/WinPopupPanel/PopupCloseButton");

            if (balanceText == null || betText == null || winText == null || popupOverlayTf == null)
            {
                EditorUtility.DisplayDialog(
                    "HUD Elements Missing",
                    "One or more Step 2 HUD or WinPopupOverlay objects were not found under SlotMachineCanvas.",
                    "OK");
                return false;
            }

            SerializedObject uiSo = new SerializedObject(uiManager);
            uiSo.FindProperty("economyManager").objectReferenceValue = economyManager;

            uiSo.FindProperty("balanceText").objectReferenceValue = balanceText;
            uiSo.FindProperty("betText").objectReferenceValue = betText;
            uiSo.FindProperty("winText").objectReferenceValue = winText;

            uiSo.FindProperty("betDecreaseButton").objectReferenceValue = betDecreaseBtn;
            uiSo.FindProperty("betIncreaseButton").objectReferenceValue = betIncreaseBtn;
            uiSo.FindProperty("bet10Button").objectReferenceValue = bet10Btn;
            uiSo.FindProperty("bet50Button").objectReferenceValue = bet50Btn;
            uiSo.FindProperty("bet100Button").objectReferenceValue = bet100Btn;

            uiSo.FindProperty("winPopupOverlay").objectReferenceValue = popupOverlayTf.gameObject;
            uiSo.FindProperty("winPopupTitleText").objectReferenceValue = popupTitleText;
            uiSo.FindProperty("winPopupMessageText").objectReferenceValue = popupMsgText;
            uiSo.FindProperty("popupYesButton").objectReferenceValue = popupYesBtn;
            uiSo.FindProperty("popupNoButton").objectReferenceValue = popupNoBtn;
            uiSo.FindProperty("popupCloseButton").objectReferenceValue = popupCloseBtn;
            uiSo.ApplyModifiedProperties();

            return true;
        }

        private static void WireControllerManagers(
            SlotMachineController controller,
            EconomyManager economyManager,
            SlotUIManager uiManager)
        {
            SerializedObject mcSo = new SerializedObject(controller);
            mcSo.FindProperty("economyManager").objectReferenceValue = economyManager;
            mcSo.FindProperty("uiManager").objectReferenceValue = uiManager;
            mcSo.ApplyModifiedProperties();
            EditorUtility.SetDirty(controller);
        }

        private static T FindComponent<T>(Transform root, string relativePath) where T : Component
        {
            Transform target = root.Find(relativePath);
            if (target == null)
            {
                Debug.LogWarning($"[SlotMachineStep6] Missing child at {relativePath}");
                return null;
            }
            return target.GetComponent<T>();
        }
    }
}
