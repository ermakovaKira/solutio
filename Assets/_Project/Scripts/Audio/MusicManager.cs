using DG.Tweening;
using UnityEngine;
using UnityEngine.Audio;

namespace Solutio.Audio
{
    /// <summary>
    /// Фоновая музыка: два источника для плавного кроссфейда лупов и отдельный источник для стингеров.
    /// Выход — группа Music микшера SolutioMixer, громкость задаётся ползунком настроек.
    /// Живёт между сценами (DontDestroyOnLoad), создаётся при первом обращении к Instance.
    /// </summary>
    public sealed class MusicManager : MonoBehaviour
    {
        private const string MusicGroupName = "Music";
        private const float DefaultFadeSeconds = 1.2f;
        private const float DuckFadeSeconds = 0.4f;
        private const float StingerLeadSeconds = 0.5f;

        private static MusicManager _instance;

        private AudioSource _sourceA;
        private AudioSource _sourceB;
        private AudioSource _stingerSource;
        private AudioSource _active;
        private string _currentPath;
        private Tween _fadeIn;
        private Tween _fadeOut;
        private Tween _delayed;

        public static MusicManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    GameObject go = new GameObject("MusicManager");
                    DontDestroyOnLoad(go);
                    _instance = go.AddComponent<MusicManager>();
                }

                return _instance;
            }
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
                AudioMixerGroup[] groups = mixer.FindMatchingGroups(MusicGroupName);
                if (groups.Length > 0)
                {
                    group = groups[0];
                }
            }

            _sourceA = CreateSource(group, true);
            _sourceB = CreateSource(group, true);
            _stingerSource = CreateSource(group, false);
            _active = _sourceA;
        }

        private void OnDestroy()
        {
            KillTweens();
            _delayed?.Kill();
        }

        /// <summary>Плавно переключает фоновый луп. Если тот же трек уже играет — ничего не делает.</summary>
        public void PlayTrack(string resourcePath, float fadeSeconds = DefaultFadeSeconds)
        {
            if (_currentPath == resourcePath)
            {
                return;
            }

            AudioClip clip = Resources.Load<AudioClip>(resourcePath);
            if (clip == null)
            {
                Debug.LogWarning($"[Music] Трек не найден: Resources/{resourcePath}");
                return;
            }

            _delayed?.Kill();
            _currentPath = resourcePath;
            Crossfade(clip, fadeSeconds);
        }

        /// <summary>Приглушает текущий трек, играет стингер, затем плавно включает следующий луп.</summary>
        public void PlayStinger(string stingerPath, string nextTrackPath, float nextFadeSeconds = DefaultFadeSeconds)
        {
            AudioClip stinger = Resources.Load<AudioClip>(stingerPath);
            _delayed?.Kill();
            _currentPath = null;

            if (stinger == null)
            {
                Debug.LogWarning($"[Music] Стингер не найден: Resources/{stingerPath}");
                PlayTrack(nextTrackPath, nextFadeSeconds);
                return;
            }

            KillTweens();
            AudioSource outgoing = _active;
            _fadeOut = DOTween.To(() => outgoing.volume, v => outgoing.volume = v, 0f, DuckFadeSeconds)
                .SetUpdate(true)
                .SetRecyclable(false)
                .OnComplete(() => outgoing.Stop());

            _stingerSource.clip = stinger;
            _stingerSource.volume = 1f;
            _stingerSource.Play();

            float delay = Mathf.Max(0.1f, stinger.length - StingerLeadSeconds);
            _delayed = DOVirtual.DelayedCall(delay, () => PlayTrack(nextTrackPath, nextFadeSeconds), true)
                .SetRecyclable(false);
        }

        private void Crossfade(AudioClip clip, float fadeSeconds)
        {
            AudioSource incoming = _active == _sourceA ? _sourceB : _sourceA;
            AudioSource outgoing = _active;

            KillTweens();

            incoming.clip = clip;
            incoming.loop = true;
            incoming.volume = 0f;
            incoming.Play();

            _fadeIn = DOTween.To(() => incoming.volume, v => incoming.volume = v, 1f, fadeSeconds)
                .SetUpdate(true)
                .SetRecyclable(false);

            _fadeOut = DOTween.To(() => outgoing.volume, v => outgoing.volume = v, 0f, fadeSeconds)
                .SetUpdate(true)
                .SetRecyclable(false)
                .OnComplete(() => outgoing.Stop());

            _active = incoming;
        }

        private void KillTweens()
        {
            _fadeIn?.Kill();
            _fadeOut?.Kill();
            _fadeIn = null;
            _fadeOut = null;
        }

        private AudioSource CreateSource(AudioMixerGroup group, bool loop)
        {
            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.outputAudioMixerGroup = group;
            return source;
        }
    }
}
