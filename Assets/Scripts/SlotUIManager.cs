using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SlotMachineGame
{
    /// <summary>
    /// Manages all HUD text, bet selector buttons, audio mute toggle,
    /// and the shared Big Win / Out-of-Coins popup.
    /// </summary>
    public class SlotUIManager : MonoBehaviour
    {
        private enum PopupMode
        {
            None,
            BigWin,
            OutOfCoins
        }

        [Header("Managers")]
        [SerializeField] private EconomyManager economyManager;
        [SerializeField] private AudioManager audioManager;
        [SerializeField] private WinEffectsController winEffectsController;

        [Header("HUD Text Displays")]
        [SerializeField] private TextMeshProUGUI balanceText;
        [SerializeField] private TextMeshProUGUI betText;
        [SerializeField] private TextMeshProUGUI winText;

        [Header("Bet Controls")]
        [SerializeField] private Button betDecreaseButton;
        [SerializeField] private Button betIncreaseButton;
        [SerializeField] private Button bet10Button;
        [SerializeField] private Button bet50Button;
        [SerializeField] private Button bet100Button;

        [Header("Audio Controls")]
        [SerializeField] private Button muteButton;
        [SerializeField] private TextMeshProUGUI muteButtonText;

        [Header("Popup Panel")]
        [SerializeField] private GameObject winPopupOverlay;
        [SerializeField] private TextMeshProUGUI winPopupTitleText;
        [SerializeField] private TextMeshProUGUI winPopupMessageText;
        [SerializeField] private Button popupYesButton;
        [SerializeField] private Button popupNoButton;
        [SerializeField] private Button popupCloseButton;

        private static readonly Color SelectedPillColor = new Color(0.95f, 0.65f, 0.12f, 1f);
        private static readonly Color UnselectedPillColor = new Color(0.18f, 0.14f, 0.36f, 0.95f);

        private PopupMode _popupMode = PopupMode.None;
        private Action _onBigWinSpinAgain;
        private int _pendingRefillAmount = 1000;
        private bool _betControlsInteractable = true;

        /// <summary>True whenever the Win / Refill popup overlay is visible.</summary>
        public bool IsPopupOpen => winPopupOverlay != null && winPopupOverlay.activeSelf;

        private void OnEnable()
        {
            if (economyManager != null)
            {
                economyManager.OnBalanceChanged += UpdateBalanceDisplay;
                economyManager.OnBetChanged += UpdateBetDisplay;
                economyManager.OnWinChanged += UpdateWinDisplay;
            }

            if (audioManager != null)
            {
                audioManager.OnMuteChanged += UpdateMuteLabel;
            }

            if (betDecreaseButton != null)
                betDecreaseButton.onClick.AddListener(HandleDecreaseBet);
            if (betIncreaseButton != null)
                betIncreaseButton.onClick.AddListener(HandleIncreaseBet);

            if (bet10Button != null)
                bet10Button.onClick.AddListener(HandleSelectBet10);
            if (bet50Button != null)
                bet50Button.onClick.AddListener(HandleSelectBet50);
            if (bet100Button != null)
                bet100Button.onClick.AddListener(HandleSelectBet100);

            if (muteButton != null)
                muteButton.onClick.AddListener(HandleMuteClicked);

            if (popupYesButton != null)
                popupYesButton.onClick.AddListener(HandlePopupYes);
            if (popupNoButton != null)
                popupNoButton.onClick.AddListener(HandlePopupDismiss);
            if (popupCloseButton != null)
                popupCloseButton.onClick.AddListener(HandlePopupDismiss);
        }

        private void OnDisable()
        {
            if (economyManager != null)
            {
                economyManager.OnBalanceChanged -= UpdateBalanceDisplay;
                economyManager.OnBetChanged -= UpdateBetDisplay;
                economyManager.OnWinChanged -= UpdateWinDisplay;
            }

            if (audioManager != null)
            {
                audioManager.OnMuteChanged -= UpdateMuteLabel;
            }

            if (betDecreaseButton != null)
                betDecreaseButton.onClick.RemoveListener(HandleDecreaseBet);
            if (betIncreaseButton != null)
                betIncreaseButton.onClick.RemoveListener(HandleIncreaseBet);

            if (bet10Button != null)
                bet10Button.onClick.RemoveListener(HandleSelectBet10);
            if (bet50Button != null)
                bet50Button.onClick.RemoveListener(HandleSelectBet50);
            if (bet100Button != null)
                bet100Button.onClick.RemoveListener(HandleSelectBet100);

            if (muteButton != null)
                muteButton.onClick.RemoveListener(HandleMuteClicked);

            if (popupYesButton != null)
                popupYesButton.onClick.RemoveListener(HandlePopupYes);
            if (popupNoButton != null)
                popupNoButton.onClick.RemoveListener(HandlePopupDismiss);
            if (popupCloseButton != null)
                popupCloseButton.onClick.RemoveListener(HandlePopupDismiss);
        }

        private void Start()
        {
            ClosePopup();
            RefreshAllDisplays();
            UpdateMuteLabel(audioManager != null && audioManager.IsMuted);
        }

        /// <summary>Enables or locks all bet selector buttons (e.g., locked during spins).</summary>
        public void SetBetControlsInteractable(bool interactable)
        {
            _betControlsInteractable = interactable;
            RefreshBetButtonStates();
        }

        /// <summary>Displays the Big Win celebration popup with a Spin Again prompt.</summary>
        public void ShowBigWinPopup(SymbolData symbol, int payout, Action onSpinAgain)
        {
            if (winPopupOverlay == null)
            {
                return;
            }

            _popupMode = PopupMode.BigWin;
            _onBigWinSpinAgain = onSpinAgain;

            string symbolName = symbol != null ? symbol.DisplayName.ToUpperInvariant() : "SYMBOL";

            if (winPopupTitleText != null)
                winPopupTitleText.text = "BIG WIN!";
            if (winPopupMessageText != null)
                winPopupMessageText.text = $"3x {symbolName}  +{payout} G\nSpin Again?";

            winPopupOverlay.SetActive(true);
        }

        /// <summary>Reuses the popup overlay to offer a coin refill when balance is below minimum bet.</summary>
        public void ShowOutOfCoinsPopup(int refillAmount = 1000)
        {
            if (winPopupOverlay == null)
            {
                return;
            }

            _popupMode = PopupMode.OutOfCoins;
            _onBigWinSpinAgain = null;
            _pendingRefillAmount = refillAmount;

            if (winPopupTitleText != null)
                winPopupTitleText.text = "OUT OF COINS!";
            if (winPopupMessageText != null)
                winPopupMessageText.text = $"Not enough coins to spin.\nRefill {refillAmount} G?";

            winPopupOverlay.SetActive(true);
        }

        /// <summary>Hides the popup overlay and clears any pending action.</summary>
        public void ClosePopup()
        {
            _popupMode = PopupMode.None;
            _onBigWinSpinAgain = null;

            if (winPopupOverlay != null)
            {
                winPopupOverlay.SetActive(false);
            }
        }

        private void RefreshAllDisplays()
        {
            if (economyManager == null)
            {
                return;
            }

            UpdateBalanceDisplay(economyManager.Balance);
            UpdateBetDisplay(economyManager.CurrentBet);
            UpdateWinDisplay(economyManager.LastWin);
        }

        private void UpdateBalanceDisplay(int balance)
        {
            if (balanceText != null)
            {
                balanceText.text = $"{balance} G";
            }

            RefreshBetButtonStates();
        }

        private void UpdateBetDisplay(int bet)
        {
            if (betText != null)
            {
                betText.text = $"BET: {bet} G";
            }

            UpdateBetPillHighlight(bet10Button, bet == 10);
            UpdateBetPillHighlight(bet50Button, bet == 50);
            UpdateBetPillHighlight(bet100Button, bet == 100);
            RefreshBetButtonStates();
        }

        private void UpdateWinDisplay(int win)
        {
            if (winText == null)
            {
                return;
            }

            if (win > 0 && winEffectsController != null)
            {
                winEffectsController.AnimateWinCountUp(winText, win);
            }
            else
            {
                winEffectsController?.StopCountUp();
                winText.text = $"{win} G";
            }
        }

        private void UpdateMuteLabel(bool isMuted)
        {
            if (muteButtonText != null)
            {
                muteButtonText.text = isMuted ? "SFX: OFF" : "SFX: ON";
            }
        }

        private void RefreshBetButtonStates()
        {
            int balance = economyManager != null ? economyManager.Balance : 0;
            int currentBet = economyManager != null ? economyManager.CurrentBet : 10;

            if (bet10Button != null)
                bet10Button.interactable = _betControlsInteractable && balance >= 10;
            if (bet50Button != null)
                bet50Button.interactable = _betControlsInteractable && balance >= 50;
            if (bet100Button != null)
                bet100Button.interactable = _betControlsInteractable && balance >= 100;

            if (betDecreaseButton != null)
                betDecreaseButton.interactable = _betControlsInteractable && currentBet > 10;

            if (betIncreaseButton != null)
            {
                bool hasHigherAffordable = (currentBet < 50 && balance >= 50) || (currentBet < 100 && balance >= 100);
                betIncreaseButton.interactable = _betControlsInteractable && hasHigherAffordable;
            }
        }

        private static void UpdateBetPillHighlight(Button pillButton, bool isSelected)
        {
            if (pillButton == null)
            {
                return;
            }

            Image bg = pillButton.GetComponent<Image>();
            if (bg != null)
            {
                bg.color = isSelected ? SelectedPillColor : UnselectedPillColor;
            }

            TextMeshProUGUI label = pillButton.GetComponentInChildren<TextMeshProUGUI>();
            if (label != null)
            {
                label.color = isSelected ? Color.black : Color.white;
            }
        }

        private void HandleDecreaseBet()
        {
            audioManager?.PlayButtonClick();
            economyManager?.PreviousBet();
        }

        private void HandleIncreaseBet()
        {
            audioManager?.PlayButtonClick();
            economyManager?.NextBet();
        }

        private void HandleSelectBet10()
        {
            audioManager?.PlayButtonClick();
            economyManager?.SetBet(10);
        }

        private void HandleSelectBet50()
        {
            audioManager?.PlayButtonClick();
            economyManager?.SetBet(50);
        }

        private void HandleSelectBet100()
        {
            audioManager?.PlayButtonClick();
            economyManager?.SetBet(100);
        }

        private void HandleMuteClicked()
        {
            audioManager?.ToggleMute();
            audioManager?.PlayButtonClick();
        }

        private void HandlePopupDismiss()
        {
            audioManager?.PlayButtonClick();
            ClosePopup();
        }

        private void HandlePopupYes()
        {
            audioManager?.PlayButtonClick();

            PopupMode mode = _popupMode;
            Action spinAgain = _onBigWinSpinAgain;
            int refillAmount = _pendingRefillAmount;

            ClosePopup();

            if (mode == PopupMode.BigWin)
            {
                spinAgain?.Invoke();
            }
            else if (mode == PopupMode.OutOfCoins)
            {
                economyManager?.RefillBalance(refillAmount);
            }
        }
    }
}
