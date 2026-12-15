using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SlotMachineGame
{
    /// <summary>
    /// Controls a single slot reel's vertical symbol strip inside a RectMask2D window.
    /// Supports smooth ease-in acceleration, seamless loop wrapping, and overshoot bounce-back settle.
    /// </summary>
    public class ReelController : MonoBehaviour
    {
        private enum ReelState
        {
            Idle,
            Accelerating,
            Spinning,
            WaitingForTopWrap,
            Settling
        }

        [Header("Strip References")]
        [SerializeField] private RectTransform reelStrip;
        [SerializeField] private Image symbolItemPrefab;
        [SerializeField] private List<SymbolData> availableSymbols = new List<SymbolData>();

        [Header("Layout & Timing")]
        [SerializeField] private int visibleRowCount = 3;
        [SerializeField] private int bufferPerSide = 1;
        [SerializeField] private float rowSpacing = 70f;
        [SerializeField] private float scrollSpeed = 1150f;
        [SerializeField] private float accelDuration = 0.22f;
        [SerializeField] private float settleDuration = 0.78f;
        [SerializeField] private float overshootStrength = 1.15f;
        [SerializeField] private int startingSymbolOffset;

        private readonly List<RectTransform> _slotRects = new List<RectTransform>();
        private readonly List<Image> _slotImages = new List<Image>();

        private ReelState _state = ReelState.Idle;
        private float _totalStripHeight;
        private float _wrapBottomY;
        private float _wrapTopY;
        private int _topSymbolIndex;

        private float _spinDuration;
        private float _totalElapsed;
        private float _phaseElapsed;
        private float _settleTotalTravel;
        private float _settleMoved;
        private int _landingSlotIndex = -1;
        private SymbolData _targetSymbol;
        private Action _pendingCallback;

        /// <summary>Fired whenever this reel completes a spin and settles on center.</summary>
        public event Action<ReelController> OnSpinCompleted;

        /// <summary>True while this reel is spinning or settling.</summary>
        public bool IsScrolling => _state != ReelState.Idle;

        private void Awake()
        {
            InitializeStrip();
        }

        private void Update()
        {
            if (_state == ReelState.Idle || _slotRects.Count == 0)
            {
                return;
            }

            // Clamp deltaTime so at most one slot crosses the wrap boundary per frame on brief stalls.
            float dt = Mathf.Min(Time.deltaTime, 0.045f);

            switch (_state)
            {
                case ReelState.Accelerating:
                    UpdateAcceleration(dt);
                    break;

                case ReelState.Spinning:
                    UpdateSteadySpin(dt);
                    break;

                case ReelState.WaitingForTopWrap:
                    // Wait up to one row cycle for a fresh off-screen slot to wrap to the top buffer.
                    ScrollSlots(scrollSpeed * dt, BeginSettleFromWrappedSlot);
                    break;

                case ReelState.Settling:
                    UpdateSettle(dt);
                    break;
            }
        }

        /// <summary>
        /// Starts a full eased spin cycle for the given duration and settles smoothly onto the 3 visible rows.
        /// </summary>
        /// <param name="spinDuration">Total approximate duration before the reel settles.</param>
        /// <param name="targetSymbol">Optional symbol to land in the middle payline row (used by Step 5 RNG).</param>
        /// <param name="onComplete">Optional callback invoked after the bounce-back settle finishes.</param>
        public void Spin(float spinDuration, SymbolData targetSymbol = null, Action onComplete = null)
        {
            if (IsScrolling)
            {
                return;
            }

            if (_slotRects.Count == 0)
            {
                InitializeStrip();
            }

            _spinDuration = Mathf.Max(accelDuration + settleDuration + 0.1f, spinDuration);
            _targetSymbol = targetSymbol;
            _pendingCallback = onComplete;
            _totalElapsed = 0f;
            _phaseElapsed = 0f;
            _landingSlotIndex = -1;
            _state = ReelState.Accelerating;
        }

        /// <summary>Starts continuous steady scrolling without automatic stop.</summary>
        public void StartScrolling()
        {
            if (_slotRects.Count == 0)
            {
                InitializeStrip();
            }

            _landingSlotIndex = -1;
            _state = ReelState.Spinning;
        }

        /// <summary>Stops scrolling immediately and aligns slots to the 3 visible rows.</summary>
        public void StopScrolling()
        {
            _state = ReelState.Idle;
            _landingSlotIndex = -1;
            SnapSlotsToGrid();
        }

        /// <summary>Updates full spin speed in UI pixels per second.</summary>
        public void SetScrollSpeed(float speed)
        {
            scrollSpeed = Mathf.Max(0f, speed);
        }

        private void UpdateAcceleration(float dt)
        {
            _phaseElapsed += dt;
            _totalElapsed += dt;

            // Quadratic ease-in: speed ramps smoothly from 0 up to full scrollSpeed.
            float u = Mathf.Clamp01(_phaseElapsed / Mathf.Max(0.01f, accelDuration));
            float currentSpeed = scrollSpeed * (u * u);
            ScrollSlots(currentSpeed * dt);

            if (u >= 1f)
            {
                _state = ReelState.Spinning;
            }
        }

        private void UpdateSteadySpin(float dt)
        {
            _totalElapsed += dt;
            ScrollSlots(scrollSpeed * dt);

            float steadyEndTime = Mathf.Max(accelDuration, _spinDuration - settleDuration);
            if (_totalElapsed >= steadyEndTime)
            {
                _state = ReelState.WaitingForTopWrap;
            }
        }

        private void BeginSettleFromWrappedSlot(int wrappedSlotIndex)
        {
            if (_state != ReelState.WaitingForTopWrap)
            {
                return;
            }

            // Override the newly wrapped off-screen slot (+140..+175) so targetSymbol never pops in visibly.
            if (_targetSymbol != null)
            {
                ApplySymbolVisual(_slotImages[wrappedSlotIndex], _targetSymbol);
            }

            _landingSlotIndex = wrappedSlotIndex;

            // Distance needed for this top-buffer slot to travel down and land dead-center at Y = 0.
            float startY = _slotRects[wrappedSlotIndex].anchoredPosition.y;
            _settleTotalTravel = startY + (2f * rowSpacing);
            _settleMoved = 0f;
            _phaseElapsed = 0f;
            _state = ReelState.Settling;
        }

        private void UpdateSettle(float dt)
        {
            _phaseElapsed += dt;
            float u = Mathf.Clamp01(_phaseElapsed / Mathf.Max(0.01f, settleDuration));

            // EaseOutBack overshoots slightly past 1.0 (~5%) then bounces smoothly back to 1.0.
            float easedProgress = EvaluateEaseOutBack(u, overshootStrength);
            float targetMoved = _settleTotalTravel * easedProgress;
            float step = targetMoved - _settleMoved;
            _settleMoved = targetMoved;

            ScrollSlots(step);

            if (u >= 1f)
            {
                SnapSlotsToGrid();
                _landingSlotIndex = -1;
                _state = ReelState.Idle;

                Action callback = _pendingCallback;
                _pendingCallback = null;
                callback?.Invoke();
                OnSpinCompleted?.Invoke(this);
            }
        }

        private void InitializeStrip()
        {
            if (reelStrip == null || symbolItemPrefab == null || availableSymbols.Count == 0)
            {
                Debug.LogWarning($"[ReelController] Missing setup references on {name}.", this);
                return;
            }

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
                item.rectTransform.anchoredPosition = new Vector2(0f, (halfSlots - i) * rowSpacing);

                int symbolIdx = PositiveMod(startingSymbolOffset + i, symbolCount);
                ApplySymbolVisual(item, availableSymbols[symbolIdx]);

                _slotRects.Add(item.rectTransform);
                _slotImages.Add(item);
            }
        }

        private void ScrollSlots(float deltaY, Action<int> onSlotWrappedToTop = null)
        {
            int symbolCount = availableSymbols.Count;

            for (int i = 0; i < _slotRects.Count; i++)
            {
                RectTransform rect = _slotRects[i];
                Vector2 pos = rect.anchoredPosition;
                pos.y -= deltaY;

                // Wrapping by exact totalStripHeight keeps inter-symbol spacing constant across all framerates.
                while (pos.y < _wrapBottomY)
                {
                    pos.y += _totalStripHeight;
                    _topSymbolIndex = PositiveMod(_topSymbolIndex - 1, symbolCount);

                    if (i != _landingSlotIndex)
                    {
                        ApplySymbolVisual(_slotImages[i], availableSymbols[_topSymbolIndex]);
                    }

                    onSlotWrappedToTop?.Invoke(i);
                }

                // Guard against upward overshoot crossing top wrap boundary.
                while (pos.y > _wrapTopY)
                {
                    pos.y -= _totalStripHeight;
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

        private static float EvaluateEaseOutBack(float u, float strength)
        {
            float c3 = strength + 1f;
            float t = u - 1f;
            return 1f + (c3 * t * t * t) + (strength * t * t);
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
