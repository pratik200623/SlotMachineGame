using System;
using UnityEngine;

namespace SlotMachineGame
{
    /// <summary>
    /// Manages player balance, selectable bet tiers (10, 50, 100), and last win state.
    /// Notifies UI listeners cleanly via C# events.
    /// </summary>
    public class EconomyManager : MonoBehaviour
    {
        [Header("Starting Economy")]
        [SerializeField] private int startingBalance = 1000;
        [SerializeField] private int[] betOptions = { 10, 50, 100 };
        [SerializeField] private int defaultBetIndex = 0;

        /// <summary>Fired whenever Balance changes.</summary>
        public event Action<int> OnBalanceChanged;

        /// <summary>Fired whenever CurrentBet changes.</summary>
        public event Action<int> OnBetChanged;

        /// <summary>Fired whenever LastWin changes.</summary>
        public event Action<int> OnWinChanged;

        /// <summary>Current coin balance.</summary>
        public int Balance { get; private set; }

        /// <summary>Currently selected wager amount.</summary>
        public int CurrentBet { get; private set; }

        /// <summary>Payout from the most recent spin (reset to 0 when a new spin starts).</summary>
        public int LastWin { get; private set; }

        /// <summary>Configured bet options (10, 50, 100).</summary>
        public int[] BetOptions => betOptions;

        /// <summary>Smallest available wager (10G).</summary>
        public int MinimumBet => betOptions != null && betOptions.Length > 0 ? betOptions[0] : 10;

        private void Awake()
        {
            Balance = Mathf.Max(0, startingBalance);
            LastWin = 0;

            int index = Mathf.Clamp(defaultBetIndex, 0, Mathf.Max(0, betOptions.Length - 1));
            CurrentBet = betOptions.Length > 0 ? betOptions[index] : 10;
        }

        /// <summary>Returns true if player has enough coins for CurrentBet.</summary>
        public bool CanAffordCurrentBet()
        {
            return CurrentBet > 0 && Balance >= CurrentBet;
        }

        /// <summary>Returns true if player can afford at least the minimum bet (10G).</summary>
        public bool HasMinimumBetBalance()
        {
            return Balance >= MinimumBet;
        }

        /// <summary>Selects a specific bet tier if valid and affordable.</summary>
        public bool SetBet(int amount)
        {
            if (betOptions == null)
            {
                return false;
            }

            for (int i = 0; i < betOptions.Length; i++)
            {
                if (betOptions[i] == amount)
                {
                    if (Balance < amount && amount != MinimumBet)
                    {
                        return false;
                    }

                    if (CurrentBet != amount)
                    {
                        CurrentBet = amount;
                        OnBetChanged?.Invoke(CurrentBet);
                    }
                    return true;
                }
            }

            return false;
        }

        /// <summary>Steps up to the next higher affordable bet option.</summary>
        public void NextBet()
        {
            if (betOptions == null || betOptions.Length == 0)
            {
                return;
            }

            int currentIndex = GetCurrentBetIndex();
            for (int i = currentIndex + 1; i < betOptions.Length; i++)
            {
                if (Balance >= betOptions[i])
                {
                    SetBet(betOptions[i]);
                    return;
                }
            }
        }

        /// <summary>Steps down to the previous lower bet option.</summary>
        public void PreviousBet()
        {
            if (betOptions == null || betOptions.Length == 0)
            {
                return;
            }

            int currentIndex = GetCurrentBetIndex();
            if (currentIndex > 0)
            {
                SetBet(betOptions[currentIndex - 1]);
            }
        }

        /// <summary>Deducts CurrentBet and resets LastWin to 0 at spin start.</summary>
        public bool TryDeductBet()
        {
            if (!CanAffordCurrentBet())
            {
                return false;
            }

            Balance -= CurrentBet;
            LastWin = 0;

            OnBalanceChanged?.Invoke(Balance);
            OnWinChanged?.Invoke(LastWin);
            return true;
        }

        /// <summary>Credits spin winnings to Balance and updates LastWin.</summary>
        public void AddWinnings(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            Balance += amount;
            LastWin = amount;

            OnBalanceChanged?.Invoke(Balance);
            OnWinChanged?.Invoke(LastWin);
        }

        /// <summary>
        /// If Balance drops below CurrentBet after a spin, steps CurrentBet down
        /// to the highest affordable bet option (if Balance >= MinimumBet).
        /// </summary>
        public void ClampBetToAffordable()
        {
            if (betOptions == null || betOptions.Length == 0 || Balance >= CurrentBet)
            {
                return;
            }

            if (!HasMinimumBetBalance())
            {
                if (CurrentBet != MinimumBet)
                {
                    CurrentBet = MinimumBet;
                    OnBetChanged?.Invoke(CurrentBet);
                }
                return;
            }

            for (int i = betOptions.Length - 1; i >= 0; i--)
            {
                if (Balance >= betOptions[i])
                {
                    if (CurrentBet != betOptions[i])
                    {
                        CurrentBet = betOptions[i];
                        OnBetChanged?.Invoke(CurrentBet);
                    }
                    return;
                }
            }
        }

        /// <summary>Refills player balance (e.g., from Out of Coins popup) and refreshes HUD.</summary>
        public void RefillBalance(int amount = 1000)
        {
            Balance = Mathf.Max(MinimumBet, amount);
            LastWin = 0;

            OnBalanceChanged?.Invoke(Balance);
            OnWinChanged?.Invoke(LastWin);
            ClampBetToAffordable();
        }

        private int GetCurrentBetIndex()
        {
            for (int i = 0; i < betOptions.Length; i++)
            {
                if (betOptions[i] == CurrentBet)
                {
                    return i;
                }
            }
            return 0;
        }
    }
}
