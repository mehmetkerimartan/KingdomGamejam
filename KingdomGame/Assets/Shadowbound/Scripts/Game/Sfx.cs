using System;
using System.Collections.Generic;
using UnityEngine;

namespace Shadowbound
{
    /// <summary>Her ses Resources/Sounds altındaki aynı adlı klasörden çalar. Click: arayüz düğmeleri, Cast: büyü.</summary>
    public enum Sound { Move, Cut, Hit, Hurt, Die, Soul, Step, Card, Win, Lose, Click, Cast }

    /// <summary>Resources/Sounds/cut gibi her sesin klasöründen rastgele bir kayıt çalar.</summary>
    [RequireComponent(typeof(AudioSource))]
    public class Sfx : MonoBehaviour
    {
        const float BaseVolume = .6f;

        readonly Dictionary<Sound, AudioClip[]> clips = new Dictionary<Sound, AudioClip[]>();
        AudioSource source;

        void Awake()
        {
            source = GetComponent<AudioSource>();
            foreach (Sound sound in Enum.GetValues(typeof(Sound)))
                clips[sound] = Resources.LoadAll<AudioClip>("Sounds/" + sound.ToString().ToLowerInvariant());
        }

        public void Play(Sound sound)
        {
            AudioClip[] options = clips[sound];
            if (options.Length == 0) return;
            source.pitch = UnityEngine.Random.Range(.95f, 1.05f);
            source.PlayOneShot(options[UnityEngine.Random.Range(0, options.Length)], BaseVolume * GameSettings.SfxVolume);
        }
    }
}
