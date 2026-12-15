using System;
using UnityEngine;

namespace SlotMachineGame
{
    /// <summary>
    /// Manages all game sound effects using two dedicated AudioSource components:
    /// one for one-shot SFX and one for the looping reel spin sound.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        [Header("Audio Sources")]
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioSource spinLoopSource;

        [Header("Sound Clips")]
        [SerializeField] private AudioClip buttonClickClip;
        [SerializeField] private AudioClip leverPullClip;
        [SerializeField] private AudioClip reelSpinClip;
        [SerializeField] private AudioClip reelStopClip;
        [SerializeField] private AudioClip winSmallClip;
        [SerializeField] private AudioClip winBigClip;

        [Header("Settings")]
        [SerializeField] private float reelStopBasePitch = 1f;
        [SerializeField] private float reelStopPitchStep = 0.08f;

        /// <summary>True when all sound effects are muted.</summary>
        public bool IsMuted { get; private set; }

        /// <summary>Fired whenever mute state changes.</summary>
        public event Action<bool> OnMuteChanged;

        private void Awake()
        {
            ApplyMuteState();
        }

        /// <summary>Plays a crisp UI click sound.</summary>
        public void PlayButtonClick()
        {
            PlayOneShot(buttonClickClip, 0.85f, 1f);
        }

        /// <summary>Plays the mechanical lever pull sound.</summary>
        public void PlayLeverPull()
        {
            PlayOneShot(leverPullClip, 0.95f, 1f);
        }

        /// <summary>Plays the reel stop thud with a subtle ascending pitch per reel index.</summary>
        public void PlayReelStop(int reelIndex)
        {
            float pitch = reelStopBasePitch + (Mathf.Max(0, reelIndex) * reelStopPitchStep);
            PlayOneShot(reelStopClip, 0.95f, pitch);
        }

        /// <summary>Plays the cheerful 2-of-a-kind chime.</summary>
        public void PlaySmallWin()
        {
            PlayOneShot(winSmallClip, 1f, 1f);
        }

        /// <summary>Plays the celebratory 3-of-a-kind jackpot fanfare.</summary>
        public void PlayBigWin()
        {
            PlayOneShot(winBigClip, 1f, 1f);
        }

        /// <summary>Starts the looping reel spin hum/tick sound.</summary>
        public void StartReelSpinLoop()
        {
            if (spinLoopSource == null || reelSpinClip == null)
            {
                return;
            }

            spinLoopSource.clip = reelSpinClip;
            spinLoopSource.loop = true;
            spinLoopSource.volume = 0.45f;
            spinLoopSource.mute = IsMuted;

            if (!spinLoopSource.isPlaying)
            {
                spinLoopSource.Play();
            }
        }

        /// <summary>Stops the looping reel spin sound.</summary>
        public void StopReelSpinLoop()
        {
            if (spinLoopSource != null && spinLoopSource.isPlaying)
            {
                spinLoopSource.Stop();
            }
        }

        /// <summary>Toggles audio mute on/off and notifies UI listeners.</summary>
        public void ToggleMute()
        {
            IsMuted = !IsMuted;
            ApplyMuteState();
            OnMuteChanged?.Invoke(IsMuted);
        }

        private void PlayOneShot(AudioClip clip, float volume, float pitch)
        {
            if (IsMuted || sfxSource == null || clip == null)
            {
                return;
            }

            sfxSource.pitch = pitch;
            sfxSource.PlayOneShot(clip, volume);
        }

        private void ApplyMuteState()
        {
            if (sfxSource != null)
            {
                sfxSource.mute = IsMuted;
            }

            if (spinLoopSource != null)
            {
                spinLoopSource.mute = IsMuted;
            }
        }
    }
}
