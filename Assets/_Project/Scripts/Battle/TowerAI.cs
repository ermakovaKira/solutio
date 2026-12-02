using System;
using System.Collections.Generic;
using UnityEngine;

namespace Solutio.Battle
{
    /// <summary>
    /// День 16. ИИ постройки (башня или база): динамическая зона агро и выбор цели.
    /// Радиус агро учитывает особенность карты («Туман» сокращает обзор).
    /// Раз в 0.2 с: держит текущую цель, пока та в зоне; переключается на врага, атакующего
    /// союзного героя (агро как в Dota 2); иначе выбирает новую цель по приоритету.
    /// Атакует только героев. Зона агро видна в бою кольцом цвета стороны, линия — до текущей цели.
    /// Стрельба и урон — SimulationEngine (День 17).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TowerAI : MonoBehaviour
    {
        private const float RetargetInterval = 0.2f;
        private const float RingWidth = 0.03f;
        private const float TargetLineWidth = 0.025f;
        private const float IdleRingAlpha = 0.22f;
        private const float AlertRingAlpha = 0.75f;
        private const int RingSortingOrder = 1;

        private const string LogTag = "<color=#B04CE0>[TowerAI]</color>";

        private BattleUnit _unit;
        private UnitRegistry _registry;
        private TargetDecisionRoller _roller;
        private TargetPriority _priority;
        private LineRenderer _ring;
        private LineRenderer _targetLine;
        private Color _color;
        private float _retargetTimer;
        private bool _logTargetChanges;
        private bool _initialized;
        private bool _wasAlert;

        /// <summary>Модель постройки.</summary>
        public BattleUnit Unit => _unit;

        /// <summary>Текущий радиус агро (от края тела постройки), мировых единиц.</summary>
        public float AggroRadius => _unit != null ? _unit.AttackRange : 0f;

        /// <summary>Сколько раз постройка сменила цель (для логов и тестов).</summary>
        public int TargetSwitches { get; private set; }

        /// <summary>Показывать ли кольцо зоны агро в бою.</summary>
        public bool ShowAggroRing
        {
            get => _ring != null && _ring.enabled;
            set
            {
                if (_ring != null)
                {
                    _ring.enabled = value;
                }
            }
        }

        public void Initialize(
            BattleUnit unit,
            UnitRegistry registry,
            TargetDecisionRoller roller,
            TargetPriority priority,
            Color sideColor,
            Material lineMaterial,
            float retargetPhase,
            bool logTargetChanges)
        {
            _unit = unit ?? throw new ArgumentNullException(nameof(unit));
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _roller = roller ?? throw new ArgumentNullException(nameof(roller));

            if (!unit.IsStructure)
            {
                throw new ArgumentException("TowerAI управляет только постройками.", nameof(unit));
            }

            _priority = priority;
            _color = sideColor;
            _retargetTimer = RetargetInterval * Mathf.Repeat(retargetPhase, 1f);
            _logTargetChanges = logTargetChanges;

            if (lineMaterial != null)
            {
                CreateVisuals(lineMaterial);
            }

            _initialized = true;
            _wasAlert = true;
            UpdateVisuals();
        }

        private void Update()
        {
            if (!_initialized)
            {
                return;
            }

            if (!_unit.IsAlive)
            {
                _unit.CurrentTarget = null;
                UpdateVisuals();
                return;
            }

            float deltaTime = Time.deltaTime;
            BattleUnit current = _unit.CurrentTarget;
            TargetQuery query = BuildQuery();

            // Ушедшая из зоны или погибшая цель сбрасывается сразу.
            if (current != null && !TargetSelector.PassesFilter(query, current))
            {
                SetTarget(null);
                _retargetTimer = 0f;
            }

            _retargetTimer -= deltaTime;
            if (_retargetTimer <= 0f)
            {
                _retargetTimer += RetargetInterval;
                if (_retargetTimer < 0f)
                {
                    _retargetTimer = RetargetInterval;
                }

                Retarget(query);
            }

            UpdateVisuals();
        }

        private TargetQuery BuildQuery()
        {
            return new TargetQuery(
                _unit.Side,
                _unit.Position,
                _unit.BodyRadius,
                _unit.AttackRange,
                TargetKindMask.Units,
                TargetRoleMask.All,
                _priority);
        }

        private void Retarget(in TargetQuery query)
        {
            IReadOnlyList<BattleUnit> units = _registry.All;
            BattleUnit current = _unit.CurrentTarget;

            // Защита союзника важнее удержания цели: враг, бьющий нашего героя в зоне, перехватывает агро.
            BattleUnit attacker = TargetSelector.FindAttackerOfAlly(units, query.WithKinds(TargetKindMask.Heroes));
            if (attacker != null && (current == null || !TargetSelector.IsAttackingAllyHero(query, current)))
            {
                SetTarget(attacker);
                return;
            }

            // Крип или защита союзника держатся до выхода цели из зоны.
            if (current != null && (current.Kind == BattleUnitKind.Creep || TargetSelector.IsAttackingAllyHero(query, current)))
            {
                return;
            }

            // Как в Dota 2 / LoL: пока в зоне есть вражеские крипы, башня бьёт их, а не героев.
            BattleUnit creep = TargetSelector.Select(units, query.WithKinds(TargetKindMask.Creeps), true);
            if (creep != null)
            {
                SetTarget(creep);
                return;
            }

            if (current != null)
            {
                return;
            }

            SetTarget(TargetSelector.Select(units, query.WithKinds(TargetKindMask.Heroes), _roller.RollOptimal()));
        }

        private void SetTarget(BattleUnit target)
        {
            if (_unit.CurrentTarget == target)
            {
                return;
            }

            _unit.CurrentTarget = target;
            if (target == null)
            {
                return;
            }

            TargetSwitches++;
            if (_logTargetChanges)
            {
                bool defending = target.CurrentTarget != null && target.CurrentTarget.Side == _unit.Side && target.CurrentTarget.Kind == BattleUnitKind.Hero;
                Debug.Log($"{LogTag} {_unit.Name}: цель «{target.Name}» ({target.Side}, {target.Role}), " +
                          $"дистанция {TargetSelector.GetEdgeDistance(BuildQuery(), target):0.00} из {_unit.AttackRange:0.00}" +
                          (defending ? $", защищает «{target.CurrentTarget.Name}»." : "."));
            }
        }

        private void CreateVisuals(Material material)
        {
            _ring = CircleLine.Create(transform, "AggroRing", material, RingWidth, RingSortingOrder);
            // Кольцо не должно масштабироваться вместе с постройкой: компенсируем масштаб родителя.
            Vector3 scale = transform.lossyScale;
            _ring.transform.localScale = new Vector3(
                scale.x != 0f ? 1f / scale.x : 1f,
                scale.y != 0f ? 1f / scale.y : 1f,
                1f);
            CircleLine.SetEllipse(_ring, _unit.AttackRange + _unit.BodyRadius, 1f);

            _targetLine = CircleLine.Create(transform, "TargetLine", material, TargetLineWidth, RingSortingOrder);
            _targetLine.useWorldSpace = true;
            _targetLine.loop = false;
            _targetLine.positionCount = 2;
            _targetLine.enabled = false;
        }

        private void UpdateVisuals()
        {
            if (_ring == null)
            {
                return;
            }

            BattleUnit target = _unit.CurrentTarget;
            bool alert = target != null && _unit.IsAlive;

            if (alert != _wasAlert)
            {
                _wasAlert = alert;
                Color ringColor = _color;
                ringColor.a = alert ? AlertRingAlpha : IdleRingAlpha;
                CircleLine.SetColor(_ring, ringColor);

                Color lineColor = _color;
                lineColor.a = AlertRingAlpha;
                CircleLine.SetColor(_targetLine, lineColor);
                _targetLine.enabled = alert;
            }

            if (alert)
            {
                Vector2 from = _unit.Position;
                Vector2 to = target.Position;
                _targetLine.SetPosition(0, new Vector3(from.x, from.y, 0f));
                _targetLine.SetPosition(1, new Vector3(to.x, to.y, 0f));
            }
        }

        private void OnDrawGizmos()
        {
            if (!_initialized)
            {
                return;
            }

            Color color = _color;
            color.a = 0.9f;
            Gizmos.color = color;
            Gizmos.DrawWireSphere(new Vector3(_unit.Position.x, _unit.Position.y, 0f), _unit.AttackRange + _unit.BodyRadius);
        }
    }
}
