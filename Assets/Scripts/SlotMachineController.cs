using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SlotMachineGame
{
    /// <summary>
    /// Coordinates spin input, lever animation, and staggered left-to-right reel stops.
    /// Blocks re-triggering until every reel finishes its settle bounce.
    /// </summary>
    public class SlotMachineController : MonoBehaviour
    {
        private static readonly int PullTriggerHash = Animator.StringToHash("Pull");

        [Header("Scene References")]
        [SerializeField] private ReelController[] reels;
        [SerializeField] private Button leverPullButton;
        [SerializeField] private Animator leverAnimator;

        [Header("Staggered Spin Timing (Seconds)")]
        [SerializeField] private float[] reelSpinDurations = { 1.4f, 1.9f, 2.4f };

        private int _activeReelsRemaining;

        /// <summary>True from spin start until the final reel finishes settling.</summary>
        public bool IsSpinning { get; private set; }

        private void OnEnable()
        {
            if (leverPullButton != null)
            {
                leverPullButton.onClick.AddListener(StartSpin);
            }
        }

        private void OnDisable()
        {
            if (leverPullButton != null)
            {
                leverPullButton.onClick.RemoveListener(StartSpin);
            }
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
            {
                StartSpin();
            }
        }

        /// <summary>
        /// Triggers the lever animation and starts all reels with staggered stop durations.
        /// Ignored if a spin is already in progress.
        /// </summary>
        public void StartSpin()
        {
            if (IsSpinning || reels == null || reels.Length == 0)
            {
                return;
            }

            int validReelCount = 0;
            for (int i = 0; i < reels.Length; i++)
            {
                if (reels[i] != null)
                {
                    validReelCount++;
                }
            }

            if (validReelCount == 0)
            {
                return;
            }

            IsSpinning = true;
            _activeReelsRemaining = validReelCount;

            if (leverPullButton != null)
            {
                leverPullButton.interactable = false;
            }

            if (leverAnimator != null)
            {
                leverAnimator.SetTrigger(PullTriggerHash);
            }

            for (int i = 0; i < reels.Length; i++)
            {
                if (reels[i] == null)
                {
                    continue;
                }

                float duration = GetDurationForReel(i);
                reels[i].Spin(duration, null, HandleReelSettled);
            }
        }

        private float GetDurationForReel(int index)
        {
            if (reelSpinDurations != null && index < reelSpinDurations.Length)
            {
                return reelSpinDurations[index];
            }

            return 1.4f + (index * 0.5f);
        }

        private void HandleReelSettled()
        {
            _activeReelsRemaining--;
            if (_activeReelsRemaining > 0)
            {
                return;
            }

            IsSpinning = false;
            if (leverPullButton != null)
            {
                leverPullButton.interactable = true;
            }
        }
    }
}
