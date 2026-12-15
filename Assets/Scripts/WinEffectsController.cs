using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SlotMachineGame
{
    /// <summary>
    /// Handles WebGL-safe UI visual polish for wins:
    /// winning symbol scale pulsing, center payline highlight, WIN count-up,
    /// and a lightweight UI burst on Big Wins.
    /// </summary>
    public class WinEffectsController : MonoBehaviour
    {
        private sealed class BurstParticle
        {
            public RectTransform Rect;
            public Image Image;
            public Vector2 Velocity;
            public float AngularSpeed;
            public float Lifetime;
            public float Elapsed;
        }

        [Header("Scene Visual References")]
        [SerializeField] private Image paylineHighlight;
        [SerializeField] private RectTransform burstContainer;
        [SerializeField] private Sprite burstParticleSprite;

        [Header("Pulse & Count-Up Settings")]
        [SerializeField] private float countUpDuration = 0.5f;
        [SerializeField] private float pulseDuration = 1.6f;
        [SerializeField] private float pulsePeakScale = 1.24f;

        [Header("Big Win UI Burst")]
        [SerializeField] private int burstCount = 20;
        [SerializeField] private float burstGravity = 680f;

        private readonly List<RectTransform> _pulsingSymbols = new List<RectTransform>();
        private readonly List<BurstParticle> _activeBurstParticles = new List<BurstParticle>();

        private Coroutine _pulseCoroutine;
        private Coroutine _countUpCoroutine;
        private Coroutine _burstCoroutine;

        private void Awake()
        {
            if (paylineHighlight != null)
            {
                paylineHighlight.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// Highlights winning center-row symbols (Reels 0..1 for 2-of-a-kind, all 3 for Big Win)
        /// and launches the Big Win UI burst on 3-of-a-kind.
        /// </summary>
        public void PlayWinEffects(ReelController[] reels, int matchCount, bool isBigWin)
        {
            StopPulseEffects();

            if (reels != null && matchCount > 0)
            {
                int highlightCount = Mathf.Min(matchCount, reels.Length);
                for (int i = 0; i < highlightCount; i++)
                {
                    RectTransform centerRect = reels[i] != null ? reels[i].GetCenterSlotRect() : null;
                    if (centerRect != null)
                    {
                        _pulsingSymbols.Add(centerRect);
                    }
                }
            }

            _pulseCoroutine = StartCoroutine(AnimateWinPulseRoutine(isBigWin));

            if (isBigWin)
            {
                StartBigWinBurst();
            }
        }

        /// <summary>Smoothly rolls the WIN TextMeshPro label up from 0 to targetAmount.</summary>
        public void AnimateWinCountUp(TextMeshProUGUI winLabel, int targetAmount)
        {
            if (winLabel == null)
            {
                return;
            }

            StopCountUp();
            _countUpCoroutine = StartCoroutine(CountUpRoutine(winLabel, targetAmount));
        }

        /// <summary>Stops any active WIN text count-up animation.</summary>
        public void StopCountUp()
        {
            if (_countUpCoroutine != null)
            {
                StopCoroutine(_countUpCoroutine);
                _countUpCoroutine = null;
            }
        }

        /// <summary>Clears all win highlights, symbol scales, count-up coroutines, and burst sprites.</summary>
        public void ResetWinEffects()
        {
            StopPulseEffects();
            StopCountUp();
            ClearBurstParticles();
        }

        private IEnumerator AnimateWinPulseRoutine(bool isBigWin)
        {
            if (paylineHighlight != null)
            {
                paylineHighlight.gameObject.SetActive(true);
            }

            float elapsed = 0f;
            float duration = isBigWin ? pulseDuration * 1.35f : pulseDuration;
            Color basePaylineColor = new Color(1f, 0.85f, 0.25f, 0.45f);

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float wave = 0.5f - 0.5f * Mathf.Cos(elapsed * Mathf.PI * 5f);
                float scale = Mathf.Lerp(1f, pulsePeakScale, wave);

                for (int i = 0; i < _pulsingSymbols.Count; i++)
                {
                    if (_pulsingSymbols[i] != null)
                    {
                        _pulsingSymbols[i].localScale = new Vector3(scale, scale, 1f);
                    }
                }

                if (paylineHighlight != null)
                {
                    Color c = basePaylineColor;
                    c.a = Mathf.Lerp(0.15f, 0.55f, wave);
                    paylineHighlight.color = c;
                }

                yield return null;
            }

            ResetSymbolScales();
            if (paylineHighlight != null)
            {
                paylineHighlight.gameObject.SetActive(false);
            }
            _pulseCoroutine = null;
        }

        private IEnumerator CountUpRoutine(TextMeshProUGUI winLabel, int targetAmount)
        {
            float duration = Mathf.Max(0.05f, countUpDuration);
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                int displayed = Mathf.RoundToInt(Mathf.Lerp(0f, targetAmount, eased));
                winLabel.text = $"{displayed} G";
                yield return null;
            }

            winLabel.text = $"{targetAmount} G";
            _countUpCoroutine = null;
        }

        private void StartBigWinBurst()
        {
            if (burstContainer == null || burstParticleSprite == null)
            {
                return;
            }

            ClearBurstParticles();
            _burstCoroutine = StartCoroutine(AnimateBurstRoutine());
        }

        private IEnumerator AnimateBurstRoutine()
        {
            for (int i = 0; i < burstCount; i++)
            {
                var go = new GameObject($"WinBurst_{i}");
                RectTransform rt = go.AddComponent<RectTransform>();
                rt.SetParent(burstContainer, false);
                rt.anchoredPosition = new Vector2(Random.Range(-140f, 140f), Random.Range(-30f, 70f));
                float size = Random.Range(28f, 52f);
                rt.sizeDelta = new Vector2(size, size);

                Image img = go.AddComponent<Image>();
                img.sprite = burstParticleSprite;
                img.preserveAspect = true;
                img.raycastTarget = false;
                img.color = i % 2 == 0
                    ? new Color(1f, 0.88f, 0.28f, 1f)
                    : new Color(1f, 0.68f, 0.15f, 1f);

                float angle = Random.Range(25f, 155f) * Mathf.Deg2Rad;
                float speed = Random.Range(320f, 720f);

                _activeBurstParticles.Add(new BurstParticle
                {
                    Rect = rt,
                    Image = img,
                    Velocity = new Vector2(Mathf.Cos(angle) * speed, Mathf.Sin(angle) * speed),
                    AngularSpeed = Random.Range(-360f, 360f),
                    Lifetime = Random.Range(0.85f, 1.25f),
                    Elapsed = 0f
                });
            }

            while (_activeBurstParticles.Count > 0)
            {
                float dt = Time.deltaTime;
                for (int i = _activeBurstParticles.Count - 1; i >= 0; i--)
                {
                    BurstParticle p = _activeBurstParticles[i];
                    p.Elapsed += dt;

                    if (p.Elapsed >= p.Lifetime || p.Rect == null)
                    {
                        if (p.Rect != null)
                        {
                            Destroy(p.Rect.gameObject);
                        }
                        _activeBurstParticles.RemoveAt(i);
                        continue;
                    }

                    p.Velocity.y -= burstGravity * dt;
                    p.Rect.anchoredPosition += p.Velocity * dt;
                    p.Rect.Rotate(0f, 0f, p.AngularSpeed * dt);

                    float alpha = 1f - Mathf.Clamp01(p.Elapsed / p.Lifetime);
                    Color c = p.Image.color;
                    c.a = alpha;
                    p.Image.color = c;
                }

                yield return null;
            }

            _burstCoroutine = null;
        }

        private void StopPulseEffects()
        {
            if (_pulseCoroutine != null)
            {
                StopCoroutine(_pulseCoroutine);
                _pulseCoroutine = null;
            }

            ResetSymbolScales();

            if (paylineHighlight != null)
            {
                paylineHighlight.gameObject.SetActive(false);
            }
        }

        private void ResetSymbolScales()
        {
            for (int i = 0; i < _pulsingSymbols.Count; i++)
            {
                if (_pulsingSymbols[i] != null)
                {
                    _pulsingSymbols[i].localScale = Vector3.one;
                }
            }
            _pulsingSymbols.Clear();
        }

        private void ClearBurstParticles()
        {
            if (_burstCoroutine != null)
            {
                StopCoroutine(_burstCoroutine);
                _burstCoroutine = null;
            }

            for (int i = 0; i < _activeBurstParticles.Count; i++)
            {
                if (_activeBurstParticles[i].Rect != null)
                {
                    Destroy(_activeBurstParticles[i].Rect.gameObject);
                }
            }
            _activeBurstParticles.Clear();
        }
    }
}
