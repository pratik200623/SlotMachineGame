using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SlotMachineGame
{
    /// <summary>
    /// Coordinates spin input, economy checks, weighted RNG target selection,
    /// lever animation, staggered reel stops, win evaluation, and popup triggers.
    /// </summary>
    public class SlotMachineController : MonoBehaviour
    {
        private static readonly int PullTriggerHash = Animator.StringToHash("Pull");

        [Header("Scene References")]
        [SerializeField] private ReelController[] reels;
        [SerializeField] private Button leverPullButton;
        [SerializeField] private Animator leverAnimator;

        [Header("Managers")]
        [SerializeField] private EconomyManager economyManager;
        [SerializeField] private SlotUIManager uiManager;
        [SerializeField] private AudioManager audioManager;
        [SerializeField] private WinEffectsController winEffectsController;

        [Header("RNG & Timing")]
        [SerializeField] private SlotRNG slotRng = new SlotRNG();
        [SerializeField] private float[] reelSpinDurations = { 1.4f, 1.9f, 2.4f };

        private int _activeReelsRemaining;
        private int _impactsRemaining;
        private int _currentSpinBet;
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
        /// Validates balance and popup state, deducts the bet, triggers the lever animation,
        /// and starts all reels with weighted RNG targets.
        /// </summary>
        public void StartSpin()
        {
            if (IsSpinning || reels == null || reels.Length == 0)
            {
                return;
            }

            if (uiManager != null && uiManager.IsPopupOpen)
            {
                return;
            }

            if (economyManager != null)
            {
                if (!economyManager.HasMinimumBetBalance())
                {
                    uiManager?.ShowOutOfCoinsPopup();
                    return;
                }

                if (!economyManager.CanAffordCurrentBet())
                {
                    economyManager.ClampBetToAffordable();
                    if (!economyManager.CanAffordCurrentBet())
                    {
                        uiManager?.ShowOutOfCoinsPopup();
                        return;
                    }
                }

                if (!economyManager.TryDeductBet())
                {
                    return;
                }
            }

            int validReelCount = CountValidReels();
            if (validReelCount == 0)
            {
                return;
            }

            IsSpinning = true;
            _activeReelsRemaining = validReelCount;
            _impactsRemaining = validReelCount;
            _currentSpinBet = economyManager != null ? economyManager.CurrentBet : 10;
            _currentTargets = slotRng.PickSpinResult(reels.Length);

            winEffectsController?.ResetWinEffects();

            if (leverPullButton != null)
            {
                leverPullButton.interactable = false;
            }

            uiManager?.SetBetControlsInteractable(false);

            if (leverAnimator != null)
            {
                leverAnimator.SetTrigger(PullTriggerHash);
            }

            audioManager?.PlayLeverPull();
            audioManager?.StartReelSpinLoop();

            for (int i = 0; i < reels.Length; i++)
            {
                if (reels[i] == null)
                {
                    continue;
                }

                SymbolData target = _currentTargets != null && i < _currentTargets.Length
                    ? _currentTargets[i]
                    : null;

                reels[i].Spin(GetDurationForReel(i), target, HandleReelSettled, HandleReelImpact);
            }
        }

        private int CountValidReels()
        {
            int count = 0;
            for (int i = 0; i < reels.Length; i++)
            {
                if (reels[i] != null)
                {
                    count++;
                }
            }
            return count;
        }

        private float GetDurationForReel(int index)
        {
            if (reelSpinDurations != null && index < reelSpinDurations.Length)
            {
                return reelSpinDurations[index];
            }

            return 1.4f + (index * 0.5f);
        }

        private void HandleReelImpact()
        {
            _impactsRemaining--;
            if (_impactsRemaining <= 0)
            {
                audioManager?.StopReelSpinLoop();
            }
        }

        private void HandleReelSettled()
        {
            _activeReelsRemaining--;
            if (_activeReelsRemaining > 0)
            {
                return;
            }

            audioManager?.StopReelSpinLoop();

            SymbolData[] landed = ReadLandedCenterSymbols();
            SpinOutcome outcome = PaytableEvaluator.Evaluate(landed, _currentSpinBet);

            if (outcome.Payout > 0)
            {
                economyManager?.AddWinnings(outcome.Payout);
            }

            economyManager?.ClampBetToAffordable();

            int currentBalance = economyManager != null ? economyManager.Balance : 0;
            Debug.Log($"[SlotMachine] Bet: {_currentSpinBet}G | Landed: [{FormatSymbols(landed)}] | Win: {outcome.Payout}G | Balance: {currentBalance}G");

            IsSpinning = false;
            if (leverPullButton != null)
            {
                leverPullButton.interactable = true;
            }

            uiManager?.SetBetControlsInteractable(true);

            if (outcome.IsWin)
            {
                winEffectsController?.PlayWinEffects(reels, outcome.MatchCount, outcome.IsBigWin);

                if (outcome.IsBigWin)
                {
                    audioManager?.PlayBigWin();
                }
                else
                {
                    audioManager?.PlaySmallWin();
                }
            }

            if (outcome.IsBigWin)
            {
                uiManager?.ShowBigWinPopup(outcome.WinningSymbol, outcome.Payout, StartSpin);
            }
            else if (economyManager != null && !economyManager.HasMinimumBetBalance())
            {
                uiManager?.ShowOutOfCoinsPopup();
            }
        }

        private SymbolData[] ReadLandedCenterSymbols()
        {
            var landed = new SymbolData[reels.Length];
            for (int i = 0; i < reels.Length; i++)
            {
                landed[i] = reels[i] != null ? reels[i].CurrentCenterSymbol : null;
            }
            return landed;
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
