using System;
using System.Collections.Generic;
using NUnit.Framework;
using Solutio.Session;
using Solutio.Settings;

namespace Solutio.Tests
{
    public sealed class MapRandomizerTests
    {
        private static MapRandomizer Create(int seed = 7)
        {
            return new MapRandomizer(new System.Random(seed), MatchCatalog.Maps);
        }

        [Test]
        public void Constructor_NullRandom_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new MapRandomizer(null, MatchCatalog.Maps));
        }

        [Test]
        public void Constructor_EmptyMaps_Throws()
        {
            Assert.Throws<ArgumentException>(() => new MapRandomizer(new System.Random(1), new MapDefinition[0]));
        }

        [Test]
        public void MapCount_MatchesCatalog()
        {
            Assert.AreEqual(MatchCatalog.Maps.Count, Create().MapCount);
        }

        [Test]
        public void FullBag_ContainsEveryMapExactlyOnce()
        {
            MapRandomizer randomizer = Create();
            HashSet<string> keys = new HashSet<string>();

            for (int i = 0; i < randomizer.MapCount; i++)
            {
                keys.Add(randomizer.Draw().Key);
            }

            Assert.AreEqual(randomizer.MapCount, keys.Count);
        }

        [Test]
        public void Draw_NeverRepeatsSameMapInARow()
        {
            MapRandomizer randomizer = Create();
            string previous = null;

            for (int i = 0; i < 50; i++)
            {
                string key = randomizer.Draw().Key;
                Assert.AreNotEqual(previous, key, "Повтор на шаге " + i);
                previous = key;
            }
        }

        [Test]
        public void Draw_UpdatesLastPlayedMapKey()
        {
            MapRandomizer randomizer = Create();

            string drawn = randomizer.Draw().Key;

            Assert.AreEqual(drawn, randomizer.LastPlayedMapKey);
        }

        [Test]
        public void Reset_ClearsLastPlayedMap()
        {
            MapRandomizer randomizer = Create();
            randomizer.Draw();

            randomizer.Reset();

            Assert.IsNull(randomizer.LastPlayedMapKey);
        }

        [Test]
        public void Resolve_ExplicitMap_ReturnsItWithoutRandomization()
        {
            MapRandomizer randomizer = Create();

            MapDefinition map = randomizer.Resolve("CathedralRuins", out bool wasRandomized);

            Assert.AreEqual("CathedralRuins", map.Key);
            Assert.IsFalse(wasRandomized);
        }

        [Test]
        public void Resolve_RandomKey_ReturnsKnownMapAndFlagsRandomization()
        {
            MapRandomizer randomizer = Create();

            MapDefinition map = randomizer.Resolve(MatchCatalog.RandomMapKey, out bool wasRandomized);

            Assert.IsTrue(wasRandomized);
            Assert.IsTrue(MatchCatalog.IsValidMapKey(map.Key));
            Assert.AreNotEqual(MatchCatalog.RandomMapKey, map.Key);
        }

        [Test]
        public void SameSeed_ProducesSameSequence()
        {
            MapRandomizer first = Create(42);
            MapRandomizer second = Create(42);

            for (int i = 0; i < 20; i++)
            {
                Assert.AreEqual(first.Draw().Key, second.Draw().Key, "Шаг " + i);
            }
        }
    }
}
