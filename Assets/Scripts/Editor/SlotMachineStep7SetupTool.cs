using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace SlotMachineGame.Editor
{
    /// <summary>
    /// Editor helper for Step 7: generates retro arcade WAV SFX in Assets/Sounds/,
    /// creates WinSparkle.png in Assets/UI/, creates MuteButton + PaylineGlowBar + WinBurstLayer,
    /// and wires AudioManager & WinEffectsController across the scene.
    /// </summary>
    public static class SlotMachineStep7SetupTool
    {
        private const int SampleRate = 44100;
        private const string SoundsFolder = "Assets/Sounds";
        private const string UiFolder = "Assets/UI";
        private const string SparkleSpritePath = "Assets/UI/WinSparkle.png";
        private const string CanvasName = "SlotMachineCanvas";

        [MenuItem("Tools/Slot Machine/Step 7: Setup Audio & Visual Polish", false, 6)]
        public static void RunStep7Setup()
        {
            EnsureFolder(SoundsFolder);
            EnsureFolder(UiFolder);

            GenerateAllWavFiles();
            GenerateSparkleSprite();
            AssetDatabase.Refresh();

            ConfigureAudioImporters();
            ConfigureSparkleImporter();
            AssetDatabase.Refresh();

            if (!SetupAndWireScene())
            {
                return;
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("[SlotMachineStep7] Generated 6 WAV SFX in Assets/Sounds/ and wired AudioManager + WinEffectsController! Press Ctrl+S to save.");
        }

        private static void GenerateAllWavFiles()
        {
            WriteWav($"{SoundsFolder}/button_click.wav", GenerateButtonClick());
            WriteWav($"{SoundsFolder}/lever_pull.wav", GenerateLeverPull());
            WriteWav($"{SoundsFolder}/reel_spin.wav", GenerateReelSpinLoop());
            WriteWav($"{SoundsFolder}/reel_stop.wav", GenerateReelStop());
            WriteWav($"{SoundsFolder}/win_small.wav", GenerateSmallWin());
            WriteWav($"{SoundsFolder}/win_big.wav", GenerateBigWin());
        }

        private static float[] GenerateButtonClick()
        {
            float duration = 0.06f;
            int count = Mathf.RoundToInt(SampleRate * duration);
            var samples = new float[count];
            float phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float u = i / (float)count;
                float freq = Mathf.Lerp(950f, 1320f, u);
                phase += 2f * Mathf.PI * freq / SampleRate;

                float env = Mathf.Exp(-u * 6.5f) * FadeEdges(i, count, 60, 120);
                samples[i] = Mathf.Sin(phase) * env * 0.55f;
            }
            return samples;
        }

        private static float[] GenerateLeverPull()
        {
            float duration = 0.28f;
            int count = Mathf.RoundToInt(SampleRate * duration);
            var samples = new float[count];
            float phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float u = i / (float)count;
                float freq = u < 0.35f
                    ? Mathf.Lerp(210f, 95f, u / 0.35f)
                    : Mathf.Lerp(280f, 560f, (u - 0.35f) / 0.65f);

                phase += 2f * Mathf.PI * freq / SampleRate;
                float wave = Mathf.Sin(phase) * 0.7f + Mathf.Sign(Mathf.Sin(phase * 2f)) * 0.12f;

                float clickAccent = u < 0.08f ? (1f - u / 0.08f) * 0.45f : 0f;
                float env = Mathf.Sin(Mathf.PI * u) * 0.6f + clickAccent;
                samples[i] = wave * env * FadeEdges(i, count, 80, 300);
            }
            return samples;
        }

        private static float[] GenerateReelSpinLoop()
        {
            // Exact 0.32s loop with integer cycle frequencies so start and end match seamlessly.
            float duration = 0.32f;
            int count = Mathf.RoundToInt(SampleRate * duration);
            var samples = new float[count];

            const int humCycles = 32; // 100 Hz exact
            const int tickCount = 4;  // 12.5 ticks/sec

            for (int i = 0; i < count; i++)
            {
                float u = i / (float)count;
                float hum = Mathf.Sin(2f * Mathf.PI * humCycles * u) * 0.14f;

                float tickPos = (u * tickCount) % 1f;
                float tickEnv = Mathf.Exp(-tickPos * 22f);
                float tickWave = Mathf.Sin(2f * Mathf.PI * 192f * u) * tickEnv * 0.24f;

                samples[i] = hum + tickWave;
            }
            return samples;
        }

        private static float[] GenerateReelStop()
        {
            float duration = 0.11f;
            int count = Mathf.RoundToInt(SampleRate * duration);
            var samples = new float[count];
            float phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float u = i / (float)count;
                float freq = Mathf.Lerp(170f, 58f, Mathf.Sqrt(u));
                phase += 2f * Mathf.PI * freq / SampleRate;

                float thud = Mathf.Sin(phase) * Mathf.Exp(-u * 6f) * 0.72f;
                float latch = Mathf.Cos(2f * Mathf.PI * 1180f * (i / (float)SampleRate)) * Mathf.Exp(-u * 18f) * 0.28f;
                samples[i] = (thud + latch) * FadeEdges(i, count, 0, 220);
            }
            return samples;
        }

        private static float[] GenerateSmallWin()
        {
            float[] notes = { 523.25f, 659.25f, 783.99f }; // C5, E5, G5
            return SynthesizeArpeggio(notes, 0.14f, 0.50f);
        }

        private static float[] GenerateBigWin()
        {
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.50f, 783.99f, 1046.50f }; // Jackpot fanfare
            return SynthesizeArpeggio(notes, 0.18f, 0.60f, true);
        }

        private static float[] SynthesizeArpeggio(float[] notes, float noteDuration, float amplitude, bool holdFinalNote = false)
        {
            int samplesPerNote = Mathf.RoundToInt(SampleRate * noteDuration);
            int tailSamples = holdFinalNote ? Mathf.RoundToInt(SampleRate * 0.22f) : 0;
            int totalSamples = notes.Length * samplesPerNote + tailSamples;
            var samples = new float[totalSamples];

            for (int n = 0; n < notes.Length; n++)
            {
                int start = n * samplesPerNote;
                int len = (n == notes.Length - 1) ? samplesPerNote + tailSamples : samplesPerNote;
                float freq = notes[n];

                for (int j = 0; j < len && (start + j) < totalSamples; j++)
                {
                    float t = j / (float)SampleRate;
                    float u = j / (float)len;
                    float fundamental = Mathf.Sin(2f * Mathf.PI * freq * t);
                    float harmonic = Mathf.Sin(2f * Mathf.PI * freq * 2f * t) * 0.25f;
                    float env = Mathf.Exp(-u * 2.6f) * FadeEdges(j, len, 120, 400);

                    samples[start + j] += (fundamental + harmonic) * env * amplitude * 0.65f;
                }
            }

            return samples;
        }

        private static float FadeEdges(int index, int length, int fadeInSamples, int fadeOutSamples)
        {
            float gain = 1f;
            if (index < fadeInSamples)
            {
                gain *= index / (float)Mathf.Max(1, fadeInSamples);
            }
            int fromEnd = length - 1 - index;
            if (fromEnd < fadeOutSamples)
            {
                gain *= fromEnd / (float)Mathf.Max(1, fadeOutSamples);
            }
            return gain;
        }

        private static void WriteWav(string path, float[] samples)
        {
            using (var stream = new FileStream(path, FileMode.Create))
            using (var writer = new BinaryWriter(stream))
            {
                int byteCount = samples.Length * 2;

                writer.Write(new[] { 'R', 'I', 'F', 'F' });
                writer.Write(36 + byteCount);
                writer.Write(new[] { 'W', 'A', 'V', 'E' });

                writer.Write(new[] { 'f', 'm', 't', ' ' });
                writer.Write(16);
                writer.Write((short)1); // PCM
                writer.Write((short)1); // Mono
                writer.Write(SampleRate);
                writer.Write(SampleRate * 2);
                writer.Write((short)2);
                writer.Write((short)16);

                writer.Write(new[] { 'd', 'a', 't', 'a' });
                writer.Write(byteCount);

                for (int i = 0; i < samples.Length; i++)
                {
                    float clamped = Mathf.Clamp(samples[i], -1f, 1f);
                    writer.Write((short)Mathf.RoundToInt(clamped * short.MaxValue));
                }
            }
        }

        private static void GenerateSparkleSprite()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float center = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x - center) / center;
                    float dy = Mathf.Abs(y - center) / center;

                    // Crisp 4-point star + glowing center core
                    float starDist = Mathf.Pow(dx, 0.55f) + Mathf.Pow(dy, 0.55f);
                    float starAlpha = Mathf.Clamp01(1f - starDist);
                    float coreDist = Mathf.Sqrt(dx * dx + dy * dy);
                    float coreAlpha = Mathf.Clamp01((0.45f - coreDist) * 2.5f);

                    float alpha = Mathf.Clamp01(Mathf.Max(starAlpha, coreAlpha));
                    tex.SetPixel(x, y, new Color(1f, 0.94f, 0.65f, alpha));
                }
            }

            tex.Apply();
            File.WriteAllBytes(SparkleSpritePath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static void ConfigureAudioImporters()
        {
            string[] clips =
            {
                "button_click.wav",
                "lever_pull.wav",
                "reel_spin.wav",
                "reel_stop.wav",
                "win_small.wav",
                "win_big.wav"
            };

            foreach (string file in clips)
            {
                string path = $"{SoundsFolder}/{file}";
                AudioImporter importer = AssetImporter.GetAtPath(path) as AudioImporter;
                if (importer == null)
                {
                    continue;
                }

                AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = AudioCompressionFormat.PCM;
                settings.preloadAudioData = true;
                importer.defaultSampleSettings = settings;
                importer.forceToMono = true;
                importer.SaveAndReimport();
            }
        }

        private static void ConfigureSparkleImporter()
        {
            TextureImporter importer = AssetImporter.GetAtPath(SparkleSpritePath) as TextureImporter;
            if (importer == null)
            {
                return;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        private static bool SetupAndWireScene()
        {
            GameObject canvasGo = GameObject.Find(CanvasName);
            if (canvasGo == null)
            {
                EditorUtility.DisplayDialog(
                    "Canvas Missing",
                    "Could not find SlotMachineCanvas in the active scene.",
                    "OK");
                return false;
            }

            Transform canvasRoot = canvasGo.transform;
            Transform machineTf = canvasRoot.Find("SlotMachineContainer");
            Transform reelsTf = machineTf != null ? machineTf.Find("ReelsContainer") : null;

            if (machineTf == null || reelsTf == null)
            {
                EditorUtility.DisplayDialog(
                    "Machine Hierarchy Missing",
                    "Could not find SlotMachineContainer or ReelsContainer under SlotMachineCanvas.",
                    "OK");
                return false;
            }

            SlotMachineController machineController = machineTf.GetComponent<SlotMachineController>();
            SlotUIManager uiManager = canvasGo.GetComponent<SlotUIManager>();
            if (machineController == null || uiManager == null)
            {
                EditorUtility.DisplayDialog(
                    "Step 6 Components Missing",
                    "Please run Step 6 setup before running Step 7 setup.",
                    "OK");
                return false;
            }

            AudioManager audioManager = CreateOrUpdateAudioManager(machineTf);
            Image paylineGlow = CreateOrUpdatePaylineGlow(machineTf);
            RectTransform burstLayer = CreateOrUpdateBurstLayer(canvasRoot);
            (Button muteButton, TextMeshProUGUI muteLabel) = CreateOrUpdateMuteButton(canvasRoot);

            WinEffectsController winEffects = canvasGo.GetComponent<WinEffectsController>();
            if (winEffects == null)
            {
                winEffects = Undo.AddComponent<WinEffectsController>(canvasGo);
            }

            SerializedObject fxSo = new SerializedObject(winEffects);
            fxSo.FindProperty("paylineHighlight").objectReferenceValue = paylineGlow;
            fxSo.FindProperty("burstContainer").objectReferenceValue = burstLayer;
            fxSo.FindProperty("burstParticleSprite").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(SparkleSpritePath);
            fxSo.ApplyModifiedProperties();

            for (int i = 0; i < 3; i++)
            {
                Transform rw = reelsTf.Find($"ReelWindow_{i}");
                ReelController rc = rw != null ? rw.GetComponent<ReelController>() : null;
                if (rc == null)
                {
                    continue;
                }

                SerializedObject rcSo = new SerializedObject(rc);
                rcSo.FindProperty("audioManager").objectReferenceValue = audioManager;
                rcSo.FindProperty("reelIndex").intValue = i;
                rcSo.ApplyModifiedProperties();
            }

            SerializedObject uiSo = new SerializedObject(uiManager);
            uiSo.FindProperty("audioManager").objectReferenceValue = audioManager;
            uiSo.FindProperty("winEffectsController").objectReferenceValue = winEffects;
            uiSo.FindProperty("muteButton").objectReferenceValue = muteButton;
            uiSo.FindProperty("muteButtonText").objectReferenceValue = muteLabel;
            uiSo.ApplyModifiedProperties();

            SerializedObject mcSo = new SerializedObject(machineController);
            mcSo.FindProperty("audioManager").objectReferenceValue = audioManager;
            mcSo.FindProperty("winEffectsController").objectReferenceValue = winEffects;
            mcSo.ApplyModifiedProperties();

            Selection.activeGameObject = audioManager.gameObject;
            return true;
        }

        private static AudioManager CreateOrUpdateAudioManager(Transform machineTf)
        {
            Transform existing = machineTf.Find("AudioManager");
            GameObject audioGo = existing != null ? existing.gameObject : new GameObject("AudioManager");
            if (existing == null)
            {
                audioGo.transform.SetParent(machineTf, false);
                Undo.RegisterCreatedObjectUndo(audioGo, "Create AudioManager");
            }

            AudioSource[] sources = audioGo.GetComponents<AudioSource>();
            AudioSource sfxSource = sources.Length > 0 ? sources[0] : audioGo.AddComponent<AudioSource>();
            AudioSource loopSource = sources.Length > 1 ? sources[1] : audioGo.AddComponent<AudioSource>();

            sfxSource.playOnAwake = false;
            sfxSource.loop = false;
            loopSource.playOnAwake = false;
            loopSource.loop = true;

            AudioManager manager = audioGo.GetComponent<AudioManager>();
            if (manager == null)
            {
                manager = audioGo.AddComponent<AudioManager>();
            }

            SerializedObject so = new SerializedObject(manager);
            so.FindProperty("sfxSource").objectReferenceValue = sfxSource;
            so.FindProperty("spinLoopSource").objectReferenceValue = loopSource;
            so.FindProperty("buttonClickClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>($"{SoundsFolder}/button_click.wav");
            so.FindProperty("leverPullClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>($"{SoundsFolder}/lever_pull.wav");
            so.FindProperty("reelSpinClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>($"{SoundsFolder}/reel_spin.wav");
            so.FindProperty("reelStopClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>($"{SoundsFolder}/reel_stop.wav");
            so.FindProperty("winSmallClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>($"{SoundsFolder}/win_small.wav");
            so.FindProperty("winBigClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>($"{SoundsFolder}/win_big.wav");
            so.ApplyModifiedProperties();

            return manager;
        }

        private static Image CreateOrUpdatePaylineGlow(Transform machineTf)
        {
            GameObject glowGo = GetOrCreateUiObject(machineTf, "PaylineGlowBar", out RectTransform rt);

            // Place behind MachineBodyFrame so silver reel dividers frame the glow cleanly.
            Transform frameTf = machineTf.Find("MachineBodyFrame");
            if (frameTf != null)
            {
                rt.SetSiblingIndex(frameTf.GetSiblingIndex());
            }

            rt.anchoredPosition = new Vector2(4.5f, -38.5f);
            rt.sizeDelta = new Vector2(384f, 76f);

            Image img = GetOrAddComponent<Image>(glowGo);
            img.color = new Color(1f, 0.85f, 0.25f, 0.4f);
            img.raycastTarget = false;

            glowGo.SetActive(false);
            return img;
        }

        private static RectTransform CreateOrUpdateBurstLayer(Transform canvasRoot)
        {
            GetOrCreateUiObject(canvasRoot, "WinBurstLayer", out RectTransform rt);

            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.SetAsLastSibling();
            return rt;
        }

        private static (Button, TextMeshProUGUI) CreateOrUpdateMuteButton(Transform canvasRoot)
        {
            GameObject btnGo = GetOrCreateUiObject(canvasRoot, "MuteButton", out RectTransform rt);

            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-115f, -48f);
            rt.sizeDelta = new Vector2(170f, 56f);

            Transform popupTf = canvasRoot.Find("WinPopupOverlay");
            if (popupTf != null)
            {
                rt.SetSiblingIndex(Mathf.Max(0, popupTf.GetSiblingIndex()));
            }

            Image bg = GetOrAddComponent<Image>(btnGo);
            bg.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/slot_machine_Middle_box.png");

            Button btn = GetOrAddComponent<Button>(btnGo);
            btn.targetGraphic = bg;

            GameObject labelGo = GetOrCreateUiObject(btnGo.transform, "Label", out RectTransform labelRt);
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = Vector2.zero;
            labelRt.offsetMax = Vector2.zero;

            TextMeshProUGUI tmp = GetOrAddComponent<TextMeshProUGUI>(labelGo);
            tmp.text = "SFX: ON";
            tmp.fontSize = 22f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = Color.white;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;

            return (btn, tmp);
        }

        private static GameObject GetOrCreateUiObject(Transform parent, string objectName, out RectTransform rectTransform)
        {
            Transform existing = parent.Find(objectName);
            if (existing != null)
            {
                RectTransform existingRt = existing.GetComponent<RectTransform>();
                if (existingRt != null)
                {
                    rectTransform = existingRt;
                    return existing.gameObject;
                }

                // Clean up broken GameObject left without RectTransform from an earlier failed run.
                Undo.DestroyObjectImmediate(existing.gameObject);
            }

            var go = new GameObject(objectName, typeof(RectTransform));
            rectTransform = go.GetComponent<RectTransform>();
            rectTransform.SetParent(parent, false);
            Undo.RegisterCreatedObjectUndo(go, $"Create {objectName}");
            return go;
        }

        private static T GetOrAddComponent<T>(GameObject go) where T : Component
        {
            T comp = go.GetComponent<T>();
            if (comp == null)
            {
                comp = go.AddComponent<T>();
            }
            return comp;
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
