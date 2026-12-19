using System;
using System.Collections.Generic;

namespace Solutio.Battle
{
    /// <summary>Результат одного удара: кто, кого, сколько и чем закончилось.</summary>
    public readonly struct DamageEvent
    {
        public readonly BattleUnit Attacker;
        public readonly BattleUnit Target;
        public readonly int Damage;
        public readonly int HpBefore;
        public readonly int HpAfter;

        public bool IsKill => HpAfter == 0;

        public DamageEvent(BattleUnit attacker, BattleUnit target, int damage, int hpBefore, int hpAfter)
        {
            Attacker = attacker;
            Target = target;
            Damage = damage;
            HpBefore = hpBefore;
            HpAfter = hpAfter;
        }
    }

    /// <summary>
    /// День 17. Математическое ядро симуляции боя (Model в MVC, чистый C#, без MonoBehaviour).
    /// Урон и смерть считаются мгновенно в модели: цель с 0 ЗДР выбывает в тот же момент,
    /// и следующие атакующие этого же тика её уже не бьют. Визуал (анимации, VFX, золото)
    /// только подписывается на события и на состояние модели не влияет.
    /// </summary>
    public sealed class SimulationEngine
    {
        private readonly UnitRegistry _registry;
        private readonly Dictionary<int, float> _cooldowns;
        private readonly List<BattleUnit> _attackers;
        private readonly List<BattleUnit> _fallen;
        private readonly List<BattleUnit> _killers;
        private readonly List<BattleUnit> _respawnUnits;
        private readonly List<float> _respawnTimers;
        private bool _finishRaised;
        private readonly int[] _initialSecondTowers = new int[2];
        private readonly Dictionary<int, float> _lastCombat = new Dictionary<int, float>(16);
        private readonly Dictionary<int, float> _regenRemainder = new Dictionary<int, float>(16);
        private readonly EffectRunner _effects;
        private readonly ItemEffectRunner _items;

        /// <summary>Реестр единиц, над которым идёт расчёт.</summary>
        public UnitRegistry Registry => _registry;

        /// <summary>Время симуляции с начала боя, секунд.</summary>
        public float ElapsedTime { get; private set; }

        /// <summary>Бой закончен: одна из баз уничтожена.</summary>
        public bool IsFinished { get; private set; }

        /// <summary>Победившая сторона (имеет смысл только при IsFinished).</summary>
        public BattleSide Winner { get; private set; }

        /// <summary>Героев, ожидающих возрождения.</summary>
        public int PendingRespawns => _respawnUnits.Count;

        /// <summary>Нанесено ударов.</summary>
        public int TotalHits { get; private set; }

        /// <summary>Выбыло единиц.</summary>
        public int TotalDeaths { get; private set; }

        /// <summary>Отменено ударов по выбывшим или недоступным целям.</summary>
        public int CancelledHits { get; private set; }

        /// <summary>Удар нанесён (урон уже применён к модели).</summary>
        public event Action<DamageEvent> OnDamageDealt;

        /// <summary>Единица выбыла: удалена из реестра, цели на неё сброшены. Второй аргумент — убийца.</summary>
        public event Action<BattleUnit, BattleUnit> OnUnitDied;

        /// <summary>Герой выбыл и поставлен в очередь возрождения. Второй аргумент — задержка, секунд.</summary>
        public event Action<BattleUnit, float> OnRespawnScheduled;

        /// <summary>Герой возрождён: вернулся в реестр с полным ЗДР. Позицию и видимость выставляет визуал.</summary>
        public event Action<BattleUnit> OnUnitRespawned;

        /// <summary>Бой окончен. Аргумент — победившая сторона.</summary>
        public event Action<BattleSide> OnBattleFinished;

        public SimulationEngine(UnitRegistry registry, int randomSeed = 1)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _effects = new EffectRunner(registry, new Random(randomSeed));
            _items = new ItemEffectRunner(registry, new Random(randomSeed + 1));
            int capacity = Math.Max(registry.Count, 16);
            _cooldowns = new Dictionary<int, float>(capacity);
            _attackers = new List<BattleUnit>(capacity);
            _fallen = new List<BattleUnit>(8);
            _killers = new List<BattleUnit>(8);
            _respawnUnits = new List<BattleUnit>(10);
            _respawnTimers = new List<float>(10);
            CountInitialSecondTowers();
            UpdateTierLocks();
            _items.ApplyBattleStart();
            _effects.ApplyBattleStart();
        }

        /// <summary>
        /// Шаг симуляции. Порядок: перезарядка → удары по живым целям в радиусе →
        /// удаление выбывших из реестра (со сбросом целей) → проверка конца боя.
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (IsFinished || deltaTime <= 0f)
            {
                return;
            }

            ElapsedTime += deltaTime;
            ProcessRespawns(deltaTime);
            ProcessRegeneration(deltaTime);
            ProcessEffectTimers(deltaTime);

            // Снимок списка: реестр меняется при удалении выбывших, обход по нему напрямую небезопасен.
            _attackers.Clear();
            IReadOnlyList<BattleUnit> units = _registry.All;
            for (int i = 0; i < units.Count; i++)
            {
                _attackers.Add(units[i]);
            }

            for (int i = 0; i < _attackers.Count; i++)
            {
                BattleUnit attacker = _attackers[i];
                if (!attacker.IsAlive || attacker.Effects.IsStunned)
                {
                    continue;
                }

                float cooldown = GetCooldown(attacker) - deltaTime;
                BattleUnit target = attacker.CurrentTarget;

                if (target == null)
                {
                    // Без цели оружие «взводится» и ждёт, первый удар по новой цели — сразу.
                    _cooldowns[attacker.Id] = cooldown > 0f ? cooldown : 0f;
                    continue;
                }

                if (target.IsUntargetable)
                {
                    attacker.CurrentTarget = null;
                    _cooldowns[attacker.Id] = cooldown > 0f ? cooldown : 0f;
                    continue;
                }

                if (!target.IsAlive)
                {
                    // Цель выбыла раньше в этом же тике: удар отменён, прицел сброшен.
                    attacker.CurrentTarget = null;
                    CancelledHits++;
                    _cooldowns[attacker.Id] = cooldown > 0f ? cooldown : 0f;
                    continue;
                }

                if (cooldown > 0f)
                {
                    _cooldowns[attacker.Id] = cooldown;
                    continue;
                }

                if (!DamageRules.CanHit(attacker, target))
                {
                    _cooldowns[attacker.Id] = 0f;
                    continue;
                }

                ApplyHit(attacker, target);
                _cooldowns[attacker.Id] = cooldown + DamageRules.GetAttackInterval(attacker) * _effects.GetAttackIntervalScale(attacker) * _items.GetAttackIntervalMultiplier(attacker);

                if (IsFinished)
                {
                    break;
                }
            }

            RemoveFallen();
        }

        /// <summary>
        /// Мгновенно наносит урон в обход перезарядки (для способностей и тестов).
        /// Возвращает false, если цель уже выбыла или не может получить урон от атакующего.
        /// </summary>
        public bool ApplyDamage(BattleUnit attacker, BattleUnit target, int damage)
        {
            if (target != null && !target.IsAlive)
            {
                CancelledHits++;
                return false;
            }

            if (IsFinished || target == null || damage <= 0)
            {
                return false;
            }

            if (attacker != null && attacker.Side == target.Side)
            {
                return false;
            }

            DealDamage(attacker, target, damage);
            RemoveFallen();
            return true;
        }

        /// <summary>
        /// Ярусы построек (как в Dota 2): башня T2 закрыта, пока жива T1 той же линии и стороны;
        /// база закрыта, пока не пала ни одна из T2 своей стороны. Закрытая постройка не получает урон.
        /// </summary>
        public void UpdateTierLocks()
        {
            IReadOnlyList<BattleUnit> units = _registry.All;
            for (int i = 0; i < units.Count; i++)
            {
                BattleUnit unit = units[i];
                if (!unit.IsStructure)
                {
                    continue;
                }

                if (unit.Kind == BattleUnitKind.Base)
                {
                    int secondAlive = 0;
                    for (int j = 0; j < units.Count; j++)
                    {
                        BattleUnit other = units[j];
                        if (other.Kind == BattleUnitKind.Tower && other.Side == unit.Side && other.Tier == 2 && other.IsAlive)
                        {
                            secondAlive++;
                        }
                    }

                    int initial = _initialSecondTowers[(int)unit.Side];
                    unit.IsUntargetable = initial > 0 && secondAlive >= initial;
                    continue;
                }

                if (unit.Tier < 2)
                {
                    unit.IsUntargetable = false;
                    continue;
                }

                bool firstAlive = false;
                for (int j = 0; j < units.Count; j++)
                {
                    BattleUnit other = units[j];
                    if (other.Kind == BattleUnitKind.Tower && other.Side == unit.Side && other.Lane == unit.Lane && other.Tier == 1 && other.IsAlive)
                    {
                        firstAlive = true;
                        break;
                    }
                }

                unit.IsUntargetable = firstAlive;
            }
        }

        private void CountInitialSecondTowers()
        {
            IReadOnlyList<BattleUnit> units = _registry.All;
            for (int i = 0; i < units.Count; i++)
            {
                BattleUnit unit = units[i];
                if (unit.Kind == BattleUnitKind.Tower && unit.Tier == 2)
                {
                    _initialSecondTowers[(int)unit.Side]++;
                }
            }
        }

        /// <summary>Оставшаяся перезарядка единицы, секунд (0 — готова бить).</summary>
        public float GetCooldown(BattleUnit unit)
        {
            if (unit == null)
            {
                throw new ArgumentNullException(nameof(unit));
            }

            return _cooldowns.TryGetValue(unit.Id, out float cooldown) ? cooldown : 0f;
        }

        private void MarkCombat(BattleUnit unit)
        {
            if (unit != null && unit.Kind == BattleUnitKind.Hero)
            {
                _lastCombat[unit.Id] = ElapsedTime;
            }
        }

        /// <summary>Регенерация героев: у своей базы 10%/с (фонтан), вне боя 1%/с, в бою нет.</summary>
        private void ProcessRegeneration(float deltaTime)
        {
            IReadOnlyList<BattleUnit> units = _registry.All;
            for (int i = 0; i < units.Count; i++)
            {
                BattleUnit unit = units[i];
                if (unit.Kind != BattleUnitKind.Hero || !unit.IsAlive || unit.CurrentHp >= unit.MaxHp)
                {
                    continue;
                }

                float rate = 0f;
                if (IsAtOwnFountain(unit, units))
                {
                    rate = DamageRules.FountainPerSecond;
                }
                else if (!_lastCombat.TryGetValue(unit.Id, out float last) || ElapsedTime - last >= DamageRules.OutOfCombatDelay)
                {
                    rate = DamageRules.RegenPerSecond;
                }

                if (rate <= 0f)
                {
                    continue;
                }

                _regenRemainder.TryGetValue(unit.Id, out float remainder);
                remainder += unit.MaxHp * rate * deltaTime;
                int whole = (int)remainder;
                _regenRemainder[unit.Id] = remainder - whole;
                if (whole > 0)
                {
                    unit.SetHp(unit.CurrentHp + whole);
                }
            }
        }

        private static bool IsAtOwnFountain(BattleUnit hero, IReadOnlyList<BattleUnit> units)
        {
            for (int i = 0; i < units.Count; i++)
            {
                BattleUnit other = units[i];
                if (other.Kind == BattleUnitKind.Base && other.Side == hero.Side)
                {
                    return other.GetEdgeDistance(hero.Position) <= DamageRules.FountainRadius;
                }
            }

            return false;
        }

        private void ProcessRespawns(float deltaTime)
        {
            for (int i = _respawnUnits.Count - 1; i >= 0; i--)
            {
                float left = _respawnTimers[i] - deltaTime;
                if (left > 0f)
                {
                    _respawnTimers[i] = left;
                    continue;
                }

                BattleUnit unit = _respawnUnits[i];
                _respawnUnits.RemoveAt(i);
                _respawnTimers.RemoveAt(i);

                unit.Revive();
                _registry.Add(unit);
                OnUnitRespawned?.Invoke(unit);
            }
        }

        private void ApplyHit(BattleUnit attacker, BattleUnit target)
        {
            int damage = DamageRules.CalculateDamage(attacker, target);
            if (target.IsStructure)
            {
                damage = (int)Math.Round(damage * DamageRules.GetStructurePressure(ElapsedTime), MidpointRounding.AwayFromZero);
            }

            // Прибавки атакующего (бонусы керри). Затем пассив цели: уклонение, снижение урона. 0 — удар не прошёл.
            damage = _effects.ModifyOutgoing(attacker, target, damage);
            damage = _items.ModifyOutgoing(attacker, target, damage);
            damage = _effects.ModifyIncomingHit(target, damage);
            damage = _items.ModifyIncoming(target, damage);
            if (damage <= 0)
            {
                return;
            }

            int dealt = DealDamage(attacker, target, damage);
            _effects.OnHitLanded(attacker, target);
            _items.OnHitLanded(attacker, target);

            // Дополнительный удар по другому врагу (Соловей-Разбойник).
            if (dealt > 0 && _effects.TryBonusStrike(attacker, target, dealt, out BattleUnit extraVictim, out int extraDamage) && extraVictim.IsAlive)
            {
                DealDamage(attacker, extraVictim, extraDamage);
            }

            // Вампиризм атакующего: доля нанесённого урона возвращается ЗДР, не выше максимума.
            if (dealt > 0 && attacker.IsAlive)
            {
                int heal = (int)Math.Floor(dealt * _effects.GetLifesteal(attacker) + 1e-4f);
                if (heal > 0)
                {
                    attacker.SetHp(attacker.CurrentHp + heal);
                }
            }

            // Отражение цели: часть урона уходит атакующему. Отражённый удар сам не отражается.
            if (dealt > 0 && target.IsAlive && attacker.IsAlive)
            {
                int back = _effects.ReflectDamage(target, dealt);
                if (back > 0)
                {
                    DealDamage(target, attacker, back);
                }
            }

            // Ответный удар цели (Змей Горыныч): по случайному врагу, раз в интервал, с шансом.
            if (target.IsAlive && _effects.TryRetaliate(target, out BattleUnit victim, out int retaliation))
            {
                DealDamage(target, victim, retaliation);
            }
        }

        /// <summary>
        /// Наносит урон модели. Сначала его поглощает щит цели. Возвращает ЗДР, реально снятое с цели.
        /// Если цель возрождается (Кощей), смерть отменяется.
        /// </summary>
        private int DealDamage(BattleUnit attacker, BattleUnit target, int damage)
        {
            int incoming = target.Effects.Absorb(damage);
            if (damage > 0)
            {
                target.Effects.MarkDamaged();
            }

            int hpBefore = target.CurrentHp;
            MarkCombat(attacker);
            MarkCombat(target);
            int newHp = hpBefore - incoming;
            if (newHp <= 0 && target.Effects.HpFloorTimeLeft > 0f)
            {
                newHp = 1;
            }

            target.SetHp(newHp);
            int hpAfter = target.CurrentHp;

            if (hpAfter <= 0 && (_effects.TryReviveOnDeath(target) || _items.TryCheatDeath(target)))
            {
                hpAfter = target.CurrentHp;
            }

            int lost = hpBefore - hpAfter > 0 ? hpBefore - hpAfter : 0;
            TotalHits++;

            OnDamageDealt?.Invoke(new DamageEvent(attacker, target, lost, hpBefore, hpAfter));

            if (hpAfter > 0)
            {
                return lost;
            }

            // Смерть фиксируется в модели сразу: IsAlive = false, свой прицел сброшен в SetHp.
            _fallen.Add(target);
            _killers.Add(attacker);

            if (target.Kind == BattleUnitKind.Base && !IsFinished)
            {
                IsFinished = true;
                Winner = target.Side == BattleSide.User ? BattleSide.Ai : BattleSide.User;
            }

            return lost;
        }

        private void ProcessEffectTimers(float deltaTime)
        {
            // Порядок важен: пассивы сбрасывают и пересчитывают ауры, предметы добавляют свои поверх.
            _effects.Tick(deltaTime, EffectDamage);
            _items.Tick(deltaTime);
        }

        /// <summary>Урон от эффекта (горение, кровь, периодические). Не отражается и не даёт вампиризма.</summary>
        private void EffectDamage(BattleUnit source, BattleUnit target, int damage)
        {
            if (target.IsAlive && source.IsAlive)
            {
                DealDamage(source, target, damage);
            }
        }

        private void RemoveFallen()
        {
            for (int i = 0; i < _fallen.Count; i++)
            {
                BattleUnit unit = _fallen[i];
                if (!_registry.Remove(unit))
                {
                    continue;
                }

                _cooldowns.Remove(unit.Id);
                TotalDeaths++;
                _effects.OnKill(_killers[i]);
                _items.OnKill(_killers[i]);
                _effects.OnUnitDeath(unit);
                OnUnitDied?.Invoke(unit, _killers[i]);

                // Герои воскресают, постройки — нет. После конца боя очередь не пополняется.
                if (unit.Kind == BattleUnitKind.Hero && !IsFinished)
                {
                    float delay = DamageRules.GetRespawnDelay(ElapsedTime);
                    _respawnUnits.Add(unit);
                    _respawnTimers.Add(delay);
                    OnRespawnScheduled?.Invoke(unit, delay);
                }
            }

            bool structureFell = false;
            for (int i = 0; i < _fallen.Count; i++)
            {
                if (_fallen[i].IsStructure)
                {
                    structureFell = true;
                    break;
                }
            }

            _fallen.Clear();
            _killers.Clear();

            if (structureFell)
            {
                UpdateTierLocks();
            }

            if (IsFinished && !_finishRaised)
            {
                _finishRaised = true;
                OnBattleFinished?.Invoke(Winner);
            }
        }    }
}
