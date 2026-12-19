using System;
using System.Collections.Generic;
using Solutio.Items;

namespace Solutio.Battle
{
    /// <summary>Тип эффекта предмета. Один предмет — один эффект (мастер-контент, раздел 0).</summary>
    public enum ItemEffectKind
    {
        None = 0,
        ArmorFirstSeconds = 1,
        FlatHitReduction = 2,
        Regen = 3,
        ChanceBonusHit = 4,
        AttackSpeed = 5,
        BleedChance = 6,
        PeriodicBonusHit = 7,
        ArmorPerMinute = 8,
        KillStackDamage = 9,
        ArmorBelowHp = 10,
        BonusVsTanks = 11,
        BlockChance = 12,
        ArmorAboveHp = 13,
        BonusVsTargetFaction = 14,
        FirstHitsReduction = 15,
        ArmorBreakChance = 16,
        StartShield = 17,
        DodgeChance = 18,
        Lifesteal = 19,
        DamageCap = 20,
        PeriodicSlowEnemies = 21,
        PeriodicHealSupports = 22,
        KillCooldownReduce = 23,
        CrownAura = 24,
        HeartOfLife = 25,
        ExecuteEveryNth = 26,
        CheatDeath = 27,
        PassiveRate = 28,
        AllDamage = 29
    }

    /// <summary>
    /// Боевая копия эффекта предмета у конкретного героя. Active = false, если синергия по фракции не совпала.
    /// Поля Charge, Stacks, Used — изменяемое состояние боя.
    /// </summary>
    public sealed class ItemSpec
    {
        public ItemSpec(ItemEffectKind kind)
        {
            Kind = kind;
        }

        public ItemEffectKind Kind { get; }

        /// <summary>Требуемая фракция владельца (синергия). Пусто — эффект без условия.</summary>
        public string Gate { get; set; } = string.Empty;

        /// <summary>Эффект действует: синергия выполнена или условия нет.</summary>
        public bool Active { get; set; } = true;

        public float Percent { get; set; }
        public float Percent2 { get; set; }
        public float Penalty { get; set; }
        public int Flat { get; set; }
        public int Max { get; set; }
        public float Interval { get; set; }
        public float Duration { get; set; }
        public float Chance { get; set; }
        public float Threshold { get; set; }
        public string TargetFaction { get; set; } = string.Empty;

        /// <summary>Накопленная готовность (периодические эффекты), секунд.</summary>
        public float Charge { get; set; }

        /// <summary>Счётчик: стаки, номер удара, уже полученные удары.</summary>
        public int Stacks { get; set; }

        /// <summary>Одноразовый эффект уже сработал в этом бою.</summary>
        public bool Used { get; set; }
    }

    /// <summary>
    /// Каталог предметов (30) по имени из таблицы items. Синергия: эффект активен, если фракция героя совпадает с тегом.
    /// Для Bloodforged Halberd и Shadow Reaper Cloak базовый эффект всегда активен, синергия добавляет бонус.
    /// </summary>
    public static class ItemEffectCatalog
    {
        public static List<ItemSpec> Build(IReadOnlyList<ItemRecord> items, string ownerFaction)
        {
            List<ItemSpec> result = new List<ItemSpec>();
            if (items == null)
            {
                return result;
            }

            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] == null)
                {
                    continue;
                }

                ItemSpec spec = Create(items[i].Name, ownerFaction);
                if (spec != null)
                {
                    result.Add(spec);
                }
            }

            return result;
        }

        public static ItemSpec Create(string name, string ownerFaction)
        {
            switch (name)
            {
                // Бесплатные
                case "Starter Buckler": return new ItemSpec(ItemEffectKind.ArmorFirstSeconds) { Flat = 2, Duration = 10f };
                case "Iron Plating": return new ItemSpec(ItemEffectKind.FlatHitReduction) { Flat = 1 };
                case "Vitality Band": return new ItemSpec(ItemEffectKind.Regen) { Percent = 0.005f };
                case "Rusty Neon Dirk": return new ItemSpec(ItemEffectKind.ChanceBonusHit) { Chance = 0.05f, Flat = 10 };
                case "Scout Recurve": return new ItemSpec(ItemEffectKind.AttackSpeed) { Percent = 0.05f };
                case "Serrated Blade": return new ItemSpec(ItemEffectKind.BleedChance) { Chance = 0.08f, Flat = 2, Duration = 3f };
                case "Apprentice Spark": return new ItemSpec(ItemEffectKind.PeriodicBonusHit) { Interval = 8f, Flat = 15 };
                case "Warden Cloak": return new ItemSpec(ItemEffectKind.ArmorPerMinute) { Flat = 1, Max = 5 };
                case "Runic Trinket": return new ItemSpec(ItemEffectKind.KillStackDamage) { Flat = 3, Max = 15 };
                case "Pendant of Resolve": return new ItemSpec(ItemEffectKind.ArmorBelowHp) { Threshold = 0.3f, Flat = 8 };

                // Магазин: Common
                case "Neon Dagger": return new ItemSpec(ItemEffectKind.BonusVsTanks) { Percent = 0.05f };
                case "Reinforced Targe": return new ItemSpec(ItemEffectKind.BlockChance) { Chance = 0.08f };
                case "Plated Vest": return new ItemSpec(ItemEffectKind.ArmorAboveHp) { Threshold = 0.7f, Flat = 3 };
                case "Glow Ring": return Gated(new ItemSpec(ItemEffectKind.Regen) { Percent = 0.01f }, "Явь", ownerFaction);
                case "Ember Catalyst": return Gated(new ItemSpec(ItemEffectKind.AllDamage) { Percent = 0.10f }, "Стихия", ownerFaction);

                // Магазин: Rare
                case "Abyssal Edge": return Gated(new ItemSpec(ItemEffectKind.BonusVsTargetFaction) { Percent = 0.12f, TargetFaction = "Явь" }, "Явь", ownerFaction);
                case "Cyber Aegis": return new ItemSpec(ItemEffectKind.FirstHitsReduction) { Percent = 0.2f, Max = 3 };
                case "Voidshard Bow": return Gated(new ItemSpec(ItemEffectKind.ArmorBreakChance) { Chance = 0.10f, Flat = 5, Duration = 3f }, "Навь", ownerFaction);
                case "Bulwark of Dawn": return Gated(new ItemSpec(ItemEffectKind.StartShield) { Percent = 0.05f, Duration = 8f }, "Явь", ownerFaction);
                case "Phantom Garb": return Gated(new ItemSpec(ItemEffectKind.DodgeChance) { Chance = 0.06f }, "Навь", ownerFaction);

                // Магазин: Epic
                case "Bloodforged Halberd":
                {
                    float bonus = ownerFaction == "Нежить" ? 0.05f : 0f;
                    return new ItemSpec(ItemEffectKind.Lifesteal) { Percent = 0.08f + bonus };
                }
                case "Titan Carapace": return new ItemSpec(ItemEffectKind.DamageCap) { Percent = 0.2f, Flat = 5 };
                case "Eclipse Scepter": return Gated(new ItemSpec(ItemEffectKind.PeriodicSlowEnemies) { Interval = 12f, Percent = 0.10f, Duration = 2f }, "Навь", ownerFaction);
                case "Sanctuary Bastion": return Gated(new ItemSpec(ItemEffectKind.PeriodicHealSupports) { Interval = 5f, Percent = 0.03f }, "Явь", ownerFaction);
                case "Shadow Reaper Cloak":
                {
                    int bonus = ownerFaction == "Навь" ? 1 : 0;
                    return new ItemSpec(ItemEffectKind.KillCooldownReduce) { Flat = 2 + bonus };
                }

                // Магазин: Legendary
                case "Crown of the Void Sovereign":
                    return Gated(new ItemSpec(ItemEffectKind.CrownAura) { Percent = 0.15f, Percent2 = 0.05f, Penalty = 0.10f }, "Навь", ownerFaction);
                case "Heart of the Neon Leviathan":
                    return Gated(new ItemSpec(ItemEffectKind.HeartOfLife) { Percent = 0.10f, Threshold = 0.20f, Percent2 = 0.25f }, "Стихия", ownerFaction);
                case "Doomcaller Greatscythe":
                    return Gated(new ItemSpec(ItemEffectKind.ExecuteEveryNth) { Max = 4, Threshold = 0.20f }, "Нежить", ownerFaction);
                case "Aegis of Immortality":
                    return Gated(new ItemSpec(ItemEffectKind.CheatDeath) { Duration = 4f }, "Явь", ownerFaction);
                case "Oblivion Matrix":
                    return Gated(new ItemSpec(ItemEffectKind.PassiveRate) { Percent = 0.15f }, "Навь", ownerFaction);
            }

            return null;
        }

        private static ItemSpec Gated(ItemSpec spec, string tag, string ownerFaction)
        {
            spec.Gate = tag;
            spec.Active = ownerFaction == tag;
            return spec;
        }
    }
}
