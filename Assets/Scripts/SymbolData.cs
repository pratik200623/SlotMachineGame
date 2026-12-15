using UnityEngine;

namespace SlotMachineGame
{
    /// <summary>
    /// Identifies each slot symbol type across data assets, reels, and future payout rules.
    /// </summary>
    public enum SymbolType
    {
        Seven,
        Cherry,
        Bell,
        Bar
    }

    /// <summary>
    /// Data container for a single slot symbol.
    /// Stored as a ScriptableObject asset so symbol visuals and payout values
    /// stay decoupled from reel scrolling logic.
    /// </summary>
    [CreateAssetMenu(fileName = "SymbolData", menuName = "Slot Machine/Symbol Data")]
    public class SymbolData : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private SymbolType symbolType;
        [SerializeField] private string displayName;

        [Header("Visuals")]
        [SerializeField] private Sprite sprite;

        [Header("Economy (Used in Later Steps)")]
        [Min(1)]
        [SerializeField] private int basePayoutMultiplier = 1;

        /// <summary>Enum identifier for this symbol.</summary>
        public SymbolType SymbolType => symbolType;

        /// <summary>Human-readable name shown in logs or UI.</summary>
        public string DisplayName => displayName;

        /// <summary>Sprite rendered inside reel windows.</summary>
        public Sprite Sprite => sprite;

        /// <summary>Base multiplier applied when this symbol scores in later steps.</summary>
        public int BasePayoutMultiplier => basePayoutMultiplier;
    }
}
