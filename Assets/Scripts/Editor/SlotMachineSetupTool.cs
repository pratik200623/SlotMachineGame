using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace SlotMachineGame.Editor
{
    /// <summary>
    /// Editor helper for Step 2: configures 2D Sprite import settings and builds
    /// the static 1920x1080 Slot Machine UI layout in the active scene.
    /// </summary>
    public static class SlotMachineSetupTool
    {
        private const string SpritesFolder = "Assets/Sprites";
        private const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
        private const string CanvasName = "SlotMachineCanvas";

        private static readonly string[] PixelArtSingleSprites =
        {
            "slot-machine1.png",
            "slot-machine2.png",
            "slot-machine3.png",
            "slot-machine4.png",
            "slot-machine5.png",
            "slot-symbol1.png",
            "slot-symbol2.png",
            "slot-symbol3.png",
            "slot-symbol4.png"
        };

        private static readonly string[] SmoothSingleSprites =
        {
            "bg_gradient.png",
            "popup.png",
            "slot_machine_Middle_box.png"
        };

        private static readonly string[] ButtonSheetSprites =
        {
            "Yes_No_Btn.png",
            "slot_machine_buttons-02.png",
            "slot_machine_buttons-03.png",
            "slot_machine_buttons-04.png"
        };

        [MenuItem("Tools/Slot Machine/Step 2: Configure Sprites & Build Scene Layout", false, 1)]
        public static void RunFullStep2Setup()
        {
            ConfigureSpriteImportSettings();

            if (!EnsureTmpEssentialsImported())
            {
                return;
            }

            BuildStaticSceneLayout();
        }

        [MenuItem("Tools/Slot Machine/1. Configure Sprite Import Settings Only", false, 20)]
        public static void ConfigureSpriteImportSettings()
        {
            int updatedCount = 0;

            foreach (string fileName in PixelArtSingleSprites)
            {
                if (ConfigureTextureImporter(fileName, SpriteImportMode.Single, FilterMode.Point))
                {
                    updatedCount++;
                }
            }

            foreach (string fileName in SmoothSingleSprites)
            {
                if (ConfigureTextureImporter(fileName, SpriteImportMode.Single, FilterMode.Bilinear))
                {
                    updatedCount++;
                }
            }

            foreach (string fileName in ButtonSheetSprites)
            {
                // Preserve Multiple mode and existing Sprite Editor slices.
                if (ConfigureTextureImporter(fileName, SpriteImportMode.Multiple, FilterMode.Bilinear))
                {
                    updatedCount++;
                }
            }

            AssetDatabase.Refresh();
            Debug.Log($"[SlotMachineSetup] Configured import settings on {updatedCount} sprites in {SpritesFolder}.");
        }

        [MenuItem("Tools/Slot Machine/2. Build Static Scene Layout Only", false, 21)]
        public static void BuildStaticSceneLayout()
        {
            if (!EnsureTmpEssentialsImported())
            {
                return;
            }

            EnsureEventSystem();

            GameObject existingCanvas = GameObject.Find(CanvasName);
            if (existingCanvas != null)
            {
                Undo.DestroyObjectImmediate(existingCanvas);
            }

            GameObject canvasGo = CreateCanvasRoot();
            Undo.RegisterCreatedObjectUndo(canvasGo, "Build Slot Machine Static Layout");

            CreateBackground(canvasGo.transform);
            CreateSlotMachine(canvasGo.transform);
            CreateBottomHudBar(canvasGo.transform);
            CreateWinPopup(canvasGo.transform);

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Selection.activeGameObject = canvasGo;
            Debug.Log("[SlotMachineSetup] Built static 1920x1080 Slot Machine layout. Press Ctrl+S to save the scene.");
        }

        private static bool ConfigureTextureImporter(string fileName, SpriteImportMode targetMode, FilterMode filterMode)
        {
            string assetPath = $"{SpritesFolder}/{fileName}";
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                Debug.LogWarning($"[SlotMachineSetup] Missing sprite at {assetPath}");
                return false;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.filterMode = filterMode;
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            if (targetMode == SpriteImportMode.Single)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
            }
            else if (importer.spriteImportMode != SpriteImportMode.Multiple)
            {
                importer.spriteImportMode = SpriteImportMode.Multiple;
            }

            importer.SaveAndReimport();
            return true;
        }

        private static bool EnsureTmpEssentialsImported()
        {
            if (File.Exists(TmpSettingsPath) && TMP_Settings.defaultFontAsset != null)
            {
                return true;
            }

            EditorUtility.DisplayDialog(
                "Import TMP Essentials First",
                "TextMeshPro Essential Resources are not imported yet.\n\n" +
                "1. Click OK to open the TMP Importer.\n" +
                "2. Click 'Import TMP Essentials' and close that window.\n" +
                "3. Run 'Tools -> Slot Machine -> Step 2: Configure Sprites & Build Scene Layout' again.",
                "Open TMP Importer");

            EditorApplication.ExecuteMenuItem("Window/TextMeshPro/Import TMP Essential Resources");
            return false;
        }

        private static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindFirstObjectByType<EventSystem>() != null)
            {
                return;
            }

            GameObject esGo = new GameObject("EventSystem");
            Undo.RegisterCreatedObjectUndo(esGo, "Create EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();
        }

        private static GameObject CreateCanvasRoot()
        {
            GameObject canvasGo = new GameObject(CanvasName);
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = false;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();
            return canvasGo;
        }

        private static void CreateBackground(Transform parent)
        {
            Image bg = CreateImage("Background", parent, LoadSingleSprite("bg_gradient.png"));
            StretchFull(bg.rectTransform);
            bg.raycastTarget = false;
        }

        private static void CreateSlotMachine(Transform parent)
        {
            // Machine art is 816x624; scaling by 1.32 fits 1920x1080 cleanly while keeping 1:1 pixel coords inside.
            RectTransform machineRoot = CreateRect("SlotMachineContainer", parent, new Vector2(0f, 65f), new Vector2(816f, 624f));
            machineRoot.localScale = new Vector3(1.32f, 1.32f, 1f);

            // 1. Reel glass shading behind symbols
            Image reelsBackdrop = CreateImage("ReelsBackdrop", machineRoot, LoadSingleSprite("slot-machine5.png"));
            StretchFull(reelsBackdrop.rectTransform);
            reelsBackdrop.raycastTarget = false;

            // 2. Three masked reel windows (measured directly from slot-machine5.png: 108x210 each)
            RectTransform reelsContainer = CreateRect("ReelsContainer", machineRoot, Vector2.zero, Vector2.zero);
            StretchFull(reelsContainer);

            Sprite symSeven = LoadSingleSprite("slot-symbol1.png");
            Sprite symCherry = LoadSingleSprite("slot-symbol2.png");
            Sprite symBell = LoadSingleSprite("slot-symbol3.png");
            Sprite symBar = LoadSingleSprite("slot-symbol4.png");

            Sprite[][] placeholderGrid =
            {
                new[] { symCherry, symSeven, symBell },
                new[] { symBell,   symSeven, symBar },
                new[] { symBar,    symSeven, symCherry }
            };

            float[] reelCenterX = { -125.5f, 4.5f, 134.5f };
            const float reelCenterY = -38.5f;
            Vector2 reelWindowSize = new Vector2(108f, 210f);

            for (int r = 0; r < 3; r++)
            {
                RectTransform reelWindow = CreateRect($"ReelWindow_{r}", reelsContainer, new Vector2(reelCenterX[r], reelCenterY), reelWindowSize);
                reelWindow.gameObject.AddComponent<RectMask2D>();

                RectTransform reelStrip = CreateRect("ReelStrip", reelWindow, Vector2.zero, reelWindowSize);
                float[] rowOffsetsY = { 70f, 0f, -70f };

                for (int row = 0; row < 3; row++)
                {
                    Image symImg = CreateImage($"Symbol_{row}", reelStrip, placeholderGrid[r][row]);
                    symImg.rectTransform.anchoredPosition = new Vector2(0f, rowOffsetsY[row]);
                    symImg.rectTransform.sizeDelta = new Vector2(66f, 66f);
                    symImg.preserveAspect = true;
                    symImg.raycastTarget = false;
                }
            }

            // 3. Machine body overlay with transparent reel windows
            Image machineBody = CreateImage("MachineBodyFrame", machineRoot, LoadSingleSprite("slot-machine4.png"));
            StretchFull(machineBody.rectTransform);
            machineBody.raycastTarget = false;

            // 4. Lever visual aligned pixel-for-pixel + invisible clickable hit area over the handle
            Image leverVisual = CreateImage("LeverVisual", machineRoot, LoadSingleSprite("slot-machine2.png"));
            StretchFull(leverVisual.rectTransform);
            leverVisual.raycastTarget = false;

            CreateInvisibleButton("LeverPullButton", machineRoot, new Vector2(310.5f, -118.5f), new Vector2(110f, 290f));
        }

        private static void CreateBottomHudBar(Transform parent)
        {
            RectTransform bottomBar = CreateRect("BottomHudBar", parent, new Vector2(0f, -445f), new Vector2(1420f, 150f));
            Sprite boxSprite = LoadSingleSprite("slot_machine_Middle_box.png");

            // Balance panel (left)
            CreateInfoPanel("BalancePanel", bottomBar, boxSprite, new Vector2(-510f, 0f), new Vector2(380f, 140f),
                "BALANCE", "BalanceText", "1000 G");

            // Bet selector panel (center)
            Image betBox = CreateImage("BetPanel", bottomBar, boxSprite);
            betBox.rectTransform.anchoredPosition = new Vector2(0f, 0f);
            betBox.rectTransform.sizeDelta = new Vector2(560f, 140f);

            List<Sprite> leftArrowSprites = LoadSpriteSheet("slot_machine_buttons-04.png");
            List<Sprite> rightArrowSprites = LoadSpriteSheet("slot_machine_buttons-03.png");

            CreateSpriteSwapButton("BetDecreaseButton", betBox.transform, new Vector2(-215f, 0f), new Vector2(72f, 72f), leftArrowSprites);
            CreateSpriteSwapButton("BetIncreaseButton", betBox.transform, new Vector2(215f, 0f), new Vector2(72f, 72f), rightArrowSprites);

            CreateTmpText("BetText", betBox.transform, "BET: 10 G", 28f, FontStyles.Bold,
                new Color(1f, 0.85f, 0.35f), new Vector2(0f, 26f), new Vector2(320f, 38f));

            CreateBetPresetPill("Bet10Button", betBox.transform, "10G", new Vector2(-106f, -24f), true);
            CreateBetPresetPill("Bet50Button", betBox.transform, "50G", new Vector2(0f, -24f), false);
            CreateBetPresetPill("Bet100Button", betBox.transform, "100G", new Vector2(106f, -24f), false);

            // Win panel (right)
            CreateInfoPanel("WinPanel", bottomBar, boxSprite, new Vector2(510f, 0f), new Vector2(380f, 140f),
                "WIN", "WinText", "0 G");
        }

        private static void CreateInfoPanel(
            string panelName,
            Transform parent,
            Sprite bgSprite,
            Vector2 position,
            Vector2 size,
            string title,
            string valueObjectName,
            string defaultValue)
        {
            Image panel = CreateImage(panelName, parent, bgSprite);
            panel.rectTransform.anchoredPosition = position;
            panel.rectTransform.sizeDelta = size;
            panel.raycastTarget = false;

            CreateTmpText("TitleText", panel.transform, title, 22f, FontStyles.Bold,
                new Color(1f, 0.85f, 0.35f), new Vector2(0f, 28f), new Vector2(size.x - 40f, 34f));

            CreateTmpText(valueObjectName, panel.transform, defaultValue, 38f, FontStyles.Bold,
                Color.white, new Vector2(0f, -16f), new Vector2(size.x - 40f, 52f));
        }

        private static void CreateBetPresetPill(string name, Transform parent, string label, Vector2 position, bool isSelected)
        {
            GameObject btnGo = new GameObject(name);
            RectTransform rt = btnGo.AddComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchoredPosition = position;
            rt.sizeDelta = new Vector2(92f, 36f);

            Image img = btnGo.AddComponent<Image>();
            img.color = isSelected ? new Color(0.95f, 0.65f, 0.12f, 1f) : new Color(0.18f, 0.14f, 0.36f, 0.95f);

            Button btn = btnGo.AddComponent<Button>();
            btn.targetGraphic = img;

            CreateTmpText("Label", btnGo.transform, label, 20f, FontStyles.Bold,
                isSelected ? Color.black : Color.white, Vector2.zero, new Vector2(88f, 32f));
        }

        private static void CreateWinPopup(Transform parent)
        {
            GameObject overlayGo = new GameObject("WinPopupOverlay");
            RectTransform overlayRt = overlayGo.AddComponent<RectTransform>();
            overlayRt.SetParent(parent, false);
            StretchFull(overlayRt);

            Image overlayDim = overlayGo.AddComponent<Image>();
            overlayDim.color = new Color(0f, 0f, 0f, 0.65f);

            Image popupPanel = CreateImage("WinPopupPanel", overlayGo.transform, LoadSingleSprite("popup.png"));
            popupPanel.rectTransform.anchoredPosition = Vector2.zero;
            popupPanel.rectTransform.sizeDelta = new Vector2(900f, 454f);
            popupPanel.preserveAspect = true;

            CreateTmpText("WinPopupTitleText", popupPanel.transform, "BIG WIN!", 58f, FontStyles.Bold,
                new Color(1f, 0.84f, 0.25f), new Vector2(0f, 118f), new Vector2(700f, 75f));

            CreateTmpText("WinPopupMessageText", popupPanel.transform, "YOU WON 500 G!\nPlay again?", 34f, FontStyles.Normal,
                Color.white, new Vector2(0f, 15f), new Vector2(720f, 110f));

            List<Sprite> closeSprites = LoadSpriteSheet("slot_machine_buttons-02.png");
            CreateSpriteSwapButton("PopupCloseButton", popupPanel.transform, new Vector2(395f, 172f), new Vector2(68f, 68f), closeSprites);

            // Yes_No_Btn.png slices: 0=YesNormal, 1=NoNormal, 2=YesHover, 3=NoHover, 4=YesPressed, 5=NoPressed
            List<Sprite> yesNoSprites = LoadSpriteSheet("Yes_No_Btn.png");
            if (yesNoSprites.Count >= 6)
            {
                CreateSpriteSwapButton("PopupYesButton", popupPanel.transform, new Vector2(-155f, -125f), new Vector2(250f, 96f),
                    new List<Sprite> { yesNoSprites[0], yesNoSprites[2], yesNoSprites[4] });

                CreateSpriteSwapButton("PopupNoButton", popupPanel.transform, new Vector2(155f, -125f), new Vector2(250f, 96f),
                    new List<Sprite> { yesNoSprites[1], yesNoSprites[3], yesNoSprites[5] });
            }
            else
            {
                Debug.LogWarning("[SlotMachineSetup] Yes_No_Btn.png expected 6 slices; check Sprite Editor slicing.");
            }

            // Hidden by default per Step 2 requirement
            overlayGo.SetActive(false);
        }

        private static RectTransform CreateRect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            GameObject go = new GameObject(name);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        private static Image CreateImage(string name, Transform parent, Sprite sprite)
        {
            GameObject go = new GameObject(name);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.SetParent(parent, false);

            Image img = go.AddComponent<Image>();
            img.sprite = sprite;
            return img;
        }

        private static void CreateInvisibleButton(string name, Transform parent, Vector2 position, Vector2 size)
        {
            GameObject go = new GameObject(name);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;

            Image hitImg = go.AddComponent<Image>();
            hitImg.color = new Color(1f, 1f, 1f, 0f);

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = hitImg;
            btn.transition = Selectable.Transition.None;
        }

        private static void CreateSpriteSwapButton(string name, Transform parent, Vector2 position, Vector2 size, List<Sprite> stateSprites)
        {
            GameObject go = new GameObject(name);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;

            Image img = go.AddComponent<Image>();
            img.preserveAspect = true;
            if (stateSprites.Count > 0)
            {
                img.sprite = stateSprites[0];
            }

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.SpriteSwap;

            SpriteState ss = btn.spriteState;
            if (stateSprites.Count > 1)
            {
                ss.highlightedSprite = stateSprites[1];
                ss.selectedSprite = stateSprites[1];
            }
            if (stateSprites.Count > 2)
            {
                ss.pressedSprite = stateSprites[2];
            }
            if (stateSprites.Count > 3)
            {
                ss.disabledSprite = stateSprites[3];
            }
            btn.spriteState = ss;
        }

        private static TextMeshProUGUI CreateTmpText(
            string name,
            Transform parent,
            string text,
            float fontSize,
            FontStyles style,
            Color color,
            Vector2 position,
            Vector2 size)
        {
            GameObject go = new GameObject(name);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;

            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static Sprite LoadSingleSprite(string fileName)
        {
            string path = $"{SpritesFolder}/{fileName}";
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
            {
                Debug.LogWarning($"[SlotMachineSetup] Could not load single sprite at {path}");
            }
            return sprite;
        }

        private static List<Sprite> LoadSpriteSheet(string fileName)
        {
            string path = $"{SpritesFolder}/{fileName}";
            List<Sprite> sprites = AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<Sprite>()
                .OrderBy(s =>
                {
                    int idx = s.name.LastIndexOf('_');
                    return idx >= 0 && int.TryParse(s.name.Substring(idx + 1), out int n) ? n : 0;
                })
                .ToList();

            if (sprites.Count == 0)
            {
                Debug.LogWarning($"[SlotMachineSetup] Could not load sprite sheet slices at {path}");
            }
            return sprites;
        }
    }
}
