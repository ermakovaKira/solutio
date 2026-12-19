using NUnit.Framework;
using Solutio.Battle;
using Solutio.Equipment;
using Solutio.Heroes;
using UnityEngine;

namespace Solutio.Tests
{
    public sealed class EffectsTests
    {
        private static BattleUnit Hero(UnitRegistry registry, BattleSide side, int attack, int hp)
        {
            HeroRecord record = new HeroRecord(1, "Тест" + registry.NextId(), HeroRole.Carry, attack, 0, hp);
            HeroCombatStats stats = new HeroCombatStats(attack, 0, hp, 0, 0, 0);
            return BattleUnit.CreateHero(registry.NextId(), record, stats, side, LaneId.Mid);
        }

        [Test]
        public void ClampFlat_CapsAtQuarterOfBase()
        {
            Assert.AreEqual(25, EffectLimits.ClampFlat(100, 40));
            Assert.AreEqual(10, EffectLimits.ClampFlat(100, 10));
            Assert.AreEqual(0, EffectLimits.ClampFlat(100, -5));
            Assert.AreEqual(0, EffectLimits.ClampFlat(0, 10));
        }

        [Test]
        public void ClampCooldown_NotShorterThanThreeSeconds()
        {
            Assert.AreEqual(3f, EffectLimits.ClampCooldown(1f));
            Assert.AreEqual(12f, EffectLimits.ClampCooldown(12f));
        }

        [Test]
        public void ClampStacks_StaysWithinThree()
        {
            Assert.AreEqual(0, EffectLimits.ClampStacks(-2));
            Assert.AreEqual(3, EffectLimits.ClampStacks(7));
            Assert.AreEqual(2, EffectLimits.ClampStacks(2));
        }

        [Test]
        public void ClampPercent_CapsAtMaximum()
        {
            Assert.AreEqual(EffectLimits.MaxPercentOfDamage, EffectLimits.ClampPercent(0.9f));
            Assert.AreEqual(0f, EffectLimits.ClampPercent(-0.1f));
        }

        [Test]
        public void Shield_IsCappedAtQuarterOfMaxHp()
        {
            UnitEffects effects = new UnitEffects();
            effects.GrantShield(500, 4f, 800);

            Assert.AreEqual(200, effects.Shield);
        }

        [Test]
        public void Shield_DoesNotStackWithExisting_KeepsLarger()
        {
            UnitEffects effects = new UnitEffects();
            effects.GrantShield(100, 4f, 1000);
            effects.GrantShield(60, 4f, 1000);

            Assert.AreEqual(100, effects.Shield);

            effects.GrantShield(150, 4f, 1000);
            Assert.AreEqual(150, effects.Shield);
        }

        [Test]
        public void Shield_AbsorbsDamageAndPassesRest()
        {
            UnitEffects effects = new UnitEffects();
            effects.GrantShield(50, 4f, 1000);

            Assert.AreEqual(0, effects.Absorb(30));
            Assert.AreEqual(20, effects.Shield);
            Assert.AreEqual(10, effects.Absorb(30));
            Assert.AreEqual(0, effects.Shield);
        }

        [Test]
        public void Shield_ExpiresAfterDuration()
        {
            UnitEffects effects = new UnitEffects();
            effects.GrantShield(50, 4f, 1000);

            effects.Tick(3.5f);
            Assert.AreEqual(50, effects.Shield);

            effects.Tick(1f);
            Assert.AreEqual(0, effects.Shield);
        }

        [Test]
        public void Lifesteal_AndReflect_AreCapped()
        {
            UnitEffects effects = new UnitEffects();
            effects.SetLifesteal(0.9f);
            effects.SetReflect(0.9f);

            Assert.AreEqual(EffectLimits.MaxPercentOfDamage, effects.LifestealFraction);
            Assert.AreEqual(EffectLimits.MaxPercentOfDamage, effects.ReflectFraction);
        }

        [Test]
        public void ApplyDamage_ShieldAbsorbsBeforeHp()
        {
            UnitRegistry registry = new UnitRegistry();
            BattleUnit attacker = Hero(registry, BattleSide.Ai, 50, 500);
            BattleUnit target = Hero(registry, BattleSide.User, 0, 500);
            registry.Add(attacker);
            registry.Add(target);
            SimulationEngine engine = new SimulationEngine(registry);
            target.Effects.GrantShield(100, 4f, target.MaxHp);

            engine.ApplyDamage(attacker, target, 80);

            Assert.AreEqual(500, target.CurrentHp);
            Assert.AreEqual(20, target.Effects.Shield);
        }

        [Test]
        public void Tick_Lifesteal_HealsAttackerAndCapsAtMaxHp()
        {
            UnitRegistry registry = new UnitRegistry();
            BattleUnit attacker = Hero(registry, BattleSide.User, 100, 1000);
            BattleUnit target = Hero(registry, BattleSide.Ai, 0, 1000);
            registry.Add(attacker);
            registry.Add(target);
            attacker.Effects.SetLifesteal(0.1f);
            attacker.SetHp(500);
            attacker.CurrentTarget = target;
            SimulationEngine engine = new SimulationEngine(registry);

            engine.Tick(0.01f);

            Assert.AreEqual(900, target.CurrentHp);
            Assert.AreEqual(510, attacker.CurrentHp);
        }

        [Test]
        public void Tick_Reflect_ReturnsShareToAttacker()
        {
            UnitRegistry registry = new UnitRegistry();
            BattleUnit attacker = Hero(registry, BattleSide.User, 100, 1000);
            BattleUnit target = Hero(registry, BattleSide.Ai, 0, 1000);
            registry.Add(attacker);
            registry.Add(target);
            attacker.CurrentTarget = target;
            target.Effects.SetReflect(0.1f);
            attacker.CurrentTarget = target;
            SimulationEngine engine = new SimulationEngine(registry);

            engine.Tick(0.01f);

            Assert.AreEqual(900, target.CurrentHp);
            Assert.AreEqual(990, attacker.CurrentHp);
        }

        [Test]
        public void Catalog_HasSeventeenTankPassives_AllNonEmpty()
        {
            string[] tanks =
            {
                "Мать Сыра Земля", "Святогор", "Змей Горыныч", "Кощей Бессмертный", "Водяной", "Лихо Одноглазое",
                "Леший", "Чудо-Юдо", "Тугарин Змеевич", "Идолище Поганое", "Горыня", "Дубыня", "Усыня", "Чур",
                "Болотник", "Настасья-поляница", "Царь-девица"
            };
            for (int i = 0; i < tanks.Length; i++)
            {
                Assert.AreNotEqual(PassiveKind.None, EffectCatalog.GetHeroPassive(tanks[i]).Kind, tanks[i]);
            }
        }

        [Test]
        public void Passive_Svyatogor_ArmorGrowsWithLostHpAndCaps()
        {
            UnitRegistry registry = new UnitRegistry();
            HeroRecord record = new HeroRecord(2, "Святогор", HeroRole.Tank, 10, 0, 1000);
            BattleUnit tank = BattleUnit.CreateHero(registry.NextId(), record, new HeroCombatStats(10, 0, 1000, 0, 0, 0), BattleSide.User, LaneId.Mid);
            registry.Add(tank);
            tank.SetHp(500);
            EffectRunner runner = new EffectRunner(registry, new System.Random(1));

            runner.Tick(0.01f);
            Assert.AreEqual(8, tank.Effects.ArmorBonus);

            tank.SetHp(100);
            runner.Tick(0.01f);
            Assert.AreEqual(8, tank.Effects.ArmorBonus);
        }

        [Test]
        public void Passive_Bolotnik_ReflectsFixedDamage()
        {
            UnitRegistry registry = new UnitRegistry();
            BattleUnit bolotnik = BattleUnit.CreateHero(registry.NextId(), new HeroRecord(28, "Болотник", HeroRole.Tank, 45, 10, 960), new HeroCombatStats(45, 10, 960, 0, 0, 0), BattleSide.Ai, LaneId.Mid);
            EffectRunner runner = new EffectRunner(registry, new System.Random(1));

            Assert.AreEqual(11, runner.ReflectDamage(bolotnik, 50));
        }

        [Test]
        public void Passive_Chur_AuraGivesAlliesArmor()
        {
            UnitRegistry registry = new UnitRegistry();
            BattleUnit chur = BattleUnit.CreateHero(registry.NextId(), new HeroRecord(27, "Чур", HeroRole.Tank, 33, 16, 880), new HeroCombatStats(33, 16, 880, 0, 0, 0), BattleSide.User, LaneId.Mid);
            BattleUnit ally = Hero(registry, BattleSide.User, 10, 500);
            registry.Add(chur);
            registry.Add(ally);
            EffectRunner runner = new EffectRunner(registry, new System.Random(1));

            runner.Tick(0.01f);

            Assert.AreEqual(3, ally.Effects.ArmorBonus);
            Assert.AreEqual(0, chur.Effects.ArmorBonus);
        }

        [Test]
        public void Passive_Stun_LocksAttackerUntilTimeout()
        {
            UnitEffects effects = new UnitEffects();
            effects.ApplyStun(1.5f);
            Assert.IsTrue(effects.IsStunned);

            effects.Tick(1.6f);
            Assert.IsFalse(effects.IsStunned);
        }

        [Test]
        public void Passive_Slow_ScalesAttackInterval()
        {
            UnitEffects effects = new UnitEffects();
            effects.ApplySlow(0.15f, 3f);

            Assert.AreEqual(1.15f, effects.AttackIntervalScale, 0.0001f);
            effects.Tick(3.5f);
            Assert.AreEqual(1f, effects.AttackIntervalScale, 0.0001f);
        }

        private static BattleUnit Named(UnitRegistry registry, string name, HeroRole role, BattleSide side, int attack, int armor, int hp)
        {
            HeroRecord record = new HeroRecord(registry.NextId(), name, role, attack, armor, hp);
            return BattleUnit.CreateHero(registry.NextId(), record, new HeroCombatStats(attack, armor, hp, 0, 0, 0), side, LaneId.Mid);
        }

        [Test]
        public void Catalog_HasSeventeenCarryPassives_AndFactions()
        {
            string[] carries =
            {
                "Волкодлак", "Вий", "Ырка", "Кощеева дочь", "Полуденница", "Соловей-Разбойник", "Упырь", "Огненный Змей",
                "Мара", "Лихорадка", "Навка", "Ночница", "Вила", "Стрига", "Марья Моревна", "Чёрный всадник", "Шишига"
            };
            for (int i = 0; i < carries.Length; i++)
            {
                Assert.AreNotEqual(PassiveKind.None, EffectCatalog.GetHeroPassive(carries[i]).Kind, carries[i]);
                Assert.AreNotEqual(string.Empty, EffectCatalog.GetFaction(carries[i]), carries[i]);
            }
        }

        [Test]
        public void Carry_Volkodlak_FifthHitGetsBonusCappedAtQuarterBase()
        {
            UnitRegistry registry = new UnitRegistry();
            BattleUnit carry = Named(registry, "Волкодлак", HeroRole.Carry, BattleSide.User, 88, 2, 420);
            BattleUnit target = Named(registry, "Цель", HeroRole.Tank, BattleSide.Ai, 0, 0, 900);
            registry.Add(carry);
            registry.Add(target);
            EffectRunner runner = new EffectRunner(registry, new System.Random(1));

            int lastFourth = 0;
            int fifth = 0;
            for (int i = 1; i <= 5; i++)
            {
                int result = runner.ModifyOutgoing(carry, target, 100);
                if (i == 4) lastFourth = result;
                if (i == 5) fifth = result;
            }

            Assert.AreEqual(100, lastFourth);
            Assert.AreEqual(100 + 22, fifth);
        }

        [Test]
        public void Carry_Mara_ArmorScaleCapsAtTwentyPercent()
        {
            UnitRegistry registry = new UnitRegistry();
            BattleUnit mara = Named(registry, "Мара", HeroRole.Carry, BattleSide.User, 90, 2, 410);
            BattleUnit target = Named(registry, "Цель", HeroRole.Tank, BattleSide.Ai, 0, 50, 900);
            registry.Add(mara);
            registry.Add(target);
            EffectRunner runner = new EffectRunner(registry, new System.Random(1));

            Assert.AreEqual(120, runner.ModifyOutgoing(mara, target, 100));
        }

        [Test]
        public void Carry_Nochnitsa_HasteStacksCapAtThree()
        {
            UnitEffects effects = new UnitEffects();
            for (int i = 0; i < 5; i++)
            {
                effects.ApplyHaste(0.10f, 3, 6f);
            }

            Assert.AreEqual(3, effects.HasteStacks);
            Assert.AreEqual(1f / 1.3f, effects.AttackIntervalScale, 0.0001f);
        }

        [Test]
        public void Carry_Shishiga_ArmorShredStacksAndExpires()
        {
            UnitEffects effects = new UnitEffects();
            for (int i = 0; i < 5; i++)
            {
                effects.ApplyArmorShred(3, 3, 4f);
            }

            Assert.AreEqual(3, effects.ShredStacks);
            Assert.AreEqual(-9, effects.ArmorBonus);

            effects.Tick(4.5f);
            Assert.AreEqual(0, effects.ShredStacks);
        }

        [Test]
        public void Carry_Burn_DoesNotStack_AndTicksOverDuration()
        {
            UnitEffects effects = new UnitEffects();
            UnitRegistry registry = new UnitRegistry();
            BattleUnit source = Named(registry, "Огненный Змей", HeroRole.Carry, BattleSide.User, 94, 1, 400);
            effects.ApplyBurn(4, 3f, source);
            effects.ApplyBurn(4, 3f, source);

            int total = 0;
            for (int i = 0; i < 40; i++)
            {
                total += effects.ConsumeBurn(0.1f);
            }

            Assert.AreEqual(12, total);
        }

        [Test]
        public void Carry_Vila_AttackSpeedSlowerByTwentyPercent()
        {
            UnitRegistry registry = new UnitRegistry();
            BattleUnit vila = Named(registry, "Вила", HeroRole.Carry, BattleSide.User, 83, 3, 440);
            registry.Add(vila);
            EffectRunner runner = new EffectRunner(registry, new System.Random(1));

            Assert.AreEqual(1.25f, runner.GetAttackIntervalScale(vila), 0.0001f);
        }

        [Test]
        public void Catalog_HasSeventeenSupportPassives_AndFactions()
        {
            string[] supports =
            {
                "Домовой", "Сирин", "Баба-Яга", "Алконост", "Банник", "Кикимора", "Морена", "Гамаюн", "Кот Баюн",
                "Макошь", "Мавка", "Берегиня", "Жар-птица", "Василиса Премудрая", "Обдериха", "Жива", "Хозяйка Медной горы"
            };
            for (int i = 0; i < supports.Length; i++)
            {
                Assert.AreNotEqual(PassiveKind.None, EffectCatalog.GetHeroPassive(supports[i]).Kind, supports[i]);
                Assert.AreNotEqual(string.Empty, EffectCatalog.GetFaction(supports[i]), supports[i]);
            }
        }

        [Test]
        public void Support_Morena_SlowsEnemyAttackButNotAllies()
        {
            UnitRegistry registry = new UnitRegistry();
            BattleUnit morena = Named(registry, "Морена", HeroRole.Support, BattleSide.User, 52, 6, 570);
            BattleUnit foe = Named(registry, "Враг", HeroRole.Carry, BattleSide.Ai, 80, 2, 400);
            BattleUnit ally = Named(registry, "Свой", HeroRole.Carry, BattleSide.User, 80, 2, 400);
            registry.Add(morena);
            registry.Add(foe);
            registry.Add(ally);
            EffectRunner runner = new EffectRunner(registry, new System.Random(1));

            runner.Tick(0.01f);

            Assert.AreEqual(1.05f, foe.Effects.AttackIntervalScale, 0.0001f);
            Assert.AreEqual(1f, ally.Effects.AttackIntervalScale, 0.0001f);
        }

        [Test]
        public void Support_Obderiha_SlowsEnemyMovement()
        {
            UnitRegistry registry = new UnitRegistry();
            BattleUnit obderiha = Named(registry, "Обдериха", HeroRole.Support, BattleSide.User, 59, 5, 560);
            BattleUnit foe = Named(registry, "Враг", HeroRole.Carry, BattleSide.Ai, 80, 2, 400);
            registry.Add(obderiha);
            registry.Add(foe);
            EffectRunner runner = new EffectRunner(registry, new System.Random(1));

            runner.Tick(0.01f);

            Assert.AreEqual(0.95f, foe.Effects.MoveSpeedScale, 0.0001f);
        }

        [Test]
        public void Support_Domovoy_BattleStartRaisesAlliesMaxHpNotSelf()
        {
            UnitRegistry registry = new UnitRegistry();
            BattleUnit domovoy = Named(registry, "Домовой", HeroRole.Support, BattleSide.User, 42, 8, 640);
            BattleUnit ally = Named(registry, "Свой", HeroRole.Carry, BattleSide.User, 80, 2, 400);
            registry.Add(domovoy);
            registry.Add(ally);
            int allyHpBefore = ally.MaxHp;
            int domovoyHpBefore = domovoy.MaxHp;

            new EffectRunner(registry, new System.Random(1)).ApplyBattleStart();

            Assert.AreEqual(allyHpBefore + 20, ally.MaxHp);
            Assert.AreEqual(domovoyHpBefore, domovoy.MaxHp);
        }

        [Test]
        public void Support_Alkonost_HealsAlliesWhenEnemyDies()
        {
            UnitRegistry registry = new UnitRegistry();
            BattleUnit alkonost = Named(registry, "Алконост", HeroRole.Support, BattleSide.User, 50, 6, 580);
            BattleUnit ally = Named(registry, "Свой", HeroRole.Carry, BattleSide.User, 80, 2, 400);
            BattleUnit dead = Named(registry, "Враг", HeroRole.Carry, BattleSide.Ai, 80, 2, 400);
            registry.Add(alkonost);
            registry.Add(ally);
            registry.Add(dead);
            ally.SetHp(100);
            EffectRunner runner = new EffectRunner(registry, new System.Random(1));

            runner.OnUnitDeath(dead);

            Assert.AreEqual(100 + 8, ally.CurrentHp);
        }

        [Test]
        public void Support_Mavka_RegenAuraHealsWoundedAlly()
        {
            UnitRegistry registry = new UnitRegistry();
            BattleUnit mavka = Named(registry, "Мавка", HeroRole.Support, BattleSide.User, 55, 6, 550);
            BattleUnit ally = Named(registry, "Свой", HeroRole.Carry, BattleSide.User, 80, 2, 400);
            registry.Add(mavka);
            registry.Add(ally);
            ally.SetHp(100);
            EffectRunner runner = new EffectRunner(registry, new System.Random(1));

            for (int i = 0; i < 100; i++)
            {
                runner.Tick(0.1f);
            }

            Assert.Greater(ally.CurrentHp, 100);
        }

        [Test]
        public void Support_Makosh_ShieldsNearestAllyWhenAllyDies()
        {
            UnitRegistry registry = new UnitRegistry();
            BattleUnit makosh = Named(registry, "Макошь", HeroRole.Support, BattleSide.User, 44, 8, 620);
            BattleUnit dead = Named(registry, "Погибший", HeroRole.Carry, BattleSide.User, 80, 2, 400);
            BattleUnit near = Named(registry, "Ближний", HeroRole.Carry, BattleSide.User, 80, 2, 400);
            registry.Add(makosh);
            registry.Add(dead);
            registry.Add(near);
            dead.Position = new UnityEngine.Vector2(0f, 0f);
            near.Position = new UnityEngine.Vector2(1f, 0f);
            makosh.Position = new UnityEngine.Vector2(9f, 0f);
            EffectRunner runner = new EffectRunner(registry, new System.Random(1));

            runner.OnUnitDeath(dead);

            Assert.AreEqual(40, near.Effects.Shield);
        }

        private static readonly string[] AllItemNames =
        {
            "Starter Buckler", "Iron Plating", "Vitality Band", "Rusty Neon Dirk", "Scout Recurve",
            "Serrated Blade", "Apprentice Spark", "Warden Cloak", "Runic Trinket", "Pendant of Resolve",
            "Neon Dagger", "Reinforced Targe", "Plated Vest", "Glow Ring", "Ember Catalyst",
            "Abyssal Edge", "Cyber Aegis", "Voidshard Bow", "Bulwark of Dawn", "Phantom Garb",
            "Bloodforged Halberd", "Titan Carapace", "Eclipse Scepter", "Sanctuary Bastion", "Shadow Reaper Cloak",
            "Crown of the Void Sovereign", "Heart of the Neon Leviathan", "Doomcaller Greatscythe",
            "Aegis of Immortality", "Oblivion Matrix"
        };

        [Test]
        public void Items_AllThirtyNamesHaveAnEffect()
        {
            Assert.AreEqual(30, AllItemNames.Length);
            for (int i = 0; i < AllItemNames.Length; i++)
            {
                Assert.IsNotNull(ItemEffectCatalog.Create(AllItemNames[i], "Явь"), AllItemNames[i]);
            }
        }

        [Test]
        public void Items_SynergyInactiveWithoutMatchingFaction()
        {
            ItemSpec glow = ItemEffectCatalog.Create("Glow Ring", "Нежить");
            ItemSpec glowMatch = ItemEffectCatalog.Create("Glow Ring", "Явь");

            Assert.IsFalse(glow.Active);
            Assert.IsTrue(glowMatch.Active);
        }

        [Test]
        public void Items_BloodforgedLifestealGetsBonusForUndead()
        {
            Assert.AreEqual(0.13f, ItemEffectCatalog.Create("Bloodforged Halberd", "Нежить").Percent, 0.0001f);
            Assert.AreEqual(0.08f, ItemEffectCatalog.Create("Bloodforged Halberd", "Явь").Percent, 0.0001f);
        }

        [Test]
        public void Items_EmberCatalystDamageBonusCappedAtQuarterBase()
        {
            UnitRegistry registry = new UnitRegistry();
            BattleUnit carry = Named(registry, "Огненный Змей", HeroRole.Carry, BattleSide.User, 94, 1, 400);
            BattleUnit target = Named(registry, "Цель", HeroRole.Tank, BattleSide.Ai, 0, 0, 900);
            registry.Add(carry);
            registry.Add(target);
            carry.ItemSpecs.Add(ItemEffectCatalog.Create("Ember Catalyst", "Стихия"));
            ItemEffectRunner runner = new ItemEffectRunner(registry, new System.Random(1));

            Assert.AreEqual(100 + 10, runner.ModifyOutgoing(carry, target, 100));
            Assert.AreEqual(94 + 9, runner.ModifyOutgoing(carry, target, 94));
        }

        [Test]
        public void Items_CyberAegisReducesFirstThreeHitsOnly()
        {
            UnitRegistry registry = new UnitRegistry();
            BattleUnit tank = Named(registry, "Танк", HeroRole.Tank, BattleSide.User, 40, 10, 900);
            registry.Add(tank);
            tank.ItemSpecs.Add(ItemEffectCatalog.Create("Cyber Aegis", "Нет"));
            ItemEffectRunner runner = new ItemEffectRunner(registry, new System.Random(1));

            Assert.AreEqual(80, runner.ModifyIncoming(tank, 100));
            Assert.AreEqual(80, runner.ModifyIncoming(tank, 100));
            Assert.AreEqual(80, runner.ModifyIncoming(tank, 100));
            Assert.AreEqual(100, runner.ModifyIncoming(tank, 100));
        }

        [Test]
        public void Items_AegisOfImmortalityKeepsOneHpOnceForFourSeconds()
        {
            UnitRegistry registry = new UnitRegistry();
            BattleUnit owner = Named(registry, "Владелец", HeroRole.Tank, BattleSide.User, 40, 10, 900);
            registry.Add(owner);
            owner.ItemSpecs.Add(ItemEffectCatalog.Create("Aegis of Immortality", "Явь"));
            ItemEffectRunner runner = new ItemEffectRunner(registry, new System.Random(1));
            owner.SetHp(0);

            Assert.IsTrue(runner.TryCheatDeath(owner));
            Assert.AreEqual(1, owner.CurrentHp);
            Assert.IsFalse(runner.TryCheatDeath(owner));
        }

        [Test]
        public void Items_ShadowReaperKillShortensPassiveCharge()
        {
            UnitRegistry registry = new UnitRegistry();
            BattleUnit owner = Named(registry, "Владелец", HeroRole.Carry, BattleSide.User, 80, 2, 400);
            BattleUnit foe = Named(registry, "Враг", HeroRole.Carry, BattleSide.Ai, 80, 2, 400);
            registry.Add(owner);
            registry.Add(foe);
            owner.ItemSpecs.Add(ItemEffectCatalog.Create("Shadow Reaper Cloak", "Навь"));
            ItemEffectRunner runner = new ItemEffectRunner(registry, new System.Random(1));

            runner.OnKill(owner);

            Assert.AreEqual(3f, owner.Effects.PassiveCharge, 0.0001f);
        }

        [Test]
        public void Items_RunicTrinketStacksCapAtFifteen()
        {
            UnitRegistry registry = new UnitRegistry();
            BattleUnit owner = Named(registry, "Владелец", HeroRole.Carry, BattleSide.User, 80, 2, 400);
            BattleUnit foe = Named(registry, "Враг", HeroRole.Carry, BattleSide.Ai, 80, 2, 400);
            registry.Add(owner);
            registry.Add(foe);
            owner.ItemSpecs.Add(ItemEffectCatalog.Create("Runic Trinket", "Нет"));
            ItemEffectRunner runner = new ItemEffectRunner(registry, new System.Random(1));

            for (int i = 0; i < 10; i++)
            {
                runner.OnKill(owner);
            }

            Assert.AreEqual(5, owner.ItemSpecs[0].Stacks);
            Assert.AreEqual(100 + 15, runner.ModifyOutgoing(owner, foe, 100));
        }
    }
}
