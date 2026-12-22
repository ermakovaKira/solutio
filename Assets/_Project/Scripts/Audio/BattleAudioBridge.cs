using Solutio.Battle;
using UnityEngine;

namespace Solutio.Audio
{
    /// <summary>
    /// Связывает бой с аудио: музыка матча (спокойная → напряжённая по времени),
    /// звуки смерти героя, сноса башни и крепости, стингер победы или поражения.
    /// Добавляется SimulationRunner автоматически, подписывается на OnEngineCreated.
    /// </summary>
    public sealed class BattleAudioBridge : MonoBehaviour
    {
        [SerializeField] private SimulationRunner runner;
        [SerializeField, Min(0f)] private float intenseAfterSeconds = 90f;

        private SimulationEngine _engine;
        private bool _intenseStarted;

        private void Awake()
        {
            if (runner == null)
            {
                runner = GetComponent<SimulationRunner>();
            }
        }

        private void OnEnable()
        {
            if (runner == null)
            {
                return;
            }

            runner.OnEngineCreated += Attach;
            if (runner.Engine != null)
            {
                Attach(runner.Engine);
            }
        }

        private void OnDisable()
        {
            if (runner != null)
            {
                runner.OnEngineCreated -= Attach;
            }

            Detach();
        }

        private void Update()
        {
            if (_engine == null || _intenseStarted || _engine.ElapsedTime < intenseAfterSeconds)
            {
                return;
            }

            _intenseStarted = true;
            MusicManager.Instance.PlayTrack(AudioPaths.MusicBattleIntense, 2f);
        }

        private void Attach(SimulationEngine engine)
        {
            Detach();
            _engine = engine;
            _intenseStarted = false;
            _engine.OnUnitDied += HandleUnitDied;
            _engine.OnBattleFinished += HandleBattleFinished;
            MusicManager.Instance.PlayTrack(AudioPaths.MusicBattleCalm);
        }

        private void Detach()
        {
            if (_engine == null)
            {
                return;
            }

            _engine.OnUnitDied -= HandleUnitDied;
            _engine.OnBattleFinished -= HandleBattleFinished;
            _engine = null;
        }

        private static void HandleUnitDied(BattleUnit victim, BattleUnit killer)
        {
            if (victim == null)
            {
                return;
            }

            switch (victim.Kind)
            {
                case BattleUnitKind.Hero:
                    SfxPlayer.Play(AudioPaths.SfxBodyFall);
                    break;
                case BattleUnitKind.Tower:
                    SfxPlayer.Play(AudioPaths.SfxWallCollapse);
                    break;
                case BattleUnitKind.Base:
                    SfxPlayer.Play(AudioPaths.SfxExplosionBig);
                    break;
            }
        }

        private static void HandleBattleFinished(BattleSide winner)
        {
            string stinger = winner == BattleSide.User ? AudioPaths.StingerWin : AudioPaths.StingerLose;
            MusicManager.Instance.PlayStinger(stinger, AudioPaths.MusicMenu);
        }
    }
}
