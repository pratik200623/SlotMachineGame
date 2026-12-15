using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SlotMachineGame
{
    /// <summary>
    /// Simple Step 3 test harness: toggles all reels scrolling on/off when clicking
    /// LeverPullButton or pressing Space via the new Input System.
    /// </summary>
    public class ReelScrollTester : MonoBehaviour
    {
        [Header("Step 3 Test References")]
        [SerializeField] private ReelController[] reels;
        [SerializeField] private Button leverPullButton;

        private bool _isTestingScroll;

        private void OnEnable()
        {
            if (leverPullButton != null)
            {
                leverPullButton.onClick.AddListener(ToggleScrolling);
            }
        }

        private void OnDisable()
        {
            if (leverPullButton != null)
            {
                leverPullButton.onClick.RemoveListener(ToggleScrolling);
            }
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
            {
                ToggleScrolling();
            }
        }

        /// <summary>Toggles StartScrolling / StopScrolling across all assigned reels.</summary>
        public void ToggleScrolling()
        {
            if (reels == null || reels.Length == 0)
            {
                return;
            }

            _isTestingScroll = !_isTestingScroll;

            foreach (ReelController reel in reels)
            {
                if (reel == null)
                {
                    continue;
                }

                if (_isTestingScroll)
                {
                    reel.StartScrolling();
                }
                else
                {
                    reel.StopScrolling();
                }
            }
        }
    }
}
