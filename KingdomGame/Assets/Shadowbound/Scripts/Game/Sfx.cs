using System;
using System.Collections.Generic;
using UnityEngine;

namespace Shadowbound
{
    public enum Sound { Move, Cut, Hit, Hurt, Die, Soul, Step, Card, Win, Lose, Click, Cast }

    [RequireComponent(typeof(AudioSource))]
    public class Sfx : MonoBehaviour
    {
        const float BaseVolume = .6f;
        const int MaxLayers = 6;

        readonly Dictionary<Sound, AudioClip[]> clips = new Dictionary<Sound, AudioClip[]>();
        AudioSource source;
        readonly List<AudioSource> layers = new List<AudioSource>();

        void Awake()
        {
            source = GetComponent<AudioSource>();
            layers.Add(source);
            foreach (Sound sound in Enum.GetValues(typeof(Sound)))
                clips[sound] = Resources.LoadAll<AudioClip>("Sounds/" + sound.ToString().ToLowerInvariant());
        }

        public void Play(Sound sound) => Play(sound, 1f, 1f);

        // PlayOneShot kaynağın o anki perdesini kullanır; aynı karede üst üste binen katmanlar ayrı kaynaktan çalar.
        public void Play(Sound sound, float pitch, float volume)
        {
            AudioClip[] options = clips[sound];
            if (options.Length == 0) return;
            AudioSource player = Free();
            player.pitch = pitch * UnityEngine.Random.Range(.95f, 1.05f);
            player.PlayOneShot(options[UnityEngine.Random.Range(0, options.Length)], BaseVolume * volume * GameSettings.SfxVolume);
        }

        AudioSource Free()
        {
            foreach (AudioSource s in layers)
                if (!s.isPlaying) return s;
            if (layers.Count >= MaxLayers) return layers[layers.Count - 1];
            AudioSource extra = gameObject.AddComponent<AudioSource>();
            extra.playOnAwake = false;
            extra.outputAudioMixerGroup = source.outputAudioMixerGroup;
            layers.Add(extra);
            return extra;
        }
    }
}
