using UnityEngine;
using UnityEngine.Audio;

namespace Yasin.AudioSystem2
{
    /// <summary>Asset that contains related sounds as sub-assets, and the settings they share.</summary>
    /// <remarks>Does not reference its sounds, so using one of them does not load the clips of the others.</remarks>
    [CreateAssetMenu(fileName = "NewSounds", menuName = "AudioSystem 2/Sound Group")]
    public sealed class SoundGroup : ScriptableObject
    {
        [SerializeField, Range(0f, 1f), Tooltip("Multiplied with the volume of each sound.")]
        internal float volume = 1f;

        [SerializeField] internal SoundSettings settings = SoundSettings.Default;

        [SerializeField, Tooltip("Keep playing while AudioListener.pause is true. Use it for menu sounds.")]
        internal bool playWhilePaused;

        [SerializeField, Tooltip("Optional. Routes the sounds through an Audio Mixer.")]
        internal AudioMixerGroup mixerGroup;
    }
}
