using System.Collections.Generic;
using DG.Tweening;
using Solutio.Items;
using Solutio.Session;
using Solutio.Settings;
using UnityEngine;

namespace Solutio.Battle
{
    /// <summary>
    /// День 21. Финал матча: по OnBattleFinished запускает тряску камеры, взрыв разрушенной базы,
    /// единой транзакцией сбрасывает матч и журнал покупок в базу (ItemTransactionManager.FlushMatch)
    /// и через 1.3 с показывает отдельный экран итогов MatchEndScreen со сводкой по каждому герою.
    /// Добавляется SimulationRunner'ом автоматически.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MatchEndResult : MonoBehaviour
    {
        private const string LogTag = "<color=#C0504D>[MatchEnd]</color>";
        private const float ShakeStrength = 0.045f;
        private const float ShakeDuration = 1f;
        private const float ScreenDelay = 1.3f;

        private static readonly Color Sapphire = new Color(0.25f, 0.45f, 0.95f, 1f);
        private static readonly Color Blood = new Color(0.8f, 0.1f, 0.12f, 1f);

        [SerializeField] private SimulationRunner runner;

        private SimulationEngine _engine;
        private ItemTransactionManager _items;
        private BaseDestroyFx _fx;
        private MatchEndScreen _screen;
        private readonly Vector2[] _basePos = new Vector2[2];
        private readonly bool[] _hasBase = new bool[2];

        private void Awake()
        {
            if (runner == null)
            {
                runner = GetComponent<SimulationRunner>();
            }

            _items = GetComponent<ItemTransactionManager>();
        }

        private void OnEnable()
        {
            if (runner == null)
            {
                Debug.LogError($"{LogTag} Не найден SimulationRunner.", this);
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

        private void Attach(SimulationEngine engine)
        {
            Detach();
            _engine = engine;
            _engine.OnBattleFinished += HandleFinished;
            if (_screen != null)
            {
                _screen.Hide();
            }

            _hasBase[0] = false;
            _hasBase[1] = false;
            IReadOnlyList<BattleUnit> all = engine.Registry.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].Kind == BattleUnitKind.Base)
                {
                    int s = all[i].Side == BattleSide.User ? 0 : 1;
                    _basePos[s] = all[i].Position;
                    _hasBase[s] = true;
                }
            }
        }

        private void Detach()
        {
            if (_engine != null)
            {
                _engine.OnBattleFinished -= HandleFinished;
                _engine = null;
            }
        }

        private void HandleFinished(BattleSide winner)
        {
            if (_items == null)
            {
                _items = GetComponent<ItemTransactionManager>();
            }

            bool win = winner == BattleSide.User;
            BattleSide loser = win ? BattleSide.Ai : BattleSide.User;
            int li = loser == BattleSide.User ? 0 : 1;

            Camera cam = Camera.main;
            BattleCameraController rig = cam != null ? cam.GetComponent<BattleCameraController>() : FindAnyObjectByType<BattleCameraController>();
            if (rig != null)
            {
                rig.Shake(ShakeStrength, ShakeDuration);
            }

            if (_hasBase[li])
            {
                if (_fx == null)
                {
                    GameObject go = new GameObject("BaseDestroyFx");
                    go.transform.SetParent(transform, false);
                    _fx = go.AddComponent<BaseDestroyFx>();
                }

                _fx.Play(_basePos[li], loser == BattleSide.User ? Sapphire : Blood);
            }

            bool saved = _items != null && _items.FlushMatch(winner);
            Debug.Log($"{LogTag} Финал: {(win ? "победа" : "поражение")}, запись в базу: {(saved ? "выполнена" : "не выполнена")}.");

            if (_screen == null)
            {
                GameObject go = new GameObject("MatchEndScreen");
                go.transform.SetParent(transform, false);
                _screen = go.AddComponent<MatchEndScreen>();
            }

            ScheduleShow(win, saved);
        }

        private void ScheduleShow(bool win, bool saved)
        {
            // Задержка после взрыва через DOTween на unscaledTime, чтобы работала и на паузе.
            DOVirtual.DelayedCall(ScreenDelay, () => ShowScreen(win, saved), false).SetUpdate(true);
        }

        private void ShowScreen(bool win, bool saved)
        {
            MatchStatsTracker stats = _items != null ? _items.Stats : null;
            List<HeroSummary> heroes = new List<HeroSummary>(5);

            if (stats != null && _engine != null)
            {
                IReadOnlyList<BattleUnit> all = _engine.Registry.All;
                for (int i = 0; i < all.Count; i++)
                {
                    BattleUnit unit = all[i];
                    if (unit.Kind != BattleUnitKind.Hero || unit.Side != BattleSide.User)
                    {
                        continue;
                    }

                    HeroMatchStats h = stats.GetOrAdd(unit);
                    HeroInventory inv = _items.GetInventory(unit);
                    int[] ids = new int[HeroInventory.SlotCount];
                    for (int s = 0; s < ids.Length; s++)
                    {
                        ItemRecord item = inv != null ? inv.Get(s) : null;
                        ids[s] = item != null ? item.Id : 0;
                    }

                    heroes.Add(new HeroSummary(unit.Name, unit.Role.ToString(), unit.HeroId, h.Kills, h.Deaths, h.Assists, ids, SpentBy(unit.Id)));
                }
            }

            _screen.Show(
                win,
                stats != null ? ScoreRules.GetFinalPoints(stats.Points, win, SessionConfigurator.ActiveSession != null ? SessionConfigurator.ActiveSession.Difficulty : MatchCatalog.DefaultDifficulty) : 0,
                stats != null ? stats.Kills : 0,
                stats != null ? stats.Deaths : 0,
                stats != null ? stats.Assists : 0,
                _engine != null ? _engine.ElapsedTime : 0.0,
                saved,
                _items != null ? _items.LastMatchId : -1,
                heroes);
        }

        /// <summary>Потрачено героем: покупки и замены минус продажи (возвраты) из журнала буфера.</summary>
        private int SpentBy(int unitId)
        {
            int spent = 0;
            IReadOnlyList<ItemTransaction> log = _items.Log;
            for (int i = 0; i < log.Count; i++)
            {
                if (log[i].UnitId == unitId)
                {
                    spent -= log[i].GoldDelta;
                }
            }

            return spent;
        }
    }
}
