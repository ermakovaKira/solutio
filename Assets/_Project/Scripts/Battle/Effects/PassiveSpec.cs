namespace Solutio.Battle
{
    /// <summary>Тип пассива героя. У каждого героя ровно один пассив (мастер-контент, раздел 0).</summary>
    public enum PassiveKind
    {
        None = 0,

        // Танки (1–17)
        ShieldSelfPeriodic = 1,
        ArmorPerLostHp = 2,
        RetaliateOnHit = 3,
        SelfReviveOnce = 4,
        SlowAttackerOnHit = 5,
        ReflectPercent = 6,
        RegenWhenUnhurt = 7,
        FlatDamageReduction = 8,
        ReduceWhileHealthy = 9,
        DodgeEvery = 10,
        StunRandomEnemy = 11,
        AuraArmorAllies = 12,
        ReflectFlat = 13,
        ShieldRandomAlly = 14,
        TankMaxHpAura = 15,
        LifestealPercent = 16,

        // Керри (1–17)
        BonusEveryNthHit = 20,
        BonusFirstHitPeriodic = 21,
        HealOnKill = 22,
        SlowOnHitChance = 23,
        AoeEnemiesPeriodic = 24,
        BonusStrikeNthHit = 25,
        BurnOnHit = 26,
        BleedOnHitChance = 27,
        ArmorScaledDamage = 28,
        RegenReduceOnHit = 29,
        BonusVsLowHp = 30,
        HasteOnKill = 31,
        StaticDamageSpeedTrade = 32,
        BonusVsFactions = 33,
        TimedDamageBonus = 34,
        ArmorShredOnHit = 35,

        // Поддержка (1–17)
        AuraMaxHpAtStart = 40,
        AuraAttackSpeedAllies = 41,
        HealRandomAllyPeriodic = 42,
        HealOnAllyDeath = 43,
        ReduceFirstHitOnCarry = 44,
        ReduceEnemyDamageTop = 45,
        AuraSlowEnemiesAttack = 46,
        AuraDamageAllies = 47,
        StunRandomEnemyChance = 48,
        ShieldOnAllyDeath = 49,
        AuraRegenAllies = 50,
        AuraDamageCarries = 51,
        AuraFlatDamageAllies = 52,
        HealLowestAllyPeriodic = 53,
        AuraSlowEnemiesMove = 54,
        AuraMaxHpTanks = 55,
        ShieldFirstWoundedAlly = 56
    }

    /// <summary>Параметры пассива. Смысл полей зависит от Kind; неиспользуемые поля остаются нулевыми.</summary>
    public sealed class PassiveSpec
    {
        /// <summary>Тип пассива.</summary>
        public PassiveKind Kind { get; set; } = PassiveKind.None;

        /// <summary>Доля (0..1): процент щита, вампиризма, отражения, бонуса урона, замедления.</summary>
        public float Percent { get; set; }

        /// <summary>Плоское значение: урон, броня, снижение урона; для N-го удара — номер удара.</summary>
        public int Flat { get; set; }

        /// <summary>Потолок (максимум брони, шагов бонуса).</summary>
        public int Max { get; set; }

        /// <summary>Перезарядка, секунд.</summary>
        public float Interval { get; set; }

        /// <summary>Длительность (щит, замедление, оглушение, эффект на цели), секунд.</summary>
        public float Duration { get; set; }

        /// <summary>Шанс срабатывания (0..1).</summary>
        public float Chance { get; set; }

        /// <summary>Порог доли ЗДР (0..1).</summary>
        public float Threshold { get; set; }

        /// <summary>Вторичная доля (Вила: снижение скорости атаки).</summary>
        public float Secondary { get; set; }
    }
}
