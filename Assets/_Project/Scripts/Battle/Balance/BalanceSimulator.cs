using System;
using System.Collections.Generic;
using Solutio.Equipment;
using Solutio.Heroes;
using Solutio.Items;

namespace Solutio.Battle
{
    /// <summary>Итог одного боя симулятора.</summary>
    public readonly struct BalanceMatchResult
    {
        public BalanceMatchResult(BattleSide winner, float duration, bool timedOut)
        {
            Winner = winner;
            Duration = duration;
            TimedOut = timedOut;
        }

        public BattleSide Winner { get; }
        public float Duration { get; }
        public bool TimedOut { get; }
    }

    /// <summary>
    /// Упрощённый симулятор баланса (чистый C#, без сцены). Герои и крипы стоят на линии,
    /// бьют ближайшую вражескую цель в радиусе, башни и базы — по правилам движка.
    /// Движение по карте не моделируется: это приближение, не полный бой.
    /// </summary>
    public static class BalanceSimulator
    {
        public const float MaxDuration = 900f;
        public const float Step = 0.1f;

        private const float HeroSpacing = 0.5f;

        /// <summary>Запускает один бой между двумя командами героев с предметами. Возвращает итог.</summary>
        public static BalanceMatchResult Run(
            IReadOnlyList<HeroLoadout> userTeam,
            IReadOnlyList<HeroLoadout> aiTeam,
            int seed)
        {
            UnitRegistry registry = new UnitRegistry();
            SpawnStructures(registry);
            SpawnTeam(registry, userTeam, BattleSide.User);
            SpawnTeam(registry, aiTeam, BattleSide.Ai);

            SimulationEngine engine = new SimulationEngine(registry, seed);
            int wave = 0;
            float time = 0f;

            while (!engine.IsFinished && time < MaxDuration)
            {
                // Волны: крипы каждые WaveInterval после FirstWaveTime.
                while (time >= WaveRules.GetWaveTime(wave))
                {
                    SpawnWave(registry, wave, time);
                    wave++;
                }

                AssignTargets(registry);
                MoveTowardTargets(registry);
                engine.Tick(Step);
                time += Step;
            }

            if (engine.IsFinished)
            {
                return new BalanceMatchResult(engine.Winner, engine.ElapsedTime, false);
            }

            // Таймаут: побеждает сторона с большим суммарным ЗДР живых героев и башен.
            BattleSide side = SumHp(registry, BattleSide.User) >= SumHp(registry, BattleSide.Ai) ? BattleSide.User : BattleSide.Ai;
            return new BalanceMatchResult(side, time, true);
        }

        private static void SpawnStructures(UnitRegistry registry)
        {
            registry.Add(BattleUnit.CreateStructure(registry.NextId(), "База U", BattleUnitKind.Base, BattleSide.User, LaneId.Mid, new UnityEngine.Vector2(0f, -8f), 2f));
            registry.Add(BattleUnit.CreateStructure(registry.NextId(), "База A", BattleUnitKind.Base, BattleSide.Ai, LaneId.Mid, new UnityEngine.Vector2(0f, 8f), 2f));
            registry.Add(BattleUnit.CreateStructure(registry.NextId(), "Башня U", BattleUnitKind.Tower, BattleSide.User, LaneId.Mid, new UnityEngine.Vector2(0f, -4f), 1.6f, 1));
            registry.Add(BattleUnit.CreateStructure(registry.NextId(), "Башня A", BattleUnitKind.Tower, BattleSide.Ai, LaneId.Mid, new UnityEngine.Vector2(0f, 4f), 1.6f, 1));
        }

        private static void SpawnTeam(UnitRegistry registry, IReadOnlyList<HeroLoadout> team, BattleSide side)
        {
            float y = side == BattleSide.User ? -6f : 6f;
            for (int i = 0; i < team.Count; i++)
            {
                HeroLoadout loadout = team[i];
                BattleUnit unit = BattleUnit.CreateHero(registry.NextId(), loadout.Hero, loadout.Stats, side, LaneId.Mid, loadout.Slots);
                unit.Position = new UnityEngine.Vector2((i - 1) * HeroSpacing, y);
                registry.Add(unit);
            }
        }

        private static void SpawnWave(UnitRegistry registry, int wave, float time)
        {
            WaveComposition composition = WaveRules.GetComposition(wave);
            float scale = WaveRules.GetStatScale(time);
            for (int side = 0; side < 2; side++)
            {
                BattleSide s = side == 0 ? BattleSide.User : BattleSide.Ai;
                for (int i = 0; i < composition.Melee; i++)
                {
                    AddCreep(registry, s, CreepType.Melee, scale);
                }

                for (int i = 0; i < composition.Ranged; i++)
                {
                    AddCreep(registry, s, CreepType.Ranged, scale);
                }

                for (int i = 0; i < composition.Siege; i++)
                {
                    AddCreep(registry, s, CreepType.Siege, scale);
                }
            }
        }

        private static void AddCreep(UnitRegistry registry, BattleSide side, CreepType type, float scale)
        {
            BattleUnit creep = BattleUnit.CreateCreep(registry.NextId(), side, LaneId.Mid, type, scale);
            creep.Position = new UnityEngine.Vector2(0f, side == BattleSide.User ? -6f : 6f);
            registry.Add(creep);
        }

        /// <summary>Каждая единица бьёт ближайшую вражескую цель. Это упрощённая замена движения по линии.</summary>
        private static void AssignTargets(UnitRegistry registry)
        {
            IReadOnlyList<BattleUnit> units = registry.All;
            for (int i = 0; i < units.Count; i++)
            {
                BattleUnit attacker = units[i];
                if (!attacker.IsAlive)
                {
                    continue;
                }

                BattleUnit best = null;
                float bestDistance = float.MaxValue;
                for (int j = 0; j < units.Count; j++)
                {
                    BattleUnit target = units[j];
                    if (target.Side == attacker.Side || !target.IsAlive || target.IsUntargetable)
                    {
                        continue;
                    }

                    float distance = target.GetEdgeDistance(attacker.Position);
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        best = target;
                    }
                }

                attacker.CurrentTarget = best;
            }
        }

        /// <summary>
        /// Движение: юнит без цели в радиусе идёт к своей цели со скоростью MoveSpeed.
        /// Без этого бой не может закончиться: дальние юниты никогда не достают до врага.
        /// </summary>
        private static void MoveTowardTargets(UnitRegistry registry)
        {
            IReadOnlyList<BattleUnit> units = registry.All;
            for (int i = 0; i < units.Count; i++)
            {
                BattleUnit unit = units[i];
                BattleUnit target = unit.CurrentTarget;
                if (!unit.IsAlive || target == null || unit.MoveSpeed <= 0f || unit.IsStructure)
                {
                    continue;
                }

                if (target.GetEdgeDistance(unit.Position) - unit.BodyRadius <= unit.AttackRange + DamageRules.RangeTolerance)
                {
                    continue;
                }

                UnityEngine.Vector2 delta = target.Position - unit.Position;
                float length = delta.magnitude;
                if (length <= 0f)
                {
                    continue;
                }

                float step = unit.MoveSpeed * Step;
                unit.Position = step >= length ? target.Position : unit.Position + delta * (step / length);
            }
        }

        private static int SumHp(UnitRegistry registry, BattleSide side)
        {
            int sum = 0;
            IReadOnlyList<BattleUnit> units = registry.All;
            for (int i = 0; i < units.Count; i++)
            {
                if (units[i].Side == side && units[i].IsAlive)
                {
                    sum += units[i].CurrentHp;
                }
            }

            return sum;
        }
    }
}
