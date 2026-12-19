using System;
using System.Collections.Generic;
using Solutio.Heroes;

namespace Solutio.Battle
{
    /// <summary>
    /// Исполнитель эффектов предметов (чистый C#). Работает рядом с EffectRunner: сначала предметы,
    /// затем пассивы героя. Прибавка урона от одного удара ограничена 25% базовой АТК (EffectLimits).
    /// </summary>
    public sealed class ItemEffectRunner
    {
        private readonly UnitRegistry _registry;
        private readonly Random _random;
        private readonly List<BattleUnit> _pool = new List<BattleUnit>(16);
        private float _battleTime;

        public ItemEffectRunner(UnitRegistry registry, Random random)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _random = random ?? throw new ArgumentNullException(nameof(random));
        }

        /// <summary>Старт боя: постоянные статы и однократные эффекты (щит, лечение, вампиризм, Аура Короны).</summary>
        public void ApplyBattleStart()
        {
            IReadOnlyList<BattleUnit> units = _registry.All;
            for (int i = 0; i < units.Count; i++)
            {
                BattleUnit unit = units[i];
                if (unit.Kind != BattleUnitKind.Hero)
                {
                    continue;
                }

                foreach (ItemSpec spec in unit.ItemSpecs)
                {
                    if (!spec.Active)
                    {
                        continue;
                    }

                    switch (spec.Kind)
                    {
                        case ItemEffectKind.Lifesteal:
                            unit.Effects.SetLifesteal(spec.Percent);
                            break;

                        case ItemEffectKind.DamageCap:
                            unit.Effects.StaticItemArmor = spec.Flat;
                            break;

                        case ItemEffectKind.StartShield:
                            unit.Effects.GrantShield(Share(unit.MaxHp, spec.Percent), spec.Duration, unit.MaxHp);
                            break;

                        case ItemEffectKind.HeartOfLife:
                            unit.ApplyBonus(0, 0, Share(unit.MaxHp, spec.Percent));
                            break;

                        case ItemEffectKind.PassiveRate:
                            unit.Effects.PassiveRateScale = 1f + spec.Percent;
                            break;

                        case ItemEffectKind.CrownAura:
                            ApplyCrownStart(unit, spec, units);
                            break;
                    }
                }
            }
        }

        /// <summary>Шаг предметов: броня по времени и HP, регенерация, периодические эффекты, аура Короны.</summary>
        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            _battleTime += deltaTime;
            IReadOnlyList<BattleUnit> units = _registry.All;

            for (int i = 0; i < units.Count; i++)
            {
                units[i].Effects.DynamicItemArmor = 0;
            }

            for (int i = 0; i < units.Count; i++)
            {
                BattleUnit unit = units[i];
                if (!unit.IsAlive || unit.Kind != BattleUnitKind.Hero || unit.ItemSpecs.Count == 0)
                {
                    continue;
                }

                int armor = 0;
                float regen = 0f;
                foreach (ItemSpec spec in unit.ItemSpecs)
                {
                    if (!spec.Active)
                    {
                        continue;
                    }

                    switch (spec.Kind)
                    {
                        case ItemEffectKind.ArmorFirstSeconds:
                            if (_battleTime < spec.Duration)
                            {
                                armor += spec.Flat;
                            }

                            break;

                        case ItemEffectKind.ArmorPerMinute:
                            armor += Math.Min(spec.Max, (int)(_battleTime / 60f) * spec.Flat);
                            break;

                        case ItemEffectKind.ArmorBelowHp:
                            if (unit.CurrentHp < unit.MaxHp * spec.Threshold)
                            {
                                armor += spec.Flat;
                            }

                            break;

                        case ItemEffectKind.ArmorAboveHp:
                            if (unit.CurrentHp > unit.MaxHp * spec.Threshold)
                            {
                                armor += spec.Flat;
                            }

                            break;

                        case ItemEffectKind.Regen:
                            regen += spec.Percent;
                            break;

                        case ItemEffectKind.PeriodicBonusHit:
                            spec.Charge = Math.Min(spec.Interval, spec.Charge + deltaTime);
                            break;

                        case ItemEffectKind.PeriodicSlowEnemies:
                            if (Advance(spec, deltaTime))
                            {
                                FillEnemies(unit);
                                for (int j = 0; j < _pool.Count; j++)
                                {
                                    _pool[j].Effects.ApplySlow(spec.Percent, spec.Duration);
                                }
                            }

                            break;

                        case ItemEffectKind.PeriodicHealSupports:
                            if (Advance(spec, deltaTime))
                            {
                                for (int j = 0; j < units.Count; j++)
                                {
                                    BattleUnit ally = units[j];
                                    if (ally != unit && ally.Side == unit.Side && ally.Kind == BattleUnitKind.Hero && ally.IsAlive && ally.Role == HeroRole.Support)
                                    {
                                        ally.SetHp(ally.CurrentHp + Share(ally.MaxHp, spec.Percent));
                                    }
                                }
                            }

                            break;

                        case ItemEffectKind.HeartOfLife:
                            if (!spec.Used && unit.CurrentHp < unit.MaxHp * spec.Threshold)
                            {
                                spec.Used = true;
                                unit.SetHp(unit.CurrentHp + Share(unit.MaxHp, spec.Percent2));
                            }

                            break;

                        case ItemEffectKind.CrownAura:
                            ApplyCrownAura(unit, spec, units);
                            break;
                    }
                }

                unit.Effects.DynamicItemArmor = armor;
                ApplyRegen(unit, regen, deltaTime);
            }
        }

        /// <summary>Множитель интервала атаки от предметов (Scout Recurve: +5% скорости).</summary>
        public float GetAttackIntervalMultiplier(BattleUnit unit)
        {
            float multiplier = 1f;
            foreach (ItemSpec spec in unit.ItemSpecs)
            {
                if (spec.Active && spec.Kind == ItemEffectKind.AttackSpeed)
                {
                    multiplier /= 1f + spec.Percent;
                }
            }

            return multiplier;
        }

        /// <summary>Прибавки атакующего предметами к урону удара. Возвращает итоговый урон.</summary>
        public int ModifyOutgoing(BattleUnit attacker, BattleUnit target, int damage)
        {
            if (damage <= 0 || attacker.ItemSpecs.Count == 0)
            {
                return damage;
            }

            float percent = 0f;
            int flat = 0;
            bool execute = false;

            foreach (ItemSpec spec in attacker.ItemSpecs)
            {
                if (!spec.Active)
                {
                    continue;
                }

                switch (spec.Kind)
                {
                    case ItemEffectKind.AllDamage:
                        percent += spec.Percent;
                        break;

                    case ItemEffectKind.BonusVsTanks:
                        if (target.Role == HeroRole.Tank)
                        {
                            percent += spec.Percent;
                        }

                        break;

                    case ItemEffectKind.BonusVsTargetFaction:
                        if (target.Faction == spec.TargetFaction)
                        {
                            percent += spec.Percent;
                        }

                        break;

                    case ItemEffectKind.ChanceBonusHit:
                        if (_random.NextDouble() < spec.Chance)
                        {
                            flat += spec.Flat;
                        }

                        break;

                    case ItemEffectKind.PeriodicBonusHit:
                        if (spec.Charge >= spec.Interval)
                        {
                            spec.Charge = 0f;
                            flat += spec.Flat;
                        }

                        break;

                    case ItemEffectKind.KillStackDamage:
                        flat += Math.Min(spec.Stacks * spec.Flat, spec.Max);
                        break;

                    case ItemEffectKind.ExecuteEveryNth:
                        spec.Stacks++;
                        if (spec.Max > 0 && spec.Stacks % spec.Max == 0 && target.Kind == BattleUnitKind.Hero && target.CurrentHp < target.MaxHp * spec.Threshold)
                        {
                            execute = true;
                        }

                        break;
                }
            }

            int extra = (int)Math.Round(damage * percent, MidpointRounding.AwayFromZero) + flat;
            extra = EffectLimits.ClampFlat(attacker.BaseAttack, extra);
            damage += extra;

            if (execute)
            {
                damage = Math.Max(damage, target.CurrentHp);
            }

            return damage;
        }

        /// <summary>Защита цели предметами: блок, уклонение, снижение урона, Титан. 0 — удар не прошёл.</summary>
        public int ModifyIncoming(BattleUnit target, int damage)
        {
            if (damage <= 0 || target.ItemSpecs.Count == 0)
            {
                return damage;
            }

            foreach (ItemSpec spec in target.ItemSpecs)
            {
                if (!spec.Active)
                {
                    continue;
                }

                switch (spec.Kind)
                {
                    case ItemEffectKind.BlockChance:
                    case ItemEffectKind.DodgeChance:
                        if (_random.NextDouble() < spec.Chance)
                        {
                            return 0;
                        }

                        break;

                    case ItemEffectKind.FirstHitsReduction:
                        if (spec.Stacks < spec.Max)
                        {
                            spec.Stacks++;
                            int reduced = (int)Math.Round(damage * (1f - spec.Percent), MidpointRounding.AwayFromZero);
                            damage = Math.Max(DamageRules.MinDamage, reduced);
                        }

                        break;

                    case ItemEffectKind.FlatHitReduction:
                        damage = Math.Max(DamageRules.MinDamage, damage - spec.Flat);
                        break;

                    case ItemEffectKind.DamageCap:
                        int cap = Math.Max(DamageRules.MinDamage, Share(target.MaxHp, spec.Percent));
                        if (damage > cap)
                        {
                            damage = cap;
                        }

                        break;
                }
            }

            return damage;
        }

        /// <summary>Эффекты атакующего, которые срабатывают при попадании: кровотечение, снижение брони.</summary>
        public void OnHitLanded(BattleUnit attacker, BattleUnit target)
        {
            foreach (ItemSpec spec in attacker.ItemSpecs)
            {
                if (!spec.Active)
                {
                    continue;
                }

                switch (spec.Kind)
                {
                    case ItemEffectKind.BleedChance:
                        if (_random.NextDouble() < spec.Chance)
                        {
                            target.Effects.ApplyBleed(spec.Flat, spec.Duration, attacker);
                        }

                        break;

                    case ItemEffectKind.ArmorBreakChance:
                        if (_random.NextDouble() < spec.Chance)
                        {
                            target.Effects.ApplyArmorShred(spec.Flat, 1, spec.Duration);
                        }

                        break;
                }
            }
        }

        /// <summary>Убийство: стаки Runic Trinket и сокращение перезарядки пассива (Shadow Reaper Cloak).</summary>
        public void OnKill(BattleUnit killer)
        {
            if (killer == null || killer.Kind != BattleUnitKind.Hero)
            {
                return;
            }

            foreach (ItemSpec spec in killer.ItemSpecs)
            {
                if (!spec.Active)
                {
                    continue;
                }

                switch (spec.Kind)
                {
                    case ItemEffectKind.KillStackDamage:
                    {
                        int cap = spec.Flat > 0 ? spec.Max / spec.Flat : 0;
                        spec.Stacks = Math.Min(spec.Stacks + 1, cap);
                        break;
                    }

                    case ItemEffectKind.KillCooldownReduce:
                        killer.Effects.PassiveCharge += spec.Flat;
                        break;
                }
            }
        }

        /// <summary>
        /// Смерть владельца: Aegis of Immortality оставляет его с 1 ЗДР на заданное время (раз в бой).
        /// Возвращает true, если смерть отменена.
        /// </summary>
        public bool TryCheatDeath(BattleUnit unit)
        {
            foreach (ItemSpec spec in unit.ItemSpecs)
            {
                if (spec.Active && spec.Kind == ItemEffectKind.CheatDeath && !spec.Used)
                {
                    spec.Used = true;
                    unit.Effects.ApplyHpFloor(spec.Duration);
                    unit.SetHp(1);
                    return true;
                }
            }

            return false;
        }

        private void ApplyCrownStart(BattleUnit owner, ItemSpec spec, IReadOnlyList<BattleUnit> units)
        {
            owner.ApplyBonus(0, 0, -Share(owner.MaxHp, spec.Penalty));
            for (int i = 0; i < units.Count; i++)
            {
                BattleUnit ally = units[i];
                if (ally != owner && ally.Side == owner.Side && ally.Kind == BattleUnitKind.Hero && ally.Role == HeroRole.Carry)
                {
                    ally.ApplyBonus(0, 0, Share(ally.MaxHp, spec.Percent2));
                }
            }
        }

        private static void ApplyCrownAura(BattleUnit owner, ItemSpec spec, IReadOnlyList<BattleUnit> units)
        {
            for (int i = 0; i < units.Count; i++)
            {
                BattleUnit ally = units[i];
                if (ally != owner && ally.Side == owner.Side && ally.Kind == BattleUnitKind.Hero && ally.IsAlive && ally.Role == HeroRole.Carry)
                {
                    if (spec.Percent > ally.Effects.AuraCarryDamageFraction)
                    {
                        ally.Effects.AuraCarryDamageFraction = spec.Percent;
                    }
                }
            }
        }

        private static void ApplyRegen(BattleUnit unit, float rate, float deltaTime)
        {
            if (rate <= 0f || unit.CurrentHp >= unit.MaxHp)
            {
                return;
            }

            float accumulated = unit.Effects.RegenRemainder + unit.MaxHp * rate * deltaTime;
            int whole = (int)accumulated;
            unit.Effects.RegenRemainder = accumulated - whole;
            if (whole > 0)
            {
                unit.SetHp(unit.CurrentHp + whole);
            }
        }

        private static bool Advance(ItemSpec spec, float deltaTime)
        {
            if (spec.Interval <= 0f)
            {
                return false;
            }

            spec.Charge += deltaTime;
            if (spec.Charge >= spec.Interval)
            {
                spec.Charge -= spec.Interval;
                return true;
            }

            return false;
        }

        private void FillEnemies(BattleUnit source)
        {
            _pool.Clear();
            IReadOnlyList<BattleUnit> units = _registry.All;
            for (int i = 0; i < units.Count; i++)
            {
                BattleUnit unit = units[i];
                bool targetable = unit.Kind == BattleUnitKind.Hero || unit.Kind == BattleUnitKind.Creep;
                if (unit.Side != source.Side && unit.IsAlive && !unit.IsUntargetable && targetable)
                {
                    _pool.Add(unit);
                }
            }
        }

        private static int Share(int maxHp, float percent)
        {
            return (int)Math.Floor(maxHp * percent + 1e-4f);
        }
    }
}
