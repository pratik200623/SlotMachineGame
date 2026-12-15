using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SlotMachineGame
{
    /// <summary>
    /// Manages a seamless vertical strip of symbol items inside a RectMask2D reel window.
    /// Spawns 3 visible rows plus 1 buffer symbol above and below so wrapping never pops or leaves gaps.
    /// </summary>
    public class ReelController : MonoBehaviour
    {
        [Header("Strip References")]
        [SerializeField] private RectTransform reelStrip;
        [SerializeField] private Image symbolItemPrefab;
        [SerializeField] private List<SymbolData> availableSymbols = new List<SymbolData>();

        [Header("Layout & Scrolling")]
        [SerializeField] private int visibleRowCount = 3;
        [SerializeField] private int bufferPerSide = 1;
        [SerializeField] private float rowSpacing = 70f;
        [SerializeField] private float scrollSpeed = 900f;
        [SerializeField] private int startingSymbolOffset;

        private readonly List<RectTransform> _slotRects = new List<RectTransform>();
        private readonly List<Image> _slotImages = new List<Image>();

        private bool _isScrolling;
        private float _totalStripHeight;
        private float _wrapBottomY;
        private float _wrapTopY;
        private int _topSymbolIndex;

        /// <summary>True while this reel strip is actively scrolling.</summary>
        public bool IsScrolling => _isScrolling;

        private void Awake()
        {
            InitializeStrip();
        }

        private void Update()
        {
            if (!_isScrolling || _slotRects.Count == 0)
            {
                return;
            }

            // Clamp dt so at most one slot crosses the wrap boundary per frame even on brief stalls.
            float deltaY = scrollSpeed * Mathf.Min(Time.deltaTime, 0.05f);
            ScrollSlots(deltaY);
        }

        /// <summary>Begins continuous vertical scrolling.</summary>
        public void StartScrolling()
        {
            if (_slotRects.Count == 0)
            {
                InitializeStrip();
            }

            _isScrolling = true;
        }

        /// <summary>Stops vertical scrolling and aligns visible symbols cleanly to the 3 row centers.</summary>
        public void StopScrolling()
        {
            _isScrolling = false;
            SnapSlotsToGrid();
        }

        /// <summary>Updates scroll speed in UI pixels per second.</summary>
        public void SetScrollSpeed(float speed)
        {
            scrollSpeed = Mathf.Max(0f, speed);
        }

        private void InitializeStrip()
        {
            if (reelStrip == null || symbolItemPrefab == null || availableSymbols.Count == 0)
            {
                Debug.LogWarning($"[ReelController] Missing setup references on {name}.", this);
                return;
            }

            // Remove static Step 2 placeholder children before spawning prefab strip.
            for (int i = reelStrip.childCount - 1; i >= 0; i--)
            {
                Destroy(reelStrip.GetChild(i).gameObject);
            }

            _slotRects.Clear();
            _slotImages.Clear();

            int totalSlots = visibleRowCount + (bufferPerSide * 2);
            _totalStripHeight = totalSlots * rowSpacing;
            _wrapBottomY = -(_totalStripHeight * 0.5f);
            _wrapTopY = _totalStripHeight * 0.5f;

            int symbolCount = availableSymbols.Count;
            _topSymbolIndex = PositiveMod(startingSymbolOffset, symbolCount);

            int halfSlots = totalSlots / 2;
            for (int i = 0; i < totalSlots; i++)
            {
                Image item = Instantiate(symbolItemPrefab, reelStrip);
                item.name = $"SymbolSlot_{i}";

                RectTransform rect = item.rectTransform;
                rect.anchoredPosition = new Vector2(0f, (halfSlots - i) * rowSpacing);

                int symbolIdx = PositiveMod(startingSymbolOffset + i, symbolCount);
                ApplySymbolVisual(item, availableSymbols[symbolIdx]);

                _slotRects.Add(rect);
                _slotImages.Add(item);
            }
        }

        private void ScrollSlots(float deltaY)
        {
            int symbolCount = availableSymbols.Count;

            for (int i = 0; i < _slotRects.Count; i++)
            {
                RectTransform rect = _slotRects[i];
                Vector2 pos = rect.anchoredPosition;
                pos.y -= deltaY;

                // Wrap bottom-most symbols above the top buffer while preserving exact row spacing.
                while (pos.y < _wrapBottomY)
                {
                    pos.y += _totalStripHeight;
                    _topSymbolIndex = PositiveMod(_topSymbolIndex - 1, symbolCount);
                    ApplySymbolVisual(_slotImages[i], availableSymbols[_topSymbolIndex]);
                }

                rect.anchoredPosition = pos;
            }
        }

        private void SnapSlotsToGrid()
        {
            if (_slotRects.Count == 0)
            {
                return;
            }

            // Find the symbol closest to center row (Y = 0) and shift the entire strip by that remainder.
            float closestY = _slotRects[0].anchoredPosition.y;
            float minAbsY = Mathf.Abs(closestY);

            for (int i = 1; i < _slotRects.Count; i++)
            {
                float y = _slotRects[i].anchoredPosition.y;
                float absY = Mathf.Abs(y);
                if (absY < minAbsY)
                {
                    minAbsY = absY;
                    closestY = y;
                }
            }

            for (int i = 0; i < _slotRects.Count; i++)
            {
                Vector2 pos = _slotRects[i].anchoredPosition;
                pos.y -= closestY;

                if (pos.y < _wrapBottomY)
                {
                    pos.y += _totalStripHeight;
                }
                else if (pos.y > _wrapTopY)
                {
                    pos.y -= _totalStripHeight;
                }

                _slotRects[i].anchoredPosition = pos;
            }
        }

        private static void ApplySymbolVisual(Image target, SymbolData data)
        {
            if (target == null || data == null)
            {
                return;
            }

            target.sprite = data.Sprite;
            target.preserveAspect = true;
        }

        private static int PositiveMod(int value, int modulus)
        {
            int r = value % modulus;
            return r < 0 ? r + modulus : r;
        }
    }
}
