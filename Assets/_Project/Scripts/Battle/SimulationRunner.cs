using System;
using System.Collections.Generic;
using UnityEngine;

namespace Solutio.Battle
{
    /// <summary>
    /// День 17. Контроллер симуляции (Controller в MVC): создаёт SimulationEngine на каждую расстановку
    /// BattleUnitSpawner и двигает его по кадрам. Выполняется после UnitMovement и TowerAI,
    /// чтобы бить по уже выбранным в этом кадре целям. Визуал подписывается на события движка через Engine.
    /// </summary>
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    public sealed class SimulationRunner : MonoBehaviour
    {
        private const float SummaryInterval = 60f;
        private const string LogTag = "<color=#E04C4C>[Simulation]</color>";

        [SerializeField] private BattleUnitSpawner spawner;

        [Header("Журнал")]
        [Tooltip("Писать каждый удар в Console (много строк, только для проверки).")]
        [SerializeField] private bool logHits = false;
        [Tooltip("Писать выбывание единиц и итог боя в Console.")]
        [SerializeField] private bool logDeaths = true;

        [Header("Скорость")]
        [Tooltip("Множитель скорости симуляции (1 — обычная).")]
        [SerializeField, Range(0f, 4f)] private float timeScale = 1f;

        private readonly Dictionary<BattleUnit, UnitMovement> _movers = new Dictionary<BattleUnit, UnitMovement>(16);
        private readonly Dictionary<BattleUnit, Renderer[]> _renderers = new Dictionary<BattleUnit, Renderer[]>(16);
        private readonly Dictionary<BattleUnit, BattleStructureView> _structures = new Dictionary<BattleUnit, BattleStructureView>(16);
        private SimulationEngine _engine;
        private float _nextSummary = SummaryInterval;

        /// <summary>Текущий движок симуляции (null до первой расстановки).</summary>
        public SimulationEngine Engine => _engine;

        /// <summary>Создан новый движок (после каждой расстановки юнитов). Подписка визуала — здесь.</summary>
        public event Action<SimulationEngine> OnEngineCreated;

        private void Awake()
        {
            if (spawner == null)
            {
                spawner = GetComponent<BattleUnitSpawner>();
            }

            if (GetComponent<SimulationSpeedController>() == null)
            {
                gameObject.AddComponent<SimulationSpeedController>();
            }

            if (GetComponent<GoldManager>() == null)
            {
                gameObject.AddComponent<GoldManager>();
            }

            if (GetComponent<Solutio.Items.ItemTransactionManager>() == null)
            {
                gameObject.AddComponent<Solutio.Items.ItemTransactionManager>();
            }

            if (GetComponent<Solutio.Items.AiShopper>() == null)
            {
                gameObject.AddComponent<Solutio.Items.AiShopper>();
            }

            if (GetComponent<MatchEndResult>() == null)
            {
                gameObject.AddComponent<MatchEndResult>();
            }

            if (GetComponent<Solutio.Shop.ShopManager>() == null)
            {
                gameObject.AddComponent<Solutio.Shop.ShopManager>();
            }

            if (GetComponent<Solutio.Items.InventoryPanel>() == null)
            {
                gameObject.AddComponent<Solutio.Items.InventoryPanel>();
            }

            if (GetComponent<Solutio.Audio.BattleAudioBridge>() == null)
            {
                gameObject.AddComponent<Solutio.Audio.BattleAudioBridge>();
            }

            if (GetComponent<MatchPauseMenu>() == null)
            {
                gameObject.AddComponent<MatchPauseMenu>();
            }
        }

        private void OnEnable()
        {
            if (spawner == null)
            {
                Debug.LogError($"{LogTag} Не назначен BattleUnitSpawner — симуляция не запустится.", this);
                return;
            }

            spawner.OnUnitsSpawned += HandleUnitsSpawned;
            if (_engine == null && spawner.Registry.Count > 0)
            {
                HandleUnitsSpawned(spawner.Registry);
            }
        }

        private void OnDisable()
        {
            if (spawner != null)
            {
                spawner.OnUnitsSpawned -= HandleUnitsSpawned;
            }

            Unsubscribe();
        }

        private void Update()
        {
            if (_engine == null || _engine.IsFinished)
            {
                return;
            }

            _engine.Tick(Time.deltaTime * timeScale);
            if (logDeaths && _engine.ElapsedTime >= _nextSummary)
            {
                _nextSummary += SummaryInterval;
                LogSummary();
            }
        }

        private void HandleUnitsSpawned(UnitRegistry registry)
        {
            Unsubscribe();

            CacheHeroes();
            CacheStructures(registry);
            _nextSummary = SummaryInterval;
            _engine = new SimulationEngine(registry);
            _engine.OnDamageDealt += HandleDamageDealt;
            _engine.OnUnitDied += HandleUnitDied;
            _engine.OnRespawnScheduled += HandleRespawnScheduled;
            _engine.OnUnitRespawned += HandleUnitRespawned;
            _engine.OnBattleFinished += HandleBattleFinished;

            if (logDeaths)
            {
                Debug.Log($"{LogTag} Симуляция запущена: единиц в реестре {registry.Count} " +
                          $"(героев: пользователь {registry.CountAlive(BattleSide.User, BattleUnitKind.Hero)}, ИИ {registry.CountAlive(BattleSide.Ai, BattleUnitKind.Hero)}).");
            }

            OnEngineCreated?.Invoke(_engine);
        }

        private void Unsubscribe()
        {
            if (_engine == null)
            {
                return;
            }

            _engine.OnDamageDealt -= HandleDamageDealt;
            _engine.OnUnitDied -= HandleUnitDied;
            _engine.OnRespawnScheduled -= HandleRespawnScheduled;
            _engine.OnUnitRespawned -= HandleUnitRespawned;
            _engine.OnBattleFinished -= HandleBattleFinished;
            _engine = null;
        }

        private void LogSummary()
        {
            UnitRegistry r = _engine.Registry;
            Debug.Log($"{LogTag} Сводка {_engine.ElapsedTime / 60f:0.0} мин: " +
                      $"герои {r.CountAlive(BattleSide.User, BattleUnitKind.Hero)}:{r.CountAlive(BattleSide.Ai, BattleUnitKind.Hero)}, " +
                      $"крипы {r.CountAlive(BattleSide.User, BattleUnitKind.Creep)}:{r.CountAlive(BattleSide.Ai, BattleUnitKind.Creep)}, " +
                      $"башни {r.CountAlive(BattleSide.User, BattleUnitKind.Tower)}:{r.CountAlive(BattleSide.Ai, BattleUnitKind.Tower)} (пользователь : ИИ). " +
                      $"Ударов {_engine.TotalHits}, выбыло {_engine.TotalDeaths}, ждут возрождения {_engine.PendingRespawns}.");
        }

        private void CacheHeroes()
        {
            _movers.Clear();
            _renderers.Clear();
            IReadOnlyList<UnitMovement> movers = spawner.Movers;
            for (int i = 0; i < movers.Count; i++)
            {
                UnitMovement mover = movers[i];
                if (mover == null || mover.Unit == null)
                {
                    continue;
                }

                _movers[mover.Unit] = mover;
                _renderers[mover.Unit] = mover.GetComponentsInChildren<Renderer>(true);
            }
        }

        private void CacheStructures(UnitRegistry registry)
        {
            _structures.Clear();
            IReadOnlyList<BattleStructureView> views = spawner.SceneStructures;
            if (views == null)
            {
                return;
            }

            for (int i = 0; i < registry.Count; i++)
            {
                BattleUnit unit = registry.All[i];
                if (!unit.IsStructure)
                {
                    continue;
                }

                for (int v = 0; v < views.Count; v++)
                {
                    if (views[v] != null && views[v].name == unit.Name)
                    {
                        DeathEffectView.Get(views[v].gameObject).ResetVisual();
                        _structures[unit] = views[v];
                        break;
                    }
                }
            }
        }

        private void SetHeroVisible(BattleUnit unit, bool visible)
        {
            if (!_renderers.TryGetValue(unit, out Renderer[] renderers))
            {
                return;
            }

            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null)
                {
                    renderers[i].enabled = visible;
                }
            }
        }

        private void HandleRespawnScheduled(BattleUnit unit, float delay)
        {
            if (_movers.TryGetValue(unit, out UnitMovement mover))
            {
                DeathEffectView.Get(mover.gameObject).Play(DeathStyle.Hero, () => SetHeroVisible(unit, false));
            }
            else
            {
                SetHeroVisible(unit, false);
            }

            if (logDeaths)
            {
                Debug.Log($"{LogTag} {_engine.ElapsedTime:0.00} с: «{unit.Name}» ({unit.Side}) возродится через {delay:0.0} с.");
            }
        }

        private void HandleUnitRespawned(BattleUnit unit)
        {
            if (_movers.TryGetValue(unit, out UnitMovement mover))
            {
                mover.ResetToStart();
            }

            if (_movers.TryGetValue(unit, out UnitMovement revived))
            {
                DeathEffectView.Get(revived.gameObject).ResetVisual();
            }

            SetHeroVisible(unit, true);
            if (logDeaths)
            {
                Debug.Log($"{LogTag} {_engine.ElapsedTime:0.00} с: «{unit.Name}» ({unit.Side}) возродился, ЗДР {unit.CurrentHp}/{unit.MaxHp}. В реестре: {_engine.Registry.Count}.");
            }
        }

        private void HandleDamageDealt(DamageEvent hit)
        {
            if (!logHits)
            {
                return;
            }

            string attacker = hit.Attacker != null ? hit.Attacker.Name : "—";
            Debug.Log($"{LogTag} {_engine.ElapsedTime:0.00} с: «{attacker}» → «{hit.Target.Name}» −{hit.Damage} ЗДР ({hit.HpBefore} → {hit.HpAfter}).");
        }

        private void HandleUnitDied(BattleUnit unit, BattleUnit killer)
        {
            if (unit.IsStructure && _structures.TryGetValue(unit, out BattleStructureView structure) && structure != null)
            {
                DeathEffectView.Get(structure.gameObject).Play(DeathStyle.Structure, null);
            }

            if (!logDeaths || unit.Kind == BattleUnitKind.Creep)
            {
                return;
            }

            UnitRegistry registry = _engine.Registry;
            bool stillRegistered = false;
            bool stillTargeted = false;
            for (int i = 0; i < registry.Count; i++)
            {
                BattleUnit other = registry.All[i];
                if (other == unit)
                {
                    stillRegistered = true;
                }

                if (other.CurrentTarget == unit)
                {
                    stillTargeted = true;
                }
            }

            string killerName = killer != null ? killer.Name : "—";
            Debug.Log($"{LogTag} {_engine.ElapsedTime:0.00} с: выбыл «{unit.Name}» ({unit.Side}, {unit.Kind}), убийца «{killerName}». " +
                      $"В реестре: {(stillRegistered ? "да" : "нет")} (осталось {registry.Count}), целей на него: {(stillTargeted ? "есть" : "нет")}. " +
                      $"Ударов {_engine.TotalHits}, отменено по выбывшим {_engine.CancelledHits}.");
        }

        private void HandleBattleFinished(BattleSide winner)
        {
            if (!logDeaths)
            {
                return;
            }

            Debug.Log($"{LogTag} Бой окончен за {_engine.ElapsedTime:0.0} с. Победа: {(winner == BattleSide.User ? "пользователь" : "ИИ")}. " +
                      $"Ударов {_engine.TotalHits}, выбыло {_engine.TotalDeaths}, отменено по выбывшим {_engine.CancelledHits}.");
        }
    }
}
