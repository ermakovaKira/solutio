using UnityEngine;
using UnityEngine.Audio;
using SettingsAudio = Solutio.Settings.AudioSettings;

namespace Solutio.Audio
{
    /// <summary>Перевод линейной громкости 0..1 в децибелы микшера (чистая логика, без Unity-зависимостей состояния).</summary>
    public static class VolumeConversion
    {
        public const float MinDecibels = -80f;

        public static float ToDecibels(float linear)
        {
            float v = Mathf.Clamp01(linear);
            return v <= 0.0001f ? MinDecibels : Mathf.Max(MinDecibels, 20f * Mathf.Log10(v));
        }
    }

    /// <summary>
    /// Аудио-контроллер: подключает громкости из AudioSettings к группам микшера SolutioMixer
    /// (Resources/Audio/SolutioMixer: Master, Music, SFX). Создаётся автоматически и живёт между сценами.
    /// Если микшер не найден — громкость звуков применяется через AudioListener.volume.
    /// </summary>
    public sealed class SolutioAudioController : MonoBehaviour
    {
        public const string MixerResourcePath = "Audio/SolutioMixer";
        public const string MusicParameter = "MusicVolume";
        public const string SfxParameter = "SfxVolume";

        private static SolutioAudioController _instance;

        private AudioMixer _mixer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (_instance != null)
            {
                return;
            }

            GameObject go = new GameObject("SolutioAudioController");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<SolutioAudioController>();
        }

        private void Awake()
        {
            _mixer = Resources.Load<AudioMixer>(MixerResourcePath);
            if (_mixer == null)
            {
                Debug.LogWarning($"[Audio] Микшер Resources/{MixerResourcePath} не найден: громкость звуков через AudioListener.");
            }
        }

        private void OnEnable()
        {
            SettingsAudio.OnChanged += Apply;
            Apply();
        }

        private void OnDisable()
        {
            SettingsAudio.OnChanged -= Apply;
        }

        private void Apply()
        {
            if (_mixer == null)
            {
                AudioListener.volume = SettingsAudio.SfxVolume;
                return;
            }

            AudioListener.volume = 1f;
            _mixer.SetFloat(MusicParameter, VolumeConversion.ToDecibels(SettingsAudio.MusicVolume));
            _mixer.SetFloat(SfxParameter, VolumeConversion.ToDecibels(SettingsAudio.SfxVolume));
        }
    }
}
