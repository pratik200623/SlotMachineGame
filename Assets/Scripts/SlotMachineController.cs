using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SlotMachineGame
{
    /// <summary>
    /// Coordinates spin input, weighted RNG target selection, lever animation,
    /// and staggered left-to-right reel stops.
    /// </summary>
    public class SlotMachineController : MonoBehaviour
    {
        private static readonly int PullTriggerHash = Animator.StringToHash("Pull");

        [Header("Scene References")]
        [SerializeField] private ReelController[] reels;
        [SerializeField] private Button leverPullButton;
        [SerializeField] private Animator leverAnimator;

        [Header("RNG & Timing")]
        [SerializeField] private SlotRNG slotRng = new SlotRNG();
        [SerializeField] private float[] reelSpinDurations = { 1.4f, 1.9f, 2.4f };

        private int _activeReelsRemaining;
        private SymbolData[] _currentTargets;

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
        /// Picks weighted target symbols, triggers the lever animation, and spins all reels.
        /// Ignored while a spin is already active.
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
            _currentTargets = slotRng.PickSpinResult(reels.Length);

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

                SymbolData target = _currentTargets != null && i < _currentTargets.Length
                    ? _currentTargets[i]
                    : null;

                reels[i].Spin(GetDurationForReel(i), target, HandleReelSettled);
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

            LogSpinVerification();

            IsSpinning = false;
            if (leverPullButton != null)
            {
                leverPullButton.interactable = true;
            }
        }

        private void LogSpinVerification()
        {
            var landed = new SymbolData[reels.Length];
            bool allMatch = _currentTargets != null && _currentTargets.Length == reels.Length;

            for (int i = 0; i < reels.Length; i++)
            {
                landed[i] = reels[i] != null ? reels[i].CurrentCenterSymbol : null;
                if (allMatch && landed[i] != _currentTargets[i])
                {
                    allMatch = false;
                }
            }

            Debug.Log($"[SlotMachine] Target: [{FormatSymbols(_currentTargets)}] | Landed: [{FormatSymbols(landed)}] | Match: {allMatch}");
        }

        private static string FormatSymbols(SymbolData[] list)
        {
            if (list == null || list.Length == 0)
            {
                return "None";
            }

            var sb = new StringBuilder();
            for (int i = 0; i < list.Length; i++)
            {
                if (i > 0)
                {
                    sb.Append(", ");
                }

                sb.Append(list[i] != null ? list[i].SymbolType.ToString() : "Null");
            }
            return sb.ToString();
        }
    }
}
