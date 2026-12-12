using System.Collections;
using UnityEngine;

namespace Shadowbound
{
    /// <summary>Resources/Music içinden menüde menu, odada dungeon, gothic veya boss parçasını döngüde çalar.</summary>
    [RequireComponent(typeof(AudioSource))]
    public class Music : MonoBehaviour
    {
        const float FadeTime = .8f;

        AudioSource source;
        AudioClip target;
        float fade;

        void Awake()
        {
            source = GetComponent<AudioSource>();
            source.loop = true;
            source.playOnAwake = false;
        }

        void Update() => source.volume = fade * GameSettings.MusicVolume;

        public void EnterRoom(RoomDef room)
        {
            bool boss = room.enemies.Contains(UnitKind.Centaur) || room.enemies.Contains(UnitKind.Vizier);
            SwitchTo(Resources.Load<AudioClip>("Music/" + (boss ? "boss" : room.zone.ToString().ToLowerInvariant())));
        }

        public void PlayMenu() => SwitchTo(Resources.Load<AudioClip>("Music/menu"));

        public void Stop() => SwitchTo(null);

        void SwitchTo(AudioClip next)
        {
            if (target == next) return;
            target = next;
            StopAllCoroutines();
            StartCoroutine(Crossfade(next));
        }

        IEnumerator Crossfade(AudioClip next)
        {
            float from = source.isPlaying ? fade : 0;
            if (from > 0) yield return ViewUtil.Tween(FadeTime, t => fade = from * (1 - t));
            source.clip = next;
            fade = 0;
            if (next == null)
            {
                source.Stop();
                yield break;
            }
            source.Play();
            yield return ViewUtil.Tween(FadeTime, t => fade = t);
        }
    }
}
