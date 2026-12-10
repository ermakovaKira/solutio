using System;
using UnityEngine;

namespace Solutio.Settings
{
    /// <summary>
    /// Громкость музыки и звуков на устройстве (PlayerPrefs, значения 0..1).
    /// Громкость звуков применяется к AudioListener сразу при загрузке игры.
    /// Музыкальные источники берут значение из MusicVolume и подписываются на OnChanged.
    /// </summary>
    public static class AudioSettings
    {
        private const string MusicKey = "solutio.audio.music";
        private const string SfxKey = "solutio.audio.sfx";
        private const float DefaultVolume = 0.8f;

        public static event Action OnChanged;

        public static float MusicVolume { get; private set; } = DefaultVolume;
        public static float SfxVolume { get; private set; } = DefaultVolume;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Load()
        {
            MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, DefaultVolume));
            SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxKey, DefaultVolume));
            Apply();
        }

        public static void SetMusic(float value)
        {
            MusicVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(MusicKey, MusicVolume);
            Apply();
        }

        public static void SetSfx(float value)
        {
            SfxVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(SfxKey, SfxVolume);
            Apply();
        }

        public static void Save()
        {
            PlayerPrefs.Save();
        }

        private static void Apply()
        {
            AudioListener.volume = SfxVolume;
            OnChanged?.Invoke();
        }
    }
}
