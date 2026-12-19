using System;
using System.Collections.Generic;
using Solutio.Heroes;
using UnityEngine;

namespace Solutio.Battle
{
    /// <summary>Общие для всех юнитов данные движения на текущей карте (зоны и множители особенности).</summary>
    public sealed class MovementContext
    {
        public IReadOnlyList<ZoneCircle> Zones { get; }
        public MovementModifiers Modifiers { get; }

        public MovementContext(IReadOnlyList<ZoneCircle> zones, MovementModifiers modifiers)
        {
            Zones = zones ?? throw new ArgumentNullException(nameof(zones));
            Modifiers = modifiers;
        }
    }

    /// <summary>
    /// День 16. Автономное движение героя по траектории своей линии.
    /// Идёт от своей базы к базе противника с учётом зон (лёд, топь) и особенности карты,
    /// раз в 0.2 с ищет цель через TargetSelector (сначала герои, затем постройки),
    /// останавливается, когда цель в радиусе атаки, и разворачивается к ней.
    /// Соседи расталкиваются без физики: сдвиг поперёк линии и немного вдоль неё.
    /// Анимацию Idle/Run подхватывает HeroAnimatorView по смещению transform.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UnitMovement : MonoBehaviour
    {
        private const float RetargetInterval = 0.2f;
        private const float MaxLateralOffset = 0.28f;
        private const float SeparationStrength = 4f;
        private const float LateralReturnSpeed = 0.35f;
        private const float SafetyInterval = 0.1f;
        private const float DangerMargin = 0.2f;
        private const float HoldLookAhead = 0.15f;
        private const float RetreatSpeedBonus = 1.15f;
        private const int SquadSize = 3;
        private const float SquadRadius = 3f;

        [Header("Проверка в редакторе")]
        [Tooltip("Не искать цели и не останавливаться — проверка прохода линии целиком.")]
        [SerializeField] private bool ignoreEnemies;
        [Tooltip("Дойдя до конца линии, начинать путь заново (только для проверки).")]
        [SerializeField] private bool loopRoute;

        private BattleUnit _unit;
        private LaneRoute _route;
        private UnitRegistry _registry;
        private MovementContext _context;
        private TargetDecisionRoller _roller;
        private HeroAnimatorView _view;
        private CreepView _creepView;

        private float _distance;
        private float _startDistance;
        private float _homeLateral;
        private float _lateral;
        private float _retargetTimer;
        private float _safetyTimer;
        private bool _retreating;
        private bool _holding;
        private bool _recalling;
        private bool _initialized;

        /// <summary>Модель юнита.</summary>
        public BattleUnit Unit => _unit;

        /// <summary>Маршрут юнита.</summary>
        public LaneRoute Route => _route;

        /// <summary>Пройденная доля маршрута [0; 1].</summary>
        public float Progress => _route != null ? _distance / _route.Length : 0f;

        /// <summary>Герой отступает из-под башни (нет крипов, которые приняли бы удар на себя).</summary>
        public bool IsRetreating => _retreating;

        /// <summary>Герой отходит к базе лечиться (мало ЗДР).</summary>
        public bool IsRecalling => _recalling;

        /// <summary>Герой ждёт у границы радиуса башни, пока не подойдут свои крипы.</summary>
        public bool IsHolding => _holding;

        /// <summary>Юнит сейчас идёт (нет цели в радиусе атаки и маршрут не закончен).</summary>
        public bool IsMoving { get; private set; }

        public bool IgnoreEnemies
        {
            get => ignoreEnemies;
            set => ignoreEnemies = value;
        }

        public bool LoopRoute
        {
            get => loopRoute;
            set => loopRoute = value;
        }

        /// <summary>Привязывает юнита к линии. Вызывается спавнером сразу после создания объекта.</summary>
        /// <param name="startDistance">Стартовое расстояние от начала маршрута (у своей базы).</param>
        /// <param name="lateralOffset">Постоянный сдвиг поперёк линии, чтобы герои одной линии не слипались.</param>
        /// <param name="retargetPhase">Сдвиг таймера поиска целей [0; 1), чтобы юниты не искали цели в один кадр.</param>
        public void Initialize(
            BattleUnit unit,
            LaneRoute route,
            UnitRegistry registry,
            MovementContext context,
            TargetDecisionRoller roller,
            float startDistance,
            float lateralOffset,
            float retargetPhase)
        {
            _unit = unit ?? throw new ArgumentNullException(nameof(unit));
            _route = route ?? throw new ArgumentNullException(nameof(route));
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _roller = roller ?? throw new ArgumentNullException(nameof(roller));

            if (unit.IsStructure)
            {
                throw new ArgumentException("UnitMovement управляет только героями и крипами.", nameof(unit));
            }

            _view = GetComponent<HeroAnimatorView>();
            _creepView = GetComponent<CreepView>();
            _startDistance = Mathf.Clamp(startDistance, 0f, route.Length);
            _distance = _startDistance;
            _homeLateral = Mathf.Clamp(lateralOffset, -MaxLateralOffset, MaxLateralOffset);
            _lateral = _homeLateral;
            _retargetTimer = RetargetInterval * Mathf.Repeat(retargetPhase, 1f);
            _initialized = true;

            ApplyPosition();

            FaceTowards(unit.Side == BattleSide.Ai);
        }

        private void FaceTowards(bool left)
        {
            if (_view != null)
            {
                _view.Face(left);
            }
            else if (_creepView != null)
            {
                _creepView.Face(left);
            }
        }

        /// <summary>Возвращает героя в начало маршрута у своей базы (возрождение, День 17).</summary>
        public void ResetToStart()
        {
            if (!_initialized)
            {
                return;
            }

            _distance = _startDistance;
            _lateral = _homeLateral;
            _retargetTimer = 0f;
            _safetyTimer = 0f;
            _retreating = false;
            _holding = false;
            _recalling = false;
            IsMoving = false;
            _unit.CurrentTarget = null;
            ApplyPosition();

            FaceTowards(_unit.Side == BattleSide.Ai);
        }

        private void Update()
        {
            if (!_initialized || !_unit.IsAlive)
            {
                IsMoving = false;
                return;
            }

            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f)
            {
                return;
            }

            UpdateSafety(deltaTime);
            UpdateTarget(deltaTime);

            BattleUnit target = _unit.CurrentTarget;
            bool reachedEnd = _distance >= _route.Length;

            if (target == null && reachedEnd && loopRoute)
            {
                _distance = 0f;
                reachedEnd = false;
            }

            IsMoving = _retreating ? _distance > 0f : (target == null && !reachedEnd && !_holding);
            if (IsMoving)
            {
                float multiplier = MovementSpeedRules.GetSpeedMultiplier(_unit.Position, _context.Zones, _context.Modifiers) * _unit.Effects.MoveSpeedScale;
                float step = _unit.MoveSpeed * multiplier * deltaTime;
                _distance = _retreating
                    ? Mathf.Max(_distance - step * RetreatSpeedBonus, 0f)
                    : Mathf.Min(_distance + step, _route.Length);
            }

            ApplySeparation(deltaTime);
            ApplyPosition();

            if (_retreating)
            {
                _route.Evaluate(_distance, out Vector2 routeDirection);
                FaceTowards(routeDirection.x > 0f);
            }
            else if (target != null)
            {
                FaceTowards(target.Position.x < _unit.Position.x);
            }
        }

        /// <summary>
        /// Поведение героя под башней (как в Dota 2 / LoL): если постройка целится в героя и рядом нет союзных крипов,
        /// герой отходит назад по линии; к башне без крипов не подходит и ждёт у границы её радиуса.
        /// </summary>
        private void UpdateSafety(float deltaTime)
        {
            if (_unit.Kind != BattleUnitKind.Hero || ignoreEnemies)
            {
                _retreating = false;
                _holding = false;
                return;
            }

            _safetyTimer -= deltaTime;
            if (_safetyTimer > 0f)
            {
                return;
            }

            _safetyTimer += SafetyInterval;
            if (_safetyTimer < 0f)
            {
                _safetyTimer = SafetyInterval;
            }

            bool threatened = false;
            bool uncoveredDanger = false;
            bool nearUncovered = false;
            IReadOnlyList<BattleUnit> units = _registry.All;

            // Командный пуш: от трёх союзных героев рядом башня не страшна, пока ЗДР в норме.
            bool squad = CountNearbyAlliedHeroes(units) >= SquadSize;

            for (int i = 0; i < units.Count; i++)
            {
                BattleUnit structure = units[i];
                if (!structure.IsStructure || !structure.IsAlive || structure.Side == _unit.Side)
                {
                    continue;
                }

                float edge = structure.GetEdgeDistance(_unit.Position) - _unit.BodyRadius;
                float danger = structure.AttackRange + DangerMargin;
                if (edge > danger + HoldLookAhead && structure.CurrentTarget != _unit)
                {
                    continue;
                }

                if (structure.CurrentTarget == _unit)
                {
                    threatened = true;
                }

                if (squad || HasAlliedCover(structure, units))
                {
                    continue;
                }

                nearUncovered = true;
                if (edge <= danger)
                {
                    uncoveredDanger = true;
                }
            }

            // Мало ЗДР: уйти к базе и лечиться, вернуться при 85% (как возврат на базу в Dota 2 / LoL).
            float hpFraction = (float)_unit.CurrentHp / _unit.MaxHp;
            if (_recalling && hpFraction >= DamageRules.ReturnHpFraction)
            {
                _recalling = false;
            }
            else if (!_recalling && hpFraction < DamageRules.RetreatHpFraction)
            {
                _recalling = true;
            }

            _retreating = _recalling || (!squad && threatened) || (_retreating && uncoveredDanger);
            _holding = !_retreating && nearUncovered;
        }

        private int CountNearbyAlliedHeroes(IReadOnlyList<BattleUnit> units)
        {
            int count = 0;
            float sqrRadius = SquadRadius * SquadRadius;
            for (int i = 0; i < units.Count; i++)
            {
                BattleUnit other = units[i];
                if (other.Kind == BattleUnitKind.Hero
                    && other.Side == _unit.Side
                    && other.IsAlive
                    && (other.Position - _unit.Position).sqrMagnitude <= sqrRadius
                    && (float)other.CurrentHp / other.MaxHp >= DamageRules.RetreatHpFraction)
                {
                    count++;
                }
            }

            return count;
        }

        private bool HasAlliedCover(BattleUnit structure, IReadOnlyList<BattleUnit> units)
        {
            for (int i = 0; i < units.Count; i++)
            {
                BattleUnit other = units[i];
                if (other.Kind == BattleUnitKind.Creep
                    && other.Side == _unit.Side
                    && other.IsAlive
                    && structure.GetEdgeDistance(other.Position) <= structure.AttackRange)
                {
                    return true;
                }
            }

            return false;
        }

        private void UpdateTarget(float deltaTime)
        {
            if (ignoreEnemies)
            {
                _unit.CurrentTarget = null;
                return;
            }

            if (_retreating)
            {
                _unit.CurrentTarget = null;
                return;
            }

            BattleUnit current = _unit.CurrentTarget;
            bool isCreep = _unit.Kind == BattleUnitKind.Creep;
            TargetQuery heroQuery = new TargetQuery(
                _unit.Side,
                _unit.Position,
                _unit.BodyRadius,
                _unit.AttackRange,
                TargetKindMask.Heroes,
                TargetRoleMask.All,
                isCreep ? TargetPriority.AttackingAlly : TargetSelector.GetHeroPriority(_unit.Role));

            // Цель, вышедшая из радиуса или погибшая, сбрасывается сразу, не дожидаясь таймера.
            if (current != null && !TargetSelector.PassesFilter(heroQuery.WithKinds(TargetKindMask.All), current))
            {
                _unit.CurrentTarget = null;
                current = null;
                _retargetTimer = 0f;
            }

            _retargetTimer -= deltaTime;
            if (_retargetTimer > 0f)
            {
                return;
            }

            _retargetTimer += RetargetInterval;
            if (_retargetTimer < 0f)
            {
                _retargetTimer = RetargetInterval;
            }

            IReadOnlyList<BattleUnit> units = _registry.All;
            TargetQuery creepQuery = heroQuery.WithKinds(TargetKindMask.Creeps);

            if (isCreep)
            {
                // Крип: вражеский крип → герой (приоритет тому, кто бьёт союзного героя) → постройка.
                if (current != null && current.Kind == BattleUnitKind.Creep)
                {
                    return;
                }

                BattleUnit enemyCreep = TargetSelector.Select(units, creepQuery, true);
                if (enemyCreep != null)
                {
                    _unit.CurrentTarget = enemyCreep;
                    return;
                }

                if (current != null && current.Kind == BattleUnitKind.Hero)
                {
                    return;
                }

                BattleUnit enemyHero = TargetSelector.Select(units, heroQuery, true);
                if (enemyHero != null)
                {
                    _unit.CurrentTarget = enemyHero;
                    return;
                }
            }
            else
            {
                // Герой: вражеский герой → крип → постройка. Героя держит, пока тот в радиусе.
                if (current != null && current.Kind == BattleUnitKind.Hero)
                {
                    return;
                }

                BattleUnit enemyHero = TargetSelector.Select(units, heroQuery, _roller.RollOptimal());
                if (enemyHero != null)
                {
                    _unit.CurrentTarget = enemyHero;
                    return;
                }

                if (current != null && current.Kind == BattleUnitKind.Creep)
                {
                    return;
                }

                BattleUnit enemyCreep = TargetSelector.Select(units, creepQuery, true);
                if (enemyCreep != null)
                {
                    _unit.CurrentTarget = enemyCreep;
                    return;
                }
            }

            if (current == null)
            {
                _unit.CurrentTarget = TargetSelector.Select(units, heroQuery.WithKinds(TargetKindMask.Structures), true);
            }
        }

        private void ApplySeparation(float deltaTime)
        {
            _route.Evaluate(_distance, out Vector2 direction);
            Vector2 normal = new Vector2(-direction.y, direction.x);
            Vector2 position = _unit.Position;
            float lateralPush = 0f;
            float alongPush = 0f;

            IReadOnlyList<BattleUnit> units = _registry.All;
            for (int i = 0; i < units.Count; i++)
            {
                BattleUnit other = units[i];
                if (other == _unit || !other.IsAlive)
                {
                    continue;
                }

                float minDistance = _unit.BodyRadius + other.BodyRadius;
                Vector2 delta = position - other.Position;
                float sqr = delta.sqrMagnitude;
                if (sqr >= minDistance * minDistance)
                {
                    continue;
                }

                float distance = Mathf.Sqrt(sqr);
                Vector2 away;
                if (distance > 1e-4f)
                {
                    away = delta / distance;
                }
                else
                {
                    // Полное совпадение позиций: разводим детерминированно по Id.
                    away = (_unit.Id & 1) == 0 ? normal : -normal;
                }

                float overlap = minDistance - distance;
                lateralPush += Vector2.Dot(away, normal) * overlap;

                // Вдоль линии отступаем только от союзных героев, чтобы враги не отталкивали друг друга назад.
                if (other.Side == _unit.Side && !other.IsStructure)
                {
                    alongPush += Mathf.Min(0f, Vector2.Dot(away, direction)) * overlap;
                }
            }

            if (lateralPush != 0f || alongPush != 0f)
            {
                _lateral = Mathf.Clamp(_lateral + lateralPush * SeparationStrength * deltaTime, -MaxLateralOffset, MaxLateralOffset);
                _distance = Mathf.Clamp(_distance + alongPush * SeparationStrength * deltaTime, 0f, _route.Length);
            }
            else
            {
                _lateral = Mathf.MoveTowards(_lateral, _homeLateral, LateralReturnSpeed * deltaTime);
            }
        }

        private void ApplyPosition()
        {
            Vector2 point = _route.Evaluate(_distance, out Vector2 direction);
            Vector2 position = point + new Vector2(-direction.y, direction.x) * _lateral;
            _unit.Position = position;
            transform.position = new Vector3(position.x, position.y, 0f);
        }

        private void OnDrawGizmosSelected()
        {
            if (!_initialized)
            {
                return;
            }

            Gizmos.color = _unit.Side == BattleSide.User ? new Color(0.3f, 0.6f, 1f) : new Color(1f, 0.2f, 0.25f);
            Gizmos.DrawWireSphere(transform.position, _unit.BodyRadius + _unit.AttackRange);

            if (_unit.CurrentTarget != null)
            {
                Gizmos.DrawLine(transform.position, _unit.CurrentTarget.Position);
            }
        }
    }
}
