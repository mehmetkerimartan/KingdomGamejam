using System.Linq;
using UnityEngine;

namespace Shadowbound
{
    public static class GameSettings
    {
        public static readonly float[] Speeds = { 1f, 1.5f, 2f };

        const float DefaultMusic = .7f, DefaultSfx = 1f, DefaultSpeed = 1f;

        static float? music, sfx, speed;
        static bool? shake;

        public static float MusicVolume
        {
            get => music ??= PlayerPrefs.GetFloat("music", DefaultMusic);
            set => PlayerPrefs.SetFloat("music", (music = Mathf.Clamp01(value)).Value);
        }

        public static float SfxVolume
        {
            get => sfx ??= PlayerPrefs.GetFloat("sfx", DefaultSfx);
            set => PlayerPrefs.SetFloat("sfx", (sfx = Mathf.Clamp01(value)).Value);
        }

        public static float GameSpeed
        {
            get => speed ??= Nearest(PlayerPrefs.GetFloat("speed", DefaultSpeed));
            set => PlayerPrefs.SetFloat("speed", (speed = Nearest(value)).Value);
        }

        public static bool ScreenShake
        {
            get => shake ??= PlayerPrefs.GetInt("shake", 1) == 1;
            set => PlayerPrefs.SetInt("shake", (shake = value).Value ? 1 : 0);
        }

        public static void ResetDefaults()
        {
            MusicVolume = DefaultMusic;
            SfxVolume = DefaultSfx;
            GameSpeed = DefaultSpeed;
            ScreenShake = true;
        }

        public static void Save() => PlayerPrefs.Save();

        static float Nearest(float value) => Speeds.OrderBy(s => Mathf.Abs(s - value)).First();
    }
}
