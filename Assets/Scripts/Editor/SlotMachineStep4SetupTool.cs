using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace SlotMachineGame.Editor
{
    /// <summary>
    /// Editor helper for Step 4: creates LeverPull.anim and LeverAnimator.controller in Assets/Animations/,
    /// removes temporary ReelScrollTester scripts, and wires SlotMachineController + Lever Animator.
    /// </summary>
    public static class SlotMachineStep4SetupTool
    {
        private const string AnimationsFolder = "Assets/Animations";
        private const string LeverClipPath = "Assets/Animations/LeverPull.anim";
        private const string LeverControllerPath = "Assets/Animations/LeverAnimator.controller";

        private const string LeverUpSpritePath = "Assets/Sprites/slot-machine2.png";
        private const string LeverDownSpritePath = "Assets/Sprites/slot-machine3.png";

        private const string MachineContainerPath = "SlotMachineCanvas/SlotMachineContainer";
        private const string ReelsContainerPath = "SlotMachineCanvas/SlotMachineContainer/ReelsContainer";
        private const string LeverVisualPath = "SlotMachineCanvas/SlotMachineContainer/LeverVisual";
        private const string LeverButtonPath = "SlotMachineCanvas/SlotMachineContainer/LeverPullButton";

        [MenuItem("Tools/Slot Machine/Step 4: Setup Spin Animation & Controller", false, 3)]
        public static void RunStep4Setup()
        {
            EnsureFolder(AnimationsFolder);

            AnimationClip pullClip = CreateOrUpdateLeverAnimationClip();
            if (pullClip == null)
            {
                return;
            }

            AnimatorController controller = CreateOrUpdateLeverAnimatorController(pullClip);
            if (!WireSceneController(controller))
            {
                return;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("[SlotMachineStep4] Lever animation assets and SlotMachineController wired! Press Ctrl+S to save.");
        }

        private static AnimationClip CreateOrUpdateLeverAnimationClip()
        {
            Sprite leverUp = AssetDatabase.LoadAssetAtPath<Sprite>(LeverUpSpritePath);
            Sprite leverDown = AssetDatabase.LoadAssetAtPath<Sprite>(LeverDownSpritePath);

            if (leverUp == null || leverDown == null)
            {
                EditorUtility.DisplayDialog(
                    "Lever Sprites Missing",
                    $"Could not load {LeverUpSpritePath} or {LeverDownSpritePath}. Please verify Step 2 sprites.",
                    "OK");
                return null;
            }

            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(LeverClipPath);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, LeverClipPath);
            }
            else
            {
                clip.ClearCurves();
            }

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = false;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            EditorCurveBinding spriteBinding = EditorCurveBinding.PPtrCurve(string.Empty, typeof(Image), "m_Sprite");
            var keyframes = new[]
            {
                new ObjectReferenceKeyframe { time = 0.00f, value = leverDown },
                new ObjectReferenceKeyframe { time = 0.28f, value = leverUp },
                new ObjectReferenceKeyframe { time = 0.34f, value = leverUp }
            };

            AnimationUtility.SetObjectReferenceCurve(clip, spriteBinding, keyframes);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static AnimatorController CreateOrUpdateLeverAnimatorController(AnimationClip pullClip)
        {
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(LeverControllerPath);
            controller.AddParameter("Pull", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine rootSm = controller.layers[0].stateMachine;

            AnimatorState idleState = rootSm.AddState("Idle");
            rootSm.defaultState = idleState;

            AnimatorState pullState = rootSm.AddState("Pull");
            pullState.motion = pullClip;

            AnimatorStateTransition toPull = idleState.AddTransition(pullState);
            toPull.hasExitTime = false;
            toPull.duration = 0f;
            toPull.AddCondition(AnimatorConditionMode.If, 0f, "Pull");

            AnimatorStateTransition toIdle = pullState.AddTransition(idleState);
            toIdle.hasExitTime = true;
            toIdle.exitTime = 1f;
            toIdle.duration = 0f;

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static bool WireSceneController(AnimatorController leverAnimatorController)
        {
            GameObject machineContainer = GameObject.Find(MachineContainerPath);
            GameObject reelsContainer = GameObject.Find(ReelsContainerPath);
            GameObject leverVisualGo = GameObject.Find(LeverVisualPath);
            GameObject leverButtonGo = GameObject.Find(LeverButtonPath);

            if (machineContainer == null || reelsContainer == null || leverVisualGo == null || leverButtonGo == null)
            {
                EditorUtility.DisplayDialog(
                    "Scene Objects Missing",
                    "Could not find SlotMachineContainer, ReelsContainer, LeverVisual, or LeverPullButton.\n\n" +
                    "Please make sure Step 2 and Step 3 are set up in the open scene.",
                    "OK");
                return false;
            }

            // Clean up any temporary Step 3 ReelScrollTester (or missing script reference after deletion).
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(reelsContainer);
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(machineContainer);

            var reels = new ReelController[3];
            for (int i = 0; i < 3; i++)
            {
                Transform reelWindow = reelsContainer.transform.Find($"ReelWindow_{i}");
                if (reelWindow == null)
                {
                    Debug.LogError($"[SlotMachineStep4] Missing ReelWindow_{i} under {ReelsContainerPath}.");
                    return false;
                }

                ReelController rc = reelWindow.GetComponent<ReelController>();
                if (rc == null)
                {
                    Debug.LogError($"[SlotMachineStep4] Missing ReelController on ReelWindow_{i}. Run Step 3 setup first.");
                    return false;
                }

                SerializedObject rcSo = new SerializedObject(rc);
                rcSo.FindProperty("scrollSpeed").floatValue = 1150f;
                rcSo.FindProperty("accelDuration").floatValue = 0.22f;
                rcSo.FindProperty("settleDuration").floatValue = 0.78f;
                rcSo.FindProperty("overshootStrength").floatValue = 1.15f;
                rcSo.ApplyModifiedProperties();

                reels[i] = rc;
            }

            Animator leverAnimator = leverVisualGo.GetComponent<Animator>();
            if (leverAnimator == null)
            {
                leverAnimator = Undo.AddComponent<Animator>(leverVisualGo);
            }
            leverAnimator.runtimeAnimatorController = leverAnimatorController;
            EditorUtility.SetDirty(leverAnimator);

            SlotMachineController machineController = machineContainer.GetComponent<SlotMachineController>();
            if (machineController == null)
            {
                machineController = Undo.AddComponent<SlotMachineController>(machineContainer);
            }

            SerializedObject mcSo = new SerializedObject(machineController);
            SerializedProperty reelsProp = mcSo.FindProperty("reels");
            reelsProp.arraySize = reels.Length;
            for (int i = 0; i < reels.Length; i++)
            {
                reelsProp.GetArrayElementAtIndex(i).objectReferenceValue = reels[i];
            }

            mcSo.FindProperty("leverPullButton").objectReferenceValue = leverButtonGo.GetComponent<Button>();
            mcSo.FindProperty("leverAnimator").objectReferenceValue = leverAnimator;

            SerializedProperty durationsProp = mcSo.FindProperty("reelSpinDurations");
            durationsProp.arraySize = 3;
            durationsProp.GetArrayElementAtIndex(0).floatValue = 1.4f;
            durationsProp.GetArrayElementAtIndex(1).floatValue = 1.9f;
            durationsProp.GetArrayElementAtIndex(2).floatValue = 2.4f;
            mcSo.ApplyModifiedProperties();

            Selection.activeGameObject = machineContainer;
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
