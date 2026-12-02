using System.Collections.Generic;
using UnityEngine;

namespace Solutio.Battle
{
    /// <summary>
    /// День 18. Внутриматчевая экономика (View-сторона): слушает SimulationEngine.OnUnitDied,
    /// начисляет золото стороне убийцы (+50 крип, +250 герой) через GoldLedger и показывает
    /// всплывающий текст в точке гибели. Золото обеих сторон выводится вверху экрана.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GoldManager : MonoBehaviour
    {
        private const string LogTag = "<color=#E0B84C>[Gold]</color>";
        private const float ReferenceHeight = 1080f;

        [SerializeField] private SimulationRunner runner;

        [Header("Всплывающий текст")]
        [SerializeField, Min(0.1f)] private float creepFontSize = 2.4f;
        [SerializeField, Min(0.1f)] private float heroFontSize = 3.8f;
        [SerializeField, Min(0f)] private float riseHeight = 0.7f;
        [SerializeField, Min(0.1f)] private float duration = 1f;
        [SerializeField] private float spawnHeight = 0.45f;

        [Header("Цвета")]
        [SerializeField] private Color userColor = new Color(0.45f, 0.72f, 1f, 1f);
        [SerializeField] private Color aiColor = new Color(1f, 0.33f, 0.3f, 1f);
        [SerializeField] private Color heroGold = new Color(1f, 0.85f, 0.3f, 1f);

        [Header("Журнал")]
        [SerializeField] private bool logHeroKills = true;

        private readonly GoldLedger _ledger = new GoldLedger();
        private readonly Stack<FloatingText> _pool = new Stack<FloatingText>(16);
        private SimulationEngine _engine;
        private Transform _root;

        public GoldLedger Ledger => _ledger;
        public SimulationRunner Runner => runner;

        /// <summary>Любая гибель: жертва, убийца (может быть null), награда (0 — золота нет), время боя.</summary>
        public event System.Action<BattleUnit, BattleUnit, int, float> OnDeathRecorded;

        /// <summary>Начат новый бой: золото и журнал обнулены.</summary>
        public event System.Action OnReset;

        private void Awake()
        {
            if (runner == null)
            {
                runner = GetComponent<SimulationRunner>();
            }

            if (GetComponent<BattleEventPanel>() == null)
            {
                gameObject.AddComponent<BattleEventPanel>();
            }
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
            _ledger.Reset();
            OnReset?.Invoke();
            _engine = engine;
            _engine.OnUnitDied += HandleUnitDied;
        }

        private void Detach()
        {
            if (_engine != null)
            {
                _engine.OnUnitDied -= HandleUnitDied;
                _engine = null;
            }
        }

        private void HandleUnitDied(BattleUnit unit, BattleUnit killer)
        {
            int reward = _ledger.Award(unit, killer);
            OnDeathRecorded?.Invoke(unit, killer, reward, _engine.ElapsedTime);
            if (reward <= 0)
            {
                return;
            }

            bool isHero = unit.Kind == BattleUnitKind.Hero;
            Color color = isHero ? heroGold : (killer.Side == BattleSide.User ? userColor : aiColor);
            Vector3 position = new Vector3(unit.Position.x, unit.Position.y + spawnHeight, 0f);
            FloatingText text = GetText();
            text.Play($"+{reward}", color, isHero ? heroFontSize : creepFontSize, position, riseHeight, isHero ? duration * 1.4f : duration, ReturnText);

            if (isHero && logHeroKills)
            {
                Debug.Log($"{LogTag} {_engine.ElapsedTime:0.0} с: «{killer.Name}» ({killer.Side}) убил героя «{unit.Name}», +{reward}. " +
                          $"Золото: пользователь {_ledger.Get(BattleSide.User)}, ИИ {_ledger.Get(BattleSide.Ai)}.");
            }
        }

        private FloatingText GetText()
        {
            while (_pool.Count > 0)
            {
                FloatingText pooled = _pool.Pop();
                if (pooled != null)
                {
                    return pooled;
                }
            }

            if (_root == null)
            {
                _root = new GameObject("FloatingTexts").transform;
                _root.SetParent(transform, false);
            }

            return FloatingText.Create(_root);
        }

        private void ReturnText(FloatingText text)
        {
            _pool.Push(text);
        }
    }
}
