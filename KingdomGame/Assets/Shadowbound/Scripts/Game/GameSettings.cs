using UnityEngine;

namespace Shadowbound
{
    /// <summary>Oyuncunun ayarları; oyun kapansa da saklanır.</summary>
    public static class GameSettings
    {
        static float? music, sfx;

        public static float MusicVolume
        {
            get => music ??= PlayerPrefs.GetFloat("music", .7f);
            set => PlayerPrefs.SetFloat("music", (music = Mathf.Clamp01(value)).Value);
        }

        public static float SfxVolume
        {
            get => sfx ??= PlayerPrefs.GetFloat("sfx", 1f);
            set => PlayerPrefs.SetFloat("sfx", (sfx = Mathf.Clamp01(value)).Value);
        }
    }
}
