using System;
using System.Collections.Generic;
using UnityEngine;

namespace SlotMachineGame
{
    /// <summary>
    /// Pairs a SymbolData asset with its weighted probability for RNG spins.
    /// </summary>
    [Serializable]
    public struct SymbolWeightEntry
    {
        public SymbolData symbol;

        [Min(0)]
        public int weight;
    }

    /// <summary>
    /// Weighted random number generator that selects target stop symbols per reel.
    /// Includes an Inspector-only debug override (OFF by default) for deterministic win testing.
    /// </summary>
    [Serializable]
    public class SlotRNG
    {
        [Header("Weighted Symbol Table")]
        [SerializeField] private List<SymbolWeightEntry> symbolWeights = new List<SymbolWeightEntry>();

        [Header("Debug Override (OFF by Default)")]
        [SerializeField] private bool forceAllSameSymbol;
        [SerializeField] private SymbolData forcedSymbol;

        /// <summary>
        /// Picks one weighted random SymbolData for each reel at the start of a spin.
        /// </summary>
        public SymbolData[] PickSpinResult(int reelCount)
        {
            if (reelCount <= 0)
            {
                return Array.Empty<SymbolData>();
            }

            var results = new SymbolData[reelCount];

            if (forceAllSameSymbol && forcedSymbol != null)
            {
                for (int i = 0; i < reelCount; i++)
                {
                    results[i] = forcedSymbol;
                }
                return results;
            }

            int totalWeight = CalculateTotalWeight();
            if (totalWeight <= 0)
            {
                Debug.LogWarning("[SlotRNG] No valid symbol weights configured.");
                return results;
            }

            for (int i = 0; i < reelCount; i++)
            {
                results[i] = PickSingleWeightedSymbol(totalWeight);
            }

            return results;
        }

        private int CalculateTotalWeight()
        {
            int total = 0;
            for (int i = 0; i < symbolWeights.Count; i++)
            {
                SymbolWeightEntry entry = symbolWeights[i];
                if (entry.symbol != null && entry.weight > 0)
                {
                    total += entry.weight;
                }
            }
            return total;
        }

        private SymbolData PickSingleWeightedSymbol(int totalWeight)
        {
            int roll = UnityEngine.Random.Range(0, totalWeight);
            int cumulative = 0;

            for (int i = 0; i < symbolWeights.Count; i++)
            {
                SymbolWeightEntry entry = symbolWeights[i];
                if (entry.symbol == null || entry.weight <= 0)
                {
                    continue;
                }

                cumulative += entry.weight;
                if (roll < cumulative)
                {
                    return entry.symbol;
                }
            }

            return null;
        }
    }
}
