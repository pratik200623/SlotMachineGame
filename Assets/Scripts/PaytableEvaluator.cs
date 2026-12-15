using UnityEngine;

namespace SlotMachineGame
{
    /// <summary>
    /// Immutable result produced after evaluating landed center-row symbols.
    /// </summary>
    public readonly struct SpinOutcome
    {
        public SpinOutcome(int payout, bool isBigWin, SymbolData winningSymbol, int matchCount)
        {
            Payout = payout;
            IsBigWin = isBigWin;
            WinningSymbol = winningSymbol;
            MatchCount = matchCount;
        }

        /// <summary>Total coins won on this spin (0 if no match).</summary>
        public int Payout { get; }

        /// <summary>True when all 3 center symbols match.</summary>
        public bool IsBigWin { get; }

        /// <summary>True when any payout was awarded.</summary>
        public bool IsWin => Payout > 0;

        /// <summary>The matching symbol for 2-of-a-kind or 3-of-a-kind, otherwise null.</summary>
        public SymbolData WinningSymbol { get; }

        /// <summary>Number of matching reels from the left (3, 2, or 0).</summary>
        public int MatchCount { get; }
    }

    /// <summary>
    /// Evaluates the 3 landed center-row symbols against the current bet.
    /// </summary>
    public static class PaytableEvaluator
    {
        private const float TwoOfAKindMultiplier = 1.5f;

        /// <summary>
        /// Evaluates 3 center-row symbols:
        /// - 3 of a kind: bet * symbol.BasePayoutMultiplier (Big Win)
        /// - 2 of a kind (Reel 0 == Reel 1): round(bet * 1.5) (Small Win)
        /// - Otherwise: 0
        /// </summary>
        public static SpinOutcome Evaluate(SymbolData[] centerSymbols, int bet)
        {
            if (centerSymbols == null || centerSymbols.Length < 3 || bet <= 0)
            {
                return new SpinOutcome(0, false, null, 0);
            }

            SymbolData s0 = centerSymbols[0];
            SymbolData s1 = centerSymbols[1];
            SymbolData s2 = centerSymbols[2];

            if (s0 == null || s1 == null || s2 == null)
            {
                return new SpinOutcome(0, false, null, 0);
            }

            if (s0.SymbolType == s1.SymbolType && s1.SymbolType == s2.SymbolType)
            {
                int payout = bet * s0.BasePayoutMultiplier;
                return new SpinOutcome(payout, true, s0, 3);
            }

            if (s0.SymbolType == s1.SymbolType)
            {
                int payout = Mathf.RoundToInt(bet * TwoOfAKindMultiplier);
                return new SpinOutcome(payout, false, s0, 2);
            }

            return new SpinOutcome(0, false, null, 0);
        }
    }
}
