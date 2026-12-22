using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace Solutio.Audio
{
    /// <summary>
    /// Одноразовые звуки (смерть, снос, покупка, продажа) в группе SFX микшера.
    /// Защита от наложения одного и того же звука за один кадр-пачку (MinRepeatSeconds).
    /// </summary>
    public sealed class SfxPlayer : MonoBehaviour
    {
        private const string SfxGroupName = "SFX";
        private const float MinRepeatSeconds = 0.05f;

        private static SfxPlayer _instance;

        private AudioSource _source;
        private readonly Dictionary<string, float> _lastPlayed = new Dictionary<string, float>();

        public static SfxPlayer Instance
        {
            get
            {
                if (_instance == null)
                {
                    GameObject go = new GameObject("SfxPlayer");
                    DontDestroyOnLoad(go);
                    _instance = go.AddComponent<SfxPlayer>();
                }

                return _instance;
            }
        }

        /// <summary>Удобная статическая точка вызова: SfxPlayer.Play(AudioPaths.SfxPurchase).</summary>
        public static void Play(string resourcePath, float volume = 1f)
        {
            Instance.PlayClip(resourcePath, volume);
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            DontDestroyOnLoad(gameObject);

            AudioMixerGroup group = null;
            AudioMixer mixer = Resources.Load<AudioMixer>(SolutioAudioController.MixerResourcePath);
            if (mixer != null)
            {
                AudioMixerGroup[] groups = mixer.FindMatchingGroups(SfxGroupName);
                if (groups.Length > 0)
                {
                    group = groups[0];
                }
            }

            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.loop = false;
            _source.spatialBlend = 0f;
            _source.outputAudioMixerGroup = group;
        }

        private void PlayClip(string resourcePath, float volume)
        {
            float now = Time.realtimeSinceStartup;
            if (_lastPlayed.TryGetValue(resourcePath, out float last) && now - last < MinRepeatSeconds)
            {
                return;
            }

            AudioClip clip = Resources.Load<AudioClip>(resourcePath);
            if (clip == null)
            {
                Debug.LogWarning($"[Sfx] Звук не найден: Resources/{resourcePath}");
                return;
            }

            _lastPlayed[resourcePath] = now;
            _source.PlayOneShot(clip, Mathf.Clamp01(volume));
        }
    }
}
