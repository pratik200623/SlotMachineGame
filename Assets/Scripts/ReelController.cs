using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SlotMachineGame
{
    /// <summary>
    /// Controls a single slot reel's vertical symbol strip inside a RectMask2D window.
    /// Supports ease-in acceleration, seamless loop wrapping, controlled target stops,
    /// and overshoot bounce-back settling.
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
        [SerializeField] private float settleDuration = 0.65f;
        [SerializeField] private float overshootStrength = 1.45f;
        [SerializeField] private int startingSymbolOffset;

        [Header("Audio")]
        [SerializeField] private AudioManager audioManager;
        [SerializeField] private int reelIndex;

        private readonly List<RectTransform> _slotRects = new List<RectTransform>();
        private readonly List<Image> _slotImages = new List<Image>();
        private readonly List<SymbolData> _slotData = new List<SymbolData>();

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
        private bool _stopSoundPlayed;
        private SymbolData _targetSymbol;
        private Action _pendingCallback;
        private Action _pendingImpactCallback;

        /// <summary>Fired whenever this reel completes a spin and settles on center.</summary>
        public event Action<ReelController> OnSpinCompleted;

        /// <summary>True while this reel is spinning or settling.</summary>
        public bool IsScrolling => _state != ReelState.Idle;

        /// <summary>The SymbolData currently closest to the center payline row (Y = 0).</summary>
        public SymbolData CurrentCenterSymbol => GetCenterSymbol();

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
        /// Starts a full eased spin cycle and lands <paramref name="targetSymbol"/> on the center row.
        /// </summary>
        /// <param name="spinDuration">Total approximate duration before the reel settles.</param>
        /// <param name="targetSymbol">Optional target symbol to land dead-center (row index 1 / Y = 0).</param>
        /// <param name="onComplete">Optional callback invoked after the bounce-back settle finishes.</param>
        /// <param name="onImpact">Optional callback invoked at the visual stop impact peak (u >= 0.55).</param>
        public void Spin(float spinDuration, SymbolData targetSymbol = null, Action onComplete = null, Action onImpact = null)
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
            _pendingImpactCallback = onImpact;
            _stopSoundPlayed = false;
            _totalElapsed = 0f;
            _phaseElapsed = 0f;
            _landingSlotIndex = -1;
            _state = ReelState.Accelerating;
        }

        /// <summary>
        /// Returns the 3 currently visible symbols ordered [Top, Middle, Bottom].
        /// </summary>
        public SymbolData[] GetVisibleSymbols()
        {
            if (_slotRects.Count < 3)
            {
                return Array.Empty<SymbolData>();
            }

            // Sort slot indices top-to-bottom by anchoredPosition.y so row lookup stays independent of wrap order.
            var sortedIndices = new List<int>(_slotRects.Count);
            for (int i = 0; i < _slotRects.Count; i++)
            {
                sortedIndices.Add(i);
            }

            sortedIndices.Sort((a, b) => _slotRects[b].anchoredPosition.y.CompareTo(_slotRects[a].anchoredPosition.y));

            int firstVisible = bufferPerSide;
            if (firstVisible + 2 >= sortedIndices.Count)
            {
                return Array.Empty<SymbolData>();
            }

            return new[]
            {
                _slotData[sortedIndices[firstVisible]],
                _slotData[sortedIndices[firstVisible + 1]],
                _slotData[sortedIndices[firstVisible + 2]]
            };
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

        /// <summary>Returns the RectTransform of the symbol currently landed on the center payline row.</summary>
        public RectTransform GetCenterSlotRect()
        {
            int index = GetCenterSlotIndex();
            return index >= 0 ? _slotRects[index] : null;
        }

        private SymbolData GetCenterSymbol()
        {
            int index = GetCenterSlotIndex();
            return index >= 0 ? _slotData[index] : null;
        }

        private int GetCenterSlotIndex()
        {
            if (_slotRects.Count == 0)
            {
                return -1;
            }

            int closestIndex = 0;
            float minAbsY = Mathf.Abs(_slotRects[0].anchoredPosition.y);

            for (int i = 1; i < _slotRects.Count; i++)
            {
                float absY = Mathf.Abs(_slotRects[i].anchoredPosition.y);
                if (absY < minAbsY)
                {
                    minAbsY = absY;
                    closestIndex = i;
                }
            }

            return closestIndex;
        }

        private void UpdateAcceleration(float dt)
        {
            _phaseElapsed += dt;
            _totalElapsed += dt;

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

            // Assign targetSymbol only while the slot is off-screen above the RectMask2D (+140..+175).
            if (_targetSymbol != null)
            {
                ApplySymbolData(wrappedSlotIndex, _targetSymbol);
            }

            _landingSlotIndex = wrappedSlotIndex;

            // Moving down by startY brings this top-buffer slot from +startY dead-center onto Y = 0.
            _settleTotalTravel = _slotRects[wrappedSlotIndex].anchoredPosition.y;
            _settleMoved = 0f;
            _phaseElapsed = 0f;
            _state = ReelState.Settling;
        }

        private void UpdateSettle(float dt)
        {
            _phaseElapsed += dt;
            float u = Mathf.Clamp01(_phaseElapsed / Mathf.Max(0.01f, settleDuration));

            float easedProgress = EvaluateEaseOutBack(u, overshootStrength);
            float targetMoved = _settleTotalTravel * easedProgress;
            float step = targetMoved - _settleMoved;
            _settleMoved = targetMoved;

            ScrollSlots(step);

            // Fire stop SFX at the center/overshoot impact peak rather than waiting for the bounce tail.
            if (!_stopSoundPlayed && u >= 0.55f)
            {
                _stopSoundPlayed = true;
                audioManager?.PlayReelStop(reelIndex);

                Action impactCallback = _pendingImpactCallback;
                _pendingImpactCallback = null;
                impactCallback?.Invoke();
            }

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
            _slotData.Clear();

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

                _slotRects.Add(item.rectTransform);
                _slotImages.Add(item);
                _slotData.Add(null);

                int symbolIdx = PositiveMod(startingSymbolOffset + i, symbolCount);
                ApplySymbolData(i, availableSymbols[symbolIdx]);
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

                while (pos.y < _wrapBottomY)
                {
                    pos.y += _totalStripHeight;
                    _topSymbolIndex = PositiveMod(_topSymbolIndex - 1, symbolCount);

                    if (i != _landingSlotIndex)
                    {
                        ApplySymbolData(i, availableSymbols[_topSymbolIndex]);
                    }

                    onSlotWrappedToTop?.Invoke(i);
                }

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

        private void ApplySymbolData(int slotIndex, SymbolData data)
        {
            if (slotIndex < 0 || slotIndex >= _slotImages.Count || data == null)
            {
                return;
            }

            _slotData[slotIndex] = data;
            Image target = _slotImages[slotIndex];
            if (target != null)
            {
                target.sprite = data.Sprite;
                target.preserveAspect = true;
            }
        }

        private static float EvaluateEaseOutBack(float u, float strength)
        {
            float c3 = strength + 1f;
            float t = u - 1f;
            return 1f + (c3 * t * t * t) + (strength * t * t);
        }

        private static int PositiveMod(int value, int modulus)
        {
            int r = value % modulus;
            return r < 0 ? r + modulus : r;
        }
    }
}
