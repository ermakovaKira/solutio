using System;
using Solutio.Equipment;
using Solutio.Heroes;
using UnityEngine;

namespace Solutio.Battle
{
    /// <summary>Тип боевой единицы на поле: герой или постройка.</summary>
    public enum BattleUnitKind
    {
        Hero = 0,
        Tower = 1,
        Base = 2,
        Creep = 3
    }

    /// <summary>
    /// День 16. Боевые параметры по ролям и постройкам (дальность, скорость, габариты).
    /// Одинаковы для обеих сторон: сложность ИИ на них не влияет.
    /// </summary>
    public static class BattleUnitStats
    {
        public const float HeroBodyRadius = 0.18f;
        public const float TowerBodyRadius = 0.32f;
        public const float BaseBodyRadius = 0.6f;

        public const int TowerHp = 1500;
        public const int TowerAttack = 90;
        public const int TowerArmor = 8;
        public const int BaseHp = 3500;
        public const int TowerHpTier1 = 1800;
        public const int TowerHpTier2 = 2200;
        public const int BaseAttack = 120;
        public const int BaseArmor = 12;

        /// <summary>Интервал между атаками башни, секунд (День 17).</summary>
        public const float TowerAttackInterval = 1.5f;

        /// <summary>Интервал между атаками базы, секунд (День 17).</summary>
        public const float BaseAttackInterval = 2f;

        /// <summary>Интервал между атаками героя по роли, секунд (День 17).</summary>
        public static float GetAttackInterval(HeroRole role)
        {
            switch (role)
            {
                case HeroRole.Tank:
                    return 1.2f;
                case HeroRole.Carry:
                    return 0.8f;
                case HeroRole.Support:
                    return 1f;
                default:
                    throw new ArgumentOutOfRangeException(nameof(role), role, "Неизвестная роль героя.");
            }
        }

        /// <summary>Дальность атаки героя от края его тела до края тела цели, мировых единиц.</summary>
        public static float GetAttackRange(HeroRole role)
        {
            switch (role)
            {
                case HeroRole.Tank:
                    return 0.45f;
                case HeroRole.Carry:
                    return 1.5f;
                case HeroRole.Support:
                    return 1.1f;
                default:
                    throw new ArgumentOutOfRangeException(nameof(role), role, "Неизвестная роль героя.");
            }
        }

        /// <summary>Базовая скорость движения героя, мировых единиц в секунду.</summary>
        public static float GetMoveSpeed(HeroRole role)
        {
            switch (role)
            {
                case HeroRole.Tank:
                    return 0.55f;
                case HeroRole.Carry:
                    return 0.65f;
                case HeroRole.Support:
                    return 0.6f;
                default:
                    throw new ArgumentOutOfRangeException(nameof(role), role, "Неизвестная роль героя.");
            }
        }
    }

    /// <summary>
    /// День 16. Модель боевой единицы (чистый C#, без MonoBehaviour): герой или постройка.
    /// Хранит сторону, линию, характеристики, позицию и текущую цель.
    /// Позицию пишет UnitMovement, цель — UnitMovement/TowerAI. Урон и смерть — SimulationEngine (День 17).
    /// </summary>
    public sealed class BattleUnit
    {
        public int Id { get; }
        public string Name { get; }
        public BattleUnitKind Kind { get; }
        public BattleSide Side { get; }
        public LaneId Lane { get; }

        /// <summary>Роль героя (для построек — Tank, не используется).</summary>
        public HeroRole Role { get; }

        /// <summary>id героя из базы (id_hero); 0 для крипов и построек.</summary>
        public int HeroId { get; private set; }

        public int Attack { get; private set; }
        public int Armor { get; private set; }
        public int MaxHp { get; private set; }

        /// <summary>Дальность атаки (для построек — радиус агро), мировых единиц.</summary>
        public float AttackRange { get; }

        /// <summary>Скорость движения, мировых единиц в секунду (у построек 0).</summary>
        public float MoveSpeed { get; }

        /// <summary>Радиус тела: дистанции считаются от края тела цели.</summary>
        public float BodyRadius { get; }

        public int CurrentHp { get; private set; }
        public bool IsAlive => CurrentHp > 0;
        public bool IsStructure => Kind == BattleUnitKind.Tower || Kind == BattleUnitKind.Base;

        /// <summary>Тип крипа (имеет смысл только для Kind = Creep).</summary>
        public CreepType CreepKind { get; }

        /// <summary>Ярус постройки: башня 1 или 2, база 3 (у героев и крипов 0).</summary>
        public int Tier { get; }

        /// <summary>Постройка пока закрыта ярусом: не может быть целью и не получает урон (ставит SimulationEngine).</summary>
        public bool IsUntargetable { get; set; }

        /// <summary>Позиция в мире (у ступней героя / основания постройки).</summary>
        public Vector2 Position { get; set; }

        /// <summary>Текущая цель атаки (null — целей нет).</summary>
        public BattleUnit CurrentTarget { get; set; }

        /// <summary>Боевые эффекты единицы: щит, вампиризм, отражение.</summary>
        public UnitEffects Effects { get; } = new UnitEffects();

        /// <summary>Пассив героя (для крипов и построек — пустой).</summary>
        public PassiveSpec Passive { get; private set; } = new PassiveSpec();

        /// <summary>Эффекты предметов героя (с учётом синергии по фракции). Пусто для крипов и построек.</summary>
        public System.Collections.Generic.List<ItemSpec> ItemSpecs { get; } = new System.Collections.Generic.List<ItemSpec>(4);

        /// <summary>Базовая АТК без предметов (для лимита 25% эффектов).</summary>
        public int BaseAttack { get; private set; }

        /// <summary>Фракция героя (Навь, Нежить, Лес, Стихия, Явь); у крипов и построек пусто.</summary>
        public string Faction { get; private set; } = string.Empty;

        private BattleUnit(
            int id,
            string name,
            BattleUnitKind kind,
            BattleSide side,
            LaneId lane,
            HeroRole role,
            int attack,
            int armor,
            int maxHp,
            float attackRange,
            float moveSpeed,
            float bodyRadius,
            Vector2 position,
            CreepType creepKind,
            int tier)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Имя боевой единицы не может быть пустым.", nameof(name));
            }

            if (maxHp <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxHp), maxHp, "Запас ЗДР должен быть положительным.");
            }

            if (attackRange < 0f || moveSpeed < 0f || bodyRadius < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(attackRange), "Дальность, скорость и радиус тела не могут быть отрицательными.");
            }

            Id = id;
            Name = name;
            Kind = kind;
            Side = side;
            Lane = lane;
            Role = role;
            Attack = attack;
            Armor = armor;
            MaxHp = maxHp;
            CurrentHp = maxHp;
            AttackRange = attackRange;
            MoveSpeed = moveSpeed;
            BodyRadius = bodyRadius;
            Position = position;
            CreepKind = creepKind;
            Tier = tier;
        }

        /// <summary>Создаёт героя по записи из базы и итоговым характеристикам с предметами.</summary>
        public static BattleUnit CreateHero(int id, HeroRecord hero, HeroCombatStats stats, BattleSide side, LaneId lane, System.Collections.Generic.IReadOnlyList<Solutio.Items.ItemRecord> items = null)
        {
            if (hero == null)
            {
                throw new ArgumentNullException(nameof(hero));
            }

            BattleUnit unit = new BattleUnit(
                id,
                hero.Name,
                BattleUnitKind.Hero,
                side,
                lane,
                hero.Role,
                stats.Attack,
                stats.Armor,
                Math.Max(1, stats.Hp),
                BattleUnitStats.GetAttackRange(hero.Role),
                BattleUnitStats.GetMoveSpeed(hero.Role),
                BattleUnitStats.HeroBodyRadius,
                Vector2.zero,
                CreepType.Melee,
                0);
            unit.HeroId = hero.Id;
            unit.Passive = EffectCatalog.GetHeroPassive(hero.Name);
            unit.Faction = EffectCatalog.GetFaction(hero.Name);
            unit.BaseAttack = hero.BaseAttack;
            unit.ItemSpecs.AddRange(ItemEffectCatalog.Build(items, unit.Faction));
            return unit;
        }

        /// <summary>Создаёт крипа указанного типа с множителем силы (рост по времени боя).</summary>
        public static BattleUnit CreateCreep(int id, BattleSide side, LaneId lane, CreepType type, float scale)
        {
            CreepStats stats = WaveRules.GetScaledStats(type, scale);
            return new BattleUnit(
                id,
                WaveRules.GetName(side, type),
                BattleUnitKind.Creep,
                side,
                lane,
                HeroRole.Tank,
                stats.Attack,
                stats.Armor,
                stats.Hp,
                stats.AttackRange,
                stats.MoveSpeed,
                stats.BodyRadius,
                Vector2.zero,
                type,
                0);
        }

        /// <summary>Создаёт постройку (башню или базу) с радиусом агро.</summary>
        public static BattleUnit CreateStructure(int id, string name, BattleUnitKind kind, BattleSide side, LaneId lane, Vector2 position, float aggroRadius, int tier = 1)
        {
            if (kind != BattleUnitKind.Tower && kind != BattleUnitKind.Base)
            {
                throw new ArgumentException("CreateStructure создаёт только башни и базы.", nameof(kind));
            }

            bool isBase = kind == BattleUnitKind.Base;
            return new BattleUnit(
                id,
                name,
                kind,
                side,
                lane,
                HeroRole.Tank,
                isBase ? BattleUnitStats.BaseAttack : BattleUnitStats.TowerAttack,
                isBase ? BattleUnitStats.BaseArmor : BattleUnitStats.TowerArmor,
                isBase ? BattleUnitStats.BaseHp : (tier >= 2 ? BattleUnitStats.TowerHpTier2 : BattleUnitStats.TowerHpTier1),
                aggroRadius,
                0f,
                isBase ? BattleUnitStats.BaseBodyRadius : BattleUnitStats.TowerBodyRadius,
                position,
                CreepType.Melee,
                isBase ? 3 : (tier < 1 ? 1 : tier));
        }

        /// <summary>Расстояние от точки до края тела единицы (0 — точка внутри тела).</summary>
        public float GetEdgeDistance(Vector2 point)
        {
            float distance = Vector2.Distance(point, Position) - BodyRadius;
            return distance > 0f ? distance : 0f;
        }

        /// <summary>Задаёт текущее ЗДР с ограничением в [0; MaxHp] (урон считает SimulationEngine, День 17).</summary>
        public void SetHp(int hp)
        {
            CurrentHp = hp < 0 ? 0 : (hp > MaxHp ? MaxHp : hp);
            if (CurrentHp == 0)
            {
                CurrentTarget = null;
            }
        }

        /// <summary>
        /// День 19. Покупка предмета: прибавляет бонусы к АТК/БРН/ЗДР. Бонус ЗДР увеличивает и максимум, и текущее значение.
        /// </summary>
        public void ApplyBonus(int attack, int armor, int hp)
        {
            Attack = Math.Max(0, Attack + attack);
            Armor = Math.Max(0, Armor + armor);
            if (hp != 0)
            {
                int newMax = Math.Max(1, MaxHp + hp);
                int delta = newMax - MaxHp;
                MaxHp = newMax;
                if (IsAlive)
                {
                    CurrentHp = Math.Min(MaxHp, Math.Max(1, CurrentHp + delta));
                }
            }
        }

        /// <summary>Возрождение героя: полное ЗДР, цель сброшена (День 17). Позицию задаёт UnitMovement.ResetToStart.</summary>
        public void Revive()
        {
            CurrentHp = MaxHp;
            CurrentTarget = null;
        }

        public override string ToString()
        {
            return $"{Name} ({Side}, {Kind}, {Lane})";
        }
    }
}
