using System;
using System.Collections.Generic;
using Solutio.Heroes;

namespace Solutio.Battle
{
    /// <summary>Урон от эффекта (периодический, горение, кровотечение). Реализует движок.</summary>
    public delegate void EffectDamageFn(BattleUnit source, BattleUnit target, int damage);

    /// <summary>
    /// Исполнитель пассивов героев (чистый C#). Движок вызывает его по тикам, на ударах и при убийствах.
    /// Прибавка одного триггера не выше 25% базовой АТК (EffectLimits). Случайность — через переданный Random.
    /// </summary>
    public sealed class EffectRunner
    {
        private const int ArmorStepHp = 100;
        private const string FactionNav = "Навь";
        private const string FactionNezhit = "Нежить";

        private readonly UnitRegistry _registry;
        private readonly Random _random;
        private readonly List<BattleUnit> _pool = new List<BattleUnit>(16);
        private float _battleTime;

        public EffectRunner(UnitRegistry registry, Random random)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _random = random ?? throw new ArgumentNullException(nameof(random));
        }

        /// <summary>
        /// Старт боя: ауры ЗДР. «Царь-девица» и «Хозяйка Медной горы» поднимают макс. ЗДР танкам,
        /// «Домовой» — всем союзникам. Прибавка один раз на источник, не суммируется между собой.
        /// </summary>
        public void ApplyBattleStart()
        {
            IReadOnlyList<BattleUnit> units = _registry.All;
            for (int i = 0; i < units.Count; i++)
            {
                BattleUnit source = units[i];
                if (!source.IsAlive)
                {
                    continue;
                }

                if (source.Passive.Kind == PassiveKind.TankMaxHpAura || source.Passive.Kind == PassiveKind.AuraMaxHpTanks)
                {
                    ApplyMaxHpBonus(source, units, onlyTanks: true);
                }
                else if (source.Passive.Kind == PassiveKind.AuraMaxHpAtStart)
                {
                    ApplyMaxHpBonus(source, units, onlyTanks: false);
                }
            }
        }

        private void ApplyMaxHpBonus(BattleUnit source, IReadOnlyList<BattleUnit> units, bool onlyTanks)
        {
            for (int j = 0; j < units.Count; j++)
            {
                BattleUnit ally = units[j];
                if (ally == source || !IsAliveAllyHero(ally, source) || (onlyTanks && ally.Role != HeroRole.Tank))
                {
                    continue;
                }

                int bonus = Share(ally.MaxHp, source.Passive.Percent);
                if (bonus > 0 && !ally.Effects.MaxHpBonusFrom(source.Id))
                {
                    ally.Effects.MarkMaxHpBonus(source.Id);
                    ally.ApplyBonus(0, 0, bonus);
                }
            }
        }

        /// <summary>Шаг пассивов: таймеры, горение и кровотечение, периодические эффекты, регенерация, аура.</summary>
        public void Tick(float deltaTime, EffectDamageFn dealDamage = null)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            _battleTime += deltaTime;

            IReadOnlyList<BattleUnit> units = _registry.All;
            for (int i = 0; i < units.Count; i++)
            {
                BattleUnit unit = units[i];
                unit.Effects.Tick(deltaTime);
                unit.Effects.SelfArmorBonus = 0;
                unit.Effects.AuraArmorBonus = 0;
                unit.Effects.AuraSlowAttackFraction = 0f;
                unit.Effects.AuraDamageFraction = 0f;
                unit.Effects.AuraFlatDamage = 0;
                unit.Effects.AuraCarryDamageFraction = 0f;
                unit.Effects.MoveSlowFraction = 0f;
                unit.Effects.AuraRegenFraction = 0f;
            }

            // Ауры поддержки: считаются от живых источников каждый шаг.
            for (int i = 0; i < units.Count; i++)
            {
                BattleUnit source = units[i];
                if (source.IsAlive)
                {
                    ApplySupportAura(source, units);
                }
            }

            for (int i = 0; i < units.Count; i++)
            {
                BattleUnit unit = units[i];
                if (!unit.IsAlive)
                {
                    continue;
                }

                TickDamageOverTime(unit, deltaTime, dealDamage);
                if (!unit.IsAlive)
                {
                    continue;
                }

                if (unit.Effects.AuraRegenFraction > 0f && unit.CurrentHp < unit.MaxHp)
                {
                    float accumulated = unit.Effects.RegenRemainder + unit.MaxHp * unit.Effects.AuraRegenFraction * deltaTime;
                    int whole = (int)accumulated;
                    unit.Effects.RegenRemainder = accumulated - whole;
                    if (whole > 0)
                    {
                        unit.SetHp(unit.CurrentHp + whole);
                    }
                }

                PassiveSpec passive = unit.Passive;
                switch (passive.Kind)
                {
                    case PassiveKind.ArmorPerLostHp:
                    {
                        int steps = (unit.MaxHp - unit.CurrentHp) / ArmorStepHp;
                        int bonus = steps * passive.Flat;
                        unit.Effects.SelfArmorBonus = bonus > passive.Max ? passive.Max : bonus;
                        break;
                    }

                    case PassiveKind.ShieldSelfPeriodic:
                        if (AdvanceCharge(unit, deltaTime, passive.Interval))
                        {
                            unit.Effects.GrantShield(Share(unit.MaxHp, passive.Percent), passive.Duration, unit.MaxHp);
                        }

                        break;

                    case PassiveKind.ShieldRandomAlly:
                        if (AdvanceCharge(unit, deltaTime, passive.Interval))
                        {
                            BattleUnit ally = PickRandomAlly(unit);
                            if (ally != null)
                            {
                                ally.Effects.GrantShield(Share(ally.MaxHp, passive.Percent), passive.Duration, ally.MaxHp);
                            }
                        }

                        break;

                    case PassiveKind.StunRandomEnemy:
                        if (AdvanceCharge(unit, deltaTime, passive.Interval))
                        {
                            BattleUnit foe = PickRandomEnemy(unit, null);
                            if (foe != null)
                            {
                                foe.Effects.ApplyStun(passive.Duration);
                            }
                        }

                        break;

                    case PassiveKind.AoeEnemiesPeriodic:
                        if (dealDamage != null && AdvanceCharge(unit, deltaTime, passive.Interval))
                        {
                            FillEnemies(unit, null);
                            for (int j = 0; j < _pool.Count; j++)
                            {
                                dealDamage(unit, _pool[j], passive.Flat);
                            }
                        }

                        break;

                    case PassiveKind.RetaliateOnHit:
                    case PassiveKind.DodgeEvery:
                    case PassiveKind.BonusFirstHitPeriodic:
                        // Готовность копится до интервала; расход — при ударе.
                        unit.Effects.PassiveCharge = Math.Min(passive.Interval, unit.Effects.PassiveCharge + deltaTime);
                        break;

                    case PassiveKind.RegenWhenUnhurt:
                        if (unit.Effects.TimeSinceDamaged >= passive.Duration)
                        {
                            Regenerate(unit, deltaTime);
                        }

                        break;

                    case PassiveKind.AuraArmorAllies:
                        ApplyArmorAura(unit, passive.Flat);
                        break;

                    case PassiveKind.HealRandomAllyPeriodic:
                        if (AdvanceCharge(unit, deltaTime, passive.Interval))
                        {
                            BattleUnit ally = PickRandomAlly(unit);
                            if (ally != null)
                            {
                                ally.SetHp(ally.CurrentHp + Share(ally.MaxHp, passive.Percent));
                            }
                        }

                        break;

                    case PassiveKind.HealLowestAllyPeriodic:
                        if (AdvanceCharge(unit, deltaTime, passive.Interval))
                        {
                            BattleUnit weakest = PickLowestAlly(unit);
                            if (weakest != null)
                            {
                                weakest.SetHp(weakest.CurrentHp + Share(weakest.MaxHp, passive.Percent));
                            }
                        }

                        break;

                    case PassiveKind.ShieldFirstWoundedAlly:
                        if (AdvanceCharge(unit, deltaTime, passive.Interval))
                        {
                            BattleUnit wounded = PickFirstWoundedAlly(unit);
                            if (wounded != null)
                            {
                                wounded.Effects.GrantShield(Share(wounded.MaxHp, passive.Percent), passive.Duration, wounded.MaxHp);
                            }
                        }

                        break;

                    case PassiveKind.StunRandomEnemyChance:
                        if (AdvanceCharge(unit, deltaTime, passive.Interval))
                        {
                            BattleUnit foe = PickRandomEnemy(unit, null);
                            if (foe != null)
                            {
                                foe.Effects.ApplyStun(passive.Duration);
                            }
                        }

                        break;

                    case PassiveKind.ReduceEnemyDamageTop:
                        if (AdvanceCharge(unit, deltaTime, passive.Interval))
                        {
                            BattleUnit top = PickTopDamageEnemy(unit);
                            if (top != null)
                            {
                                top.Effects.ApplyDamageTakenReduction(passive.Percent, passive.Duration);
                            }
                        }

                        break;

                    case PassiveKind.ReduceFirstHitOnCarry:
                        if (AdvanceCharge(unit, deltaTime, passive.Interval))
                        {
                            ForEachAlly(unit, units, u =>
                            {
                                if (u.Role == HeroRole.Carry)
                                {
                                    u.Effects.FirstHitReductionArmed = true;
                                }
                            });
                        }

                        break;

                    case PassiveKind.AuraAttackSpeedAllies:
                        if (AdvanceCharge(unit, deltaTime, passive.Interval))
                        {
                            ApplyAttackSpeedToAllies(unit, passive.Percent, passive.Duration);
                        }

                        break;
                }
            }
        }

        /// <summary>Прибавки атакующего к урону удара: условия и триггеры. Прибавка удара не выше 25% базовой АТК.</summary>
        public int ModifyOutgoing(BattleUnit attacker, BattleUnit target, int damage)
        {
            if (damage <= 0)
            {
                return 0;
            }

            attacker.Effects.HitCount++;

            PassiveSpec passive = attacker.Passive;
            float percent = 0f;
            int flat = 0;

            switch (passive.Kind)
            {
                case PassiveKind.StaticDamageSpeedTrade:
                    percent = passive.Percent;
                    break;

                case PassiveKind.TimedDamageBonus:
                    if (_battleTime < passive.Duration)
                    {
                        percent = passive.Percent;
                    }

                    break;

                case PassiveKind.BonusEveryNthHit:
                    if (passive.Flat > 0 && attacker.Effects.HitCount % passive.Flat == 0)
                    {
                        percent = passive.Percent;
                    }

                    break;

                case PassiveKind.BonusFirstHitPeriodic:
                    if (attacker.Effects.PassiveCharge >= passive.Interval)
                    {
                        attacker.Effects.PassiveCharge = 0f;
                        percent = passive.Percent;
                    }

                    break;

                case PassiveKind.ArmorScaledDamage:
                {
                    int armor = target.Armor + target.Effects.ArmorBonus;
                    int steps = Math.Min(Math.Max(armor, 0), passive.Max);
                    percent = steps * passive.Percent;
                    break;
                }

                case PassiveKind.BonusVsLowHp:
                    if (target.CurrentHp < target.MaxHp * passive.Threshold)
                    {
                        percent = passive.Percent;
                    }

                    break;

                case PassiveKind.BonusVsFactions:
                    if (IsNavOrNezhit(target))
                    {
                        flat = passive.Flat;
                    }

                    break;
            }

            percent += attacker.Effects.AuraDamageFraction;
            if (attacker.Role == HeroRole.Carry)
            {
                percent += attacker.Effects.AuraCarryDamageFraction;
            }

            flat += attacker.Effects.AuraFlatDamage;

            int extra = (int)Math.Round(damage * percent, MidpointRounding.AwayFromZero) + flat;
            extra = EffectLimits.ClampFlat(attacker.BaseAttack, extra);
            return damage + extra;
        }

        /// <summary>Пассив цели перед уроном: уклонение, плоское и процентное снижение. Возвращает итоговый урон.</summary>
        public int ModifyIncomingHit(BattleUnit target, int damage)
        {
            if (damage <= 0)
            {
                return 0;
            }

            if (target.Effects.DamageTakenReductionFraction > 0f)
            {
                damage = Math.Max(DamageRules.MinDamage, (int)Math.Round(damage * (1f - target.Effects.DamageTakenReductionFraction), MidpointRounding.AwayFromZero));
            }

            if (target.Effects.FirstHitReductionArmed && target.Role == HeroRole.Carry)
            {
                target.Effects.FirstHitReductionArmed = false;
                damage = Math.Max(DamageRules.MinDamage, (int)Math.Round(damage * 0.5f, MidpointRounding.AwayFromZero));
            }

            PassiveSpec passive = target.Passive;
            switch (passive.Kind)
            {
                case PassiveKind.DodgeEvery:
                    if (target.Effects.PassiveCharge >= passive.Interval)
                    {
                        target.Effects.PassiveCharge = 0f;
                        return 0;
                    }

                    break;

                case PassiveKind.FlatDamageReduction:
                    return Math.Max(DamageRules.MinDamage, damage - passive.Flat);

                case PassiveKind.ReduceWhileHealthy:
                    if (target.CurrentHp > target.MaxHp * passive.Threshold)
                    {
                        int reduced = (int)Math.Round(damage * (1f - passive.Percent), MidpointRounding.AwayFromZero);
                        return Math.Max(DamageRules.MinDamage, reduced);
                    }

                    break;
            }

            return damage;
        }

        /// <summary>Эффекты атакующего, которые срабатывают при попадании: замедление, горение, кровь, снижение брони и регенерации.</summary>
        public void OnHitLanded(BattleUnit attacker, BattleUnit target)
        {
            if (target.Passive.Kind == PassiveKind.SlowAttackerOnHit)
            {
                attacker.Effects.ApplySlow(target.Passive.Percent, target.Passive.Duration);
            }

            PassiveSpec passive = attacker.Passive;
            switch (passive.Kind)
            {
                case PassiveKind.SlowOnHitChance:
                    if (_random.NextDouble() < passive.Chance)
                    {
                        target.Effects.ApplySlow(passive.Percent, passive.Duration);
                    }

                    break;

                case PassiveKind.BurnOnHit:
                    target.Effects.ApplyBurn(passive.Flat, passive.Duration, attacker);
                    break;

                case PassiveKind.BleedOnHitChance:
                    if (_random.NextDouble() < passive.Chance)
                    {
                        target.Effects.ApplyBleed(passive.Flat, passive.Duration, attacker);
                    }

                    break;

                case PassiveKind.RegenReduceOnHit:
                    target.Effects.ApplyRegenReduction(passive.Percent, passive.Duration);
                    break;

                case PassiveKind.ArmorShredOnHit:
                    target.Effects.ApplyArmorShred(passive.Flat, EffectLimits.MaxStacks, passive.Duration);
                    break;
            }
        }

        /// <summary>Дополнительный удар по другому врагу (Соловей-Разбойник): на каждый N-й удар, долей основного урона.</summary>
        public bool TryBonusStrike(BattleUnit attacker, BattleUnit target, int mainDamage, out BattleUnit victim, out int damage)
        {
            victim = null;
            damage = 0;
            PassiveSpec passive = attacker.Passive;
            if (passive.Kind != PassiveKind.BonusStrikeNthHit || passive.Flat <= 0 || mainDamage <= 0)
            {
                return false;
            }

            if (attacker.Effects.HitCount % passive.Flat != 0)
            {
                return false;
            }

            // «Соседний враг» = ближайший к основной цели из оставшихся врагов.
            FillEnemies(attacker, target);
            victim = NearestTo(target, _pool);
            if (victim == null)
            {
                return false;
            }

            int raw = (int)Math.Round(mainDamage * passive.Percent, MidpointRounding.AwayFromZero);
            damage = EffectLimits.ClampFlat(attacker.BaseAttack, raw);
            return damage > 0;
        }

        /// <summary>Эффекты убийцы: лечение (Ырка), ускорение атаки стаками (Ночница).</summary>
        public void OnKill(BattleUnit killer)
        {
            if (killer == null || !killer.IsAlive)
            {
                return;
            }

            switch (killer.Passive.Kind)
            {
                case PassiveKind.HealOnKill:
                    killer.SetHp(killer.CurrentHp + Share(killer.MaxHp, killer.Passive.Percent));
                    break;

                case PassiveKind.HasteOnKill:
                    killer.Effects.ApplyHaste(killer.Passive.Percent, EffectLimits.MaxStacks, killer.Passive.Duration);
                    break;
            }
        }

        /// <summary>
        /// Смерть единицы: Алконост лечит союзников, Макошь даёт щит ближайшему союзнику погибшего.
        /// Вызывает движок после удаления из реестра.
        /// </summary>
        public void OnUnitDeath(BattleUnit dead)
        {
            if (dead == null || dead.Kind != BattleUnitKind.Hero)
            {
                return;
            }

            IReadOnlyList<BattleUnit> units = _registry.All;
            for (int i = 0; i < units.Count; i++)
            {
                BattleUnit healer = units[i];
                // Алконост реагирует на смерть ВРАГА: погибший на другой стороне, лечатся союзники лекаря.
                if (healer.Side == dead.Side || healer.Kind != BattleUnitKind.Hero || !healer.IsAlive || healer.Passive.Kind != PassiveKind.HealOnAllyDeath)
                {
                    continue;
                }

                for (int j = 0; j < units.Count; j++)
                {
                    BattleUnit ally = units[j];
                    if (ally.Side == healer.Side && ally.Kind == BattleUnitKind.Hero && ally.IsAlive)
                    {
                        ally.SetHp(ally.CurrentHp + Share(ally.MaxHp, healer.Passive.Percent));
                    }
                }
            }

            for (int i = 0; i < units.Count; i++)
            {
                BattleUnit unit = units[i];
                if (unit.Side == dead.Side && unit.Kind == BattleUnitKind.Hero && unit.IsAlive && unit.Passive.Kind == PassiveKind.ShieldOnAllyDeath)
                {
                    BattleUnit nearest = PickNearestAlly(unit, dead);
                    if (nearest != null)
                    {
                        nearest.Effects.GrantShield(Share(nearest.MaxHp, unit.Passive.Percent), unit.Passive.Duration, nearest.MaxHp);
                    }
                }
            }
        }

        /// <summary>Интервал атаки с учётом статического пассива (Вила: скорость −20%) и эффектов.</summary>
        public float GetAttackIntervalScale(BattleUnit unit)
        {
            float scale = unit.Effects.AttackIntervalScale;
            if (unit.Passive.Kind == PassiveKind.StaticDamageSpeedTrade && unit.Passive.Secondary > 0f && unit.Passive.Secondary < 1f)
            {
                scale /= 1f - unit.Passive.Secondary;
            }

            return scale;
        }

        /// <summary>Доля вампиризма атакующего: предмет + пассив, не выше потолка.</summary>
        public float GetLifesteal(BattleUnit unit)
        {
            float passive = unit.Passive.Kind == PassiveKind.LifestealPercent ? unit.Passive.Percent : 0f;
            return EffectLimits.ClampPercent(unit.Effects.LifestealFraction + passive);
        }

        /// <summary>Урон, который цель возвращает атакующему: процент от нанесённого и плоский (Болотник).</summary>
        public int ReflectDamage(BattleUnit target, int dealt)
        {
            if (dealt <= 0)
            {
                return 0;
            }

            float passive = target.Passive.Kind == PassiveKind.ReflectPercent ? target.Passive.Percent : 0f;
            float percent = EffectLimits.ClampPercent(target.Effects.ReflectFraction + passive);
            int total = (int)Math.Round(dealt * percent, MidpointRounding.AwayFromZero);
            if (target.Passive.Kind == PassiveKind.ReflectFlat)
            {
                total += target.Passive.Flat;
            }

            return total;
        }

        /// <summary>Ответный удар (Змей Горыныч): раз в интервал, с шансом, по случайному врагу.</summary>
        public bool TryRetaliate(BattleUnit target, out BattleUnit victim, out int damage)
        {
            victim = null;
            damage = 0;
            PassiveSpec passive = target.Passive;
            if (passive.Kind != PassiveKind.RetaliateOnHit || target.Effects.PassiveCharge < passive.Interval)
            {
                return false;
            }

            target.Effects.PassiveCharge = 0f;
            if (_random.NextDouble() >= passive.Chance)
            {
                return false;
            }

            victim = PickRandomEnemy(target, null);
            damage = passive.Flat;
            return victim != null && damage > 0;
        }

        /// <summary>Возрождение героя с долей ЗДР (Кощей): один раз за бой. Возвращает true, если смерть отменена.</summary>
        public bool TryReviveOnDeath(BattleUnit unit)
        {
            if (unit.Kind != BattleUnitKind.Hero || unit.Passive.Kind != PassiveKind.SelfReviveOnce || unit.Effects.SelfReviveUsed)
            {
                return false;
            }

            unit.Effects.SelfReviveUsed = true;
            int hp = (int)Math.Ceiling(unit.MaxHp * unit.Passive.Percent);
            unit.SetHp(hp < 1 ? 1 : hp);
            return true;
        }

        private void TickDamageOverTime(BattleUnit unit, float deltaTime, EffectDamageFn dealDamage)
        {
            if (dealDamage == null)
            {
                return;
            }

            BattleUnit burnSource = unit.Effects.BurnSource;
            int burn = unit.Effects.ConsumeBurn(deltaTime);
            if (burn > 0 && burnSource != null)
            {
                dealDamage(burnSource, unit, burn);
            }

            if (!unit.IsAlive)
            {
                return;
            }

            BattleUnit bleedSource = unit.Effects.BleedSource;
            int bleed = unit.Effects.ConsumeBleed(deltaTime);
            if (bleed > 0 && bleedSource != null)
            {
                dealDamage(bleedSource, unit, bleed);
            }
        }

        private bool AdvanceCharge(BattleUnit unit, float deltaTime, float interval)
        {
            if (interval <= 0f)
            {
                return false;
            }

            float charge = unit.Effects.PassiveCharge + deltaTime * unit.Effects.PassiveRateScale;
            if (charge >= interval)
            {
                unit.Effects.PassiveCharge = charge - interval;
                return true;
            }

            unit.Effects.PassiveCharge = charge;
            return false;
        }

        private static void Regenerate(BattleUnit unit, float deltaTime)
        {
            float rate = unit.Passive.Percent * (1f - unit.Effects.RegenReductionFraction);
            float accumulated = unit.Effects.RegenRemainder + unit.MaxHp * rate * deltaTime;
            int whole = (int)accumulated;
            unit.Effects.RegenRemainder = accumulated - whole;
            if (whole > 0 && unit.CurrentHp < unit.MaxHp)
            {
                unit.SetHp(unit.CurrentHp + whole);
            }
        }

        /// <summary>Аура поддержки каждый шаг: только живые союзники (или враги, для замедлений).</summary>
        private void ApplySupportAura(BattleUnit source, IReadOnlyList<BattleUnit> units)
        {
            PassiveSpec passive = source.Passive;
            switch (passive.Kind)
            {
                case PassiveKind.AuraDamageAllies:
                    ForEachAlly(source, units, u => u.Effects.AuraDamageFraction = Max(u.Effects.AuraDamageFraction, passive.Percent));
                    break;

                case PassiveKind.AuraFlatDamageAllies:
                    ForEachAlly(source, units, u => u.Effects.AuraFlatDamage = Math.Max(u.Effects.AuraFlatDamage, passive.Flat));
                    break;

                case PassiveKind.AuraDamageCarries:
                    ForEachAlly(source, units, u =>
                    {
                        if (u.Role == HeroRole.Carry)
                        {
                            u.Effects.AuraCarryDamageFraction = Max(u.Effects.AuraCarryDamageFraction, passive.Percent);
                        }
                    });
                    break;

                case PassiveKind.AuraRegenAllies:
                    ForEachAlly(source, units, u => u.Effects.AuraRegenFraction = Max(u.Effects.AuraRegenFraction, passive.Percent));
                    break;

                case PassiveKind.AuraSlowEnemiesAttack:
                    ForEachEnemy(source, units, u => u.Effects.AuraSlowAttackFraction = Max(u.Effects.AuraSlowAttackFraction, passive.Percent));
                    break;

                case PassiveKind.AuraSlowEnemiesMove:
                    ForEachEnemy(source, units, u => u.Effects.MoveSlowFraction = Max(u.Effects.MoveSlowFraction, passive.Percent));
                    break;
            }
        }

        private void ApplyAttackSpeedToAllies(BattleUnit source, float fraction, float duration)
        {
            IReadOnlyList<BattleUnit> units = _registry.All;
            ForEachAlly(source, units, u => u.Effects.ApplyAttackSpeedBuff(fraction, duration));
        }

        private static float Max(float a, float b) => a > b ? a : b;

        private static void ForEachAlly(BattleUnit source, IReadOnlyList<BattleUnit> units, Action<BattleUnit> action)
        {
            for (int i = 0; i < units.Count; i++)
            {
                BattleUnit u = units[i];
                if (u != source && IsAliveAllyHero(u, source))
                {
                    action(u);
                }
            }
        }

        private static void ForEachEnemy(BattleUnit source, IReadOnlyList<BattleUnit> units, Action<BattleUnit> action)
        {
            for (int i = 0; i < units.Count; i++)
            {
                BattleUnit u = units[i];
                if (u.Side != source.Side && u.IsAlive && (u.Kind == BattleUnitKind.Hero || u.Kind == BattleUnitKind.Creep))
                {
                    action(u);
                }
            }
        }

        private IEnumerable<BattleUnit> AlliesOf(BattleUnit source)
        {
            IReadOnlyList<BattleUnit> units = _registry.All;
            for (int i = 0; i < units.Count; i++)
            {
                if (units[i] != source && IsAliveAllyHero(units[i], source))
                {
                    yield return units[i];
                }
            }
        }

        private BattleUnit PickLowestAlly(BattleUnit source)
        {
            BattleUnit best = null;
            float bestShare = float.MaxValue;
            foreach (BattleUnit ally in AlliesOf(source))
            {
                float share = (float)ally.CurrentHp / ally.MaxHp;
                if (share < bestShare)
                {
                    bestShare = share;
                    best = ally;
                }
            }

            return best;
        }

        private BattleUnit PickFirstWoundedAlly(BattleUnit source)
        {
            foreach (BattleUnit ally in AlliesOf(source))
            {
                if (ally.CurrentHp < ally.MaxHp)
                {
                    return ally;
                }
            }

            return null;
        }

        private BattleUnit PickTopDamageEnemy(BattleUnit source)
        {
            BattleUnit best = null;
            int bestAttack = -1;
            IReadOnlyList<BattleUnit> units = _registry.All;
            for (int i = 0; i < units.Count; i++)
            {
                BattleUnit u = units[i];
                bool enemy = u.Side != source.Side && u.IsAlive && u.Kind == BattleUnitKind.Hero;
                if (enemy && u.Attack > bestAttack)
                {
                    bestAttack = u.Attack;
                    best = u;
                }
            }

            return best;
        }

        private BattleUnit PickNearestAlly(BattleUnit source, BattleUnit dead)
        {
            BattleUnit best = null;
            float bestDistance = float.MaxValue;
            foreach (BattleUnit ally in AlliesOf(source))
            {
                if (ally == dead)
                {
                    continue;
                }

                float distance = DistanceBetween(ally, dead);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = ally;
                }
            }

            return best;
        }

        private static BattleUnit NearestTo(BattleUnit origin, List<BattleUnit> candidates)
        {
            BattleUnit best = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < candidates.Count; i++)
            {
                float distance = DistanceBetween(origin, candidates[i]);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = candidates[i];
                }
            }

            return best;
        }

        private static float DistanceBetween(BattleUnit a, BattleUnit b)
        {
            float dx = a.Position.x - b.Position.x;
            float dy = a.Position.y - b.Position.y;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        private void ApplyArmorAura(BattleUnit source, int armor)
        {
            IReadOnlyList<BattleUnit> units = _registry.All;
            for (int i = 0; i < units.Count; i++)
            {
                BattleUnit ally = units[i];
                if (ally == source || !IsAliveAllyHero(ally, source))
                {
                    continue;
                }

                if (armor > ally.Effects.AuraArmorBonus)
                {
                    ally.Effects.AuraArmorBonus = armor;
                }
            }
        }

        private BattleUnit PickRandomAlly(BattleUnit source)
        {
            _pool.Clear();
            IReadOnlyList<BattleUnit> units = _registry.All;
            for (int i = 0; i < units.Count; i++)
            {
                if (units[i] != source && IsAliveAllyHero(units[i], source))
                {
                    _pool.Add(units[i]);
                }
            }

            return PickFromPool();
        }

        private BattleUnit PickRandomEnemy(BattleUnit source, BattleUnit exclude)
        {
            FillEnemies(source, exclude);
            return PickFromPool();
        }

        /// <summary>Заполняет пул живыми вражескими героями и крипами (без построек), кроме исключённой цели.</summary>
        private void FillEnemies(BattleUnit source, BattleUnit exclude)
        {
            _pool.Clear();
            IReadOnlyList<BattleUnit> units = _registry.All;
            for (int i = 0; i < units.Count; i++)
            {
                BattleUnit unit = units[i];
                bool targetable = unit.Kind == BattleUnitKind.Hero || unit.Kind == BattleUnitKind.Creep;
                if (unit != exclude && unit.Side != source.Side && unit.IsAlive && !unit.IsUntargetable && targetable)
                {
                    _pool.Add(unit);
                }
            }
        }

        private BattleUnit PickFromPool()
        {
            return _pool.Count == 0 ? null : _pool[_random.Next(_pool.Count)];
        }

        private static bool IsNavOrNezhit(BattleUnit unit)
        {
            return unit.Faction == FactionNav || unit.Faction == FactionNezhit;
        }

        private static bool IsAliveAllyHero(BattleUnit unit, BattleUnit source)
        {
            return unit.Kind == BattleUnitKind.Hero && unit.IsAlive && unit.Side == source.Side;
        }

        /// <summary>Доля от макс. ЗДР, вниз до целого. Допуск 1e-4 гасит ошибку float (400 × 0.02f = 7.9999… в Unity).</summary>
        private static int Share(int maxHp, float percent)
        {
            return (int)Math.Floor(maxHp * percent + 1e-4f);
        }
    }
}
