using System.Collections.Generic;

namespace Solutio.Battle
{
    /// <summary>
    /// Каталог героев: фракция и пассив. Танки (17) и керри (17) по MASTERCONTENT_эффекты.md.
    /// Ключ — имя героя из таблицы heroes (hero_name). Поддержка добавляется отдельным шагом.
    /// </summary>
    public static class EffectCatalog
    {
        private static readonly Dictionary<string, string> Factions = new Dictionary<string, string>
        {
            // Танки
            ["Мать Сыра Земля"] = "Стихия", ["Святогор"] = "Стихия", ["Змей Горыныч"] = "Стихия",
            ["Кощей Бессмертный"] = "Нежить", ["Водяной"] = "Стихия", ["Лихо Одноглазое"] = "Нежить",
            ["Леший"] = "Лес", ["Чудо-Юдо"] = "Лес", ["Тугарин Змеевич"] = "Навь",
            ["Идолище Поганое"] = "Нежить", ["Горыня"] = "Стихия", ["Дубыня"] = "Лес",
            ["Усыня"] = "Навь", ["Чур"] = "Явь", ["Болотник"] = "Стихия",
            ["Настасья-поляница"] = "Явь", ["Царь-девица"] = "Явь",
            // Керри
            ["Волкодлак"] = "Лес", ["Вий"] = "Навь", ["Ырка"] = "Навь", ["Кощеева дочь"] = "Нежить",
            ["Полуденница"] = "Стихия", ["Соловей-Разбойник"] = "Лес", ["Упырь"] = "Нежить",
            ["Огненный Змей"] = "Стихия", ["Мара"] = "Навь", ["Лихорадка"] = "Нежить",
            ["Навка"] = "Нежить", ["Ночница"] = "Навь", ["Вила"] = "Лес", ["Стрига"] = "Нежить",
            ["Марья Моревна"] = "Явь", ["Чёрный всадник"] = "Навь", ["Шишига"] = "Лес",
            // Поддержка
            ["Домовой"] = "Явь", ["Сирин"] = "Явь", ["Баба-Яга"] = "Лес", ["Алконост"] = "Явь",
            ["Банник"] = "Стихия", ["Кикимора"] = "Навь", ["Морена"] = "Навь", ["Гамаюн"] = "Явь",
            ["Кот Баюн"] = "Навь", ["Макошь"] = "Явь", ["Мавка"] = "Лес", ["Берегиня"] = "Стихия",
            ["Жар-птица"] = "Явь", ["Василиса Премудрая"] = "Явь", ["Обдериха"] = "Лес",
            ["Жива"] = "Явь", ["Хозяйка Медной горы"] = "Стихия"
        };

        private static readonly Dictionary<string, PassiveSpec> HeroPassives = new Dictionary<string, PassiveSpec>
        {
            // ---- Танки ----
            ["Мать Сыра Земля"] = new PassiveSpec { Kind = PassiveKind.ShieldSelfPeriodic, Percent = 0.08f, Interval = 10f, Duration = 4f },
            ["Святогор"] = new PassiveSpec { Kind = PassiveKind.ArmorPerLostHp, Flat = 2, Max = 8 },
            ["Змей Горыныч"] = new PassiveSpec { Kind = PassiveKind.RetaliateOnHit, Chance = 0.2f, Interval = 6f, Flat = 12 },
            ["Кощей Бессмертный"] = new PassiveSpec { Kind = PassiveKind.SelfReviveOnce, Percent = 0.2f },
            ["Водяной"] = new PassiveSpec { Kind = PassiveKind.SlowAttackerOnHit, Percent = 0.15f, Duration = 3f },
            ["Лихо Одноглазое"] = new PassiveSpec { Kind = PassiveKind.ReflectPercent, Percent = 0.10f },
            ["Леший"] = new PassiveSpec { Kind = PassiveKind.RegenWhenUnhurt, Percent = 0.01f, Duration = 5f },
            ["Чудо-Юдо"] = new PassiveSpec { Kind = PassiveKind.FlatDamageReduction, Flat = 5 },
            ["Тугарин Змеевич"] = new PassiveSpec { Kind = PassiveKind.LifestealPercent, Percent = 0.10f },
            ["Идолище Поганое"] = new PassiveSpec { Kind = PassiveKind.SlowAttackerOnHit, Percent = 0.10f, Duration = 4f },
            ["Горыня"] = new PassiveSpec { Kind = PassiveKind.StunRandomEnemy, Interval = 12f, Duration = 1.5f },
            ["Дубыня"] = new PassiveSpec { Kind = PassiveKind.ReduceWhileHealthy, Percent = 0.10f, Threshold = 0.7f },
            ["Усыня"] = new PassiveSpec { Kind = PassiveKind.DodgeEvery, Interval = 14f },
            ["Чур"] = new PassiveSpec { Kind = PassiveKind.AuraArmorAllies, Flat = 3 },
            ["Болотник"] = new PassiveSpec { Kind = PassiveKind.ReflectFlat, Flat = 11 },
            ["Настасья-поляница"] = new PassiveSpec { Kind = PassiveKind.ShieldRandomAlly, Percent = 0.06f, Interval = 20f, Duration = 4f },
            ["Царь-девица"] = new PassiveSpec { Kind = PassiveKind.TankMaxHpAura, Percent = 0.05f },

            // ---- Керри ----
            ["Волкодлак"] = new PassiveSpec { Kind = PassiveKind.BonusEveryNthHit, Flat = 5, Percent = 0.5f },
            ["Вий"] = new PassiveSpec { Kind = PassiveKind.BonusFirstHitPeriodic, Interval = 12f, Percent = 0.3f },
            ["Ырка"] = new PassiveSpec { Kind = PassiveKind.HealOnKill, Percent = 0.05f },
            ["Кощеева дочь"] = new PassiveSpec { Kind = PassiveKind.SlowOnHitChance, Chance = 0.25f, Percent = 0.2f, Duration = 2f },
            ["Полуденница"] = new PassiveSpec { Kind = PassiveKind.AoeEnemiesPeriodic, Interval = 15f, Flat = 23 },
            ["Соловей-Разбойник"] = new PassiveSpec { Kind = PassiveKind.BonusStrikeNthHit, Flat = 3, Percent = 0.5f },
            ["Упырь"] = new PassiveSpec { Kind = PassiveKind.LifestealPercent, Percent = 0.15f },
            ["Огненный Змей"] = new PassiveSpec { Kind = PassiveKind.BurnOnHit, Flat = 4, Duration = 3f },
            ["Мара"] = new PassiveSpec { Kind = PassiveKind.ArmorScaledDamage, Percent = 0.01f, Max = 20 },
            ["Лихорадка"] = new PassiveSpec { Kind = PassiveKind.RegenReduceOnHit, Percent = 0.5f, Duration = 5f },
            ["Навка"] = new PassiveSpec { Kind = PassiveKind.BonusVsLowHp, Threshold = 0.5f, Percent = 0.15f },
            ["Ночница"] = new PassiveSpec { Kind = PassiveKind.HasteOnKill, Percent = 0.10f, Duration = 6f },
            ["Вила"] = new PassiveSpec { Kind = PassiveKind.StaticDamageSpeedTrade, Percent = 0.30f, Secondary = 0.20f },
            ["Стрига"] = new PassiveSpec { Kind = PassiveKind.BleedOnHitChance, Chance = 0.10f, Flat = 2, Duration = 5f },
            ["Марья Моревна"] = new PassiveSpec { Kind = PassiveKind.BonusVsFactions, Flat = 10 },
            ["Чёрный всадник"] = new PassiveSpec { Kind = PassiveKind.TimedDamageBonus, Percent = 0.25f, Duration = 20f },
            ["Шишига"] = new PassiveSpec { Kind = PassiveKind.ArmorShredOnHit, Flat = 3, Duration = 4f },

            // ---- Поддержка ----
            ["Домовой"] = new PassiveSpec { Kind = PassiveKind.AuraMaxHpAtStart, Percent = 0.05f },
            ["Сирин"] = new PassiveSpec { Kind = PassiveKind.AuraAttackSpeedAllies, Interval = 12f, Percent = 0.10f, Duration = 4f },
            ["Баба-Яга"] = new PassiveSpec { Kind = PassiveKind.HealRandomAllyPeriodic, Interval = 6f, Percent = 0.04f },
            ["Алконост"] = new PassiveSpec { Kind = PassiveKind.HealOnAllyDeath, Percent = 0.02f },
            ["Банник"] = new PassiveSpec { Kind = PassiveKind.ReduceFirstHitOnCarry, Interval = 15f, Percent = 0.5f },
            ["Кикимора"] = new PassiveSpec { Kind = PassiveKind.ReduceEnemyDamageTop, Interval = 10f, Percent = 0.15f, Duration = 5f },
            ["Морена"] = new PassiveSpec { Kind = PassiveKind.AuraSlowEnemiesAttack, Percent = 0.05f },
            ["Гамаюн"] = new PassiveSpec { Kind = PassiveKind.AuraDamageAllies, Percent = 0.05f },
            ["Кот Баюн"] = new PassiveSpec { Kind = PassiveKind.StunRandomEnemyChance, Interval = 15f, Duration = 2f },
            ["Макошь"] = new PassiveSpec { Kind = PassiveKind.ShieldOnAllyDeath, Percent = 0.10f, Duration = 6f },
            ["Мавка"] = new PassiveSpec { Kind = PassiveKind.AuraRegenAllies, Percent = 0.005f },
            ["Берегиня"] = new PassiveSpec { Kind = PassiveKind.ShieldFirstWoundedAlly, Interval = 25f, Percent = 0.12f, Duration = 6f },
            ["Жар-птица"] = new PassiveSpec { Kind = PassiveKind.AuraDamageCarries, Percent = 0.08f },
            ["Василиса Премудрая"] = new PassiveSpec { Kind = PassiveKind.AuraFlatDamageAllies, Flat = 2 },
            ["Обдериха"] = new PassiveSpec { Kind = PassiveKind.AuraSlowEnemiesMove, Percent = 0.05f },
            ["Жива"] = new PassiveSpec { Kind = PassiveKind.HealLowestAllyPeriodic, Interval = 8f, Percent = 0.05f },
            ["Хозяйка Медной горы"] = new PassiveSpec { Kind = PassiveKind.AuraMaxHpTanks, Percent = 0.03f }
        };

        /// <summary>Пассив героя по имени. Неизвестное имя — пустой пассив (только статы).</summary>
        public static PassiveSpec GetHeroPassive(string heroName)
        {
            if (heroName != null && HeroPassives.TryGetValue(heroName, out PassiveSpec spec))
            {
                return spec;
            }

            return new PassiveSpec();
        }

        /// <summary>Фракция героя по имени. Неизвестное имя — пустая строка.</summary>
        public static string GetFaction(string heroName)
        {
            if (heroName != null && Factions.TryGetValue(heroName, out string faction))
            {
                return faction;
            }

            return string.Empty;
        }
    }
}
