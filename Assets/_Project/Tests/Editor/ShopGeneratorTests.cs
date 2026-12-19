using System;
using System.Collections.Generic;
using NUnit.Framework;
using Solutio.Items;
using Solutio.Shop;

namespace Solutio.Tests
{
    public sealed class ShopGeneratorTests
    {
        private const int UnitId = 1;

        private static ItemRecord ShopItem(int id)
        {
            return new ItemRecord(id, "Магазин" + id, ItemType.Shop, ItemRarity.Common, 1, 0, 0, 100);
        }

        private static List<ItemRecord> Pool(int shopCount)
        {
            List<ItemRecord> pool = new List<ItemRecord>();
            for (int i = 1; i <= shopCount; i++)
            {
                pool.Add(ShopItem(100 + i));
            }

            // Бесплатный предмет не должен попадать в магазин.
            pool.Add(new ItemRecord(999, "Стартовый", ItemType.Free, ItemRarity.Common, 0, 0, 0, 0));
            return pool;
        }

        [Test]
        public void Constructor_NullPool_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new ShopGenerator(null));
        }

        [Test]
        public void PoolSize_CountsOnlyShopItems()
        {
            ShopGenerator generator = new ShopGenerator(Pool(4), new Random(42));

            Assert.AreEqual(4, generator.PoolSize);
        }

        [Test]
        public void GetOffers_FillsAllSlotsWithDistinctItems()
        {
            ShopGenerator generator = new ShopGenerator(Pool(4), new Random(42));

            ShopOffers offers = generator.GetOffers(UnitId, 0f);

            HashSet<int> ids = new HashSet<int>();
            for (int slot = 0; slot < ShopOffers.SlotCount; slot++)
            {
                ItemRecord item = offers.GetItem(slot);
                Assert.IsNotNull(item, "Слот " + slot);
                Assert.AreEqual(ItemType.Shop, item.Type);
                ids.Add(item.Id);
                Assert.IsFalse(offers.IsSold(slot));
            }

            Assert.AreEqual(ShopOffers.SlotCount, ids.Count);
        }

        [Test]
        public void GetOffers_SmallPool_LeavesExtraSlotsEmpty()
        {
            ShopGenerator generator = new ShopGenerator(Pool(2), new Random(42));

            ShopOffers offers = generator.GetOffers(UnitId, 0f);

            Assert.IsNotNull(offers.GetItem(0));
            Assert.IsNotNull(offers.GetItem(1));
            Assert.IsNull(offers.GetItem(2));
        }

        [Test]
        public void GetOffers_EmptyPool_AllSlotsEmpty()
        {
            ShopGenerator generator = new ShopGenerator(new List<ItemRecord>(), new Random(42));

            ShopOffers offers = generator.GetOffers(UnitId, 0f);

            for (int slot = 0; slot < ShopOffers.SlotCount; slot++)
            {
                Assert.IsNull(offers.GetItem(slot));
            }
        }

        [Test]
        public void GetOffers_BeforeRefresh_KeepsSameItems()
        {
            ShopGenerator generator = new ShopGenerator(Pool(4), new Random(42));
            ShopOffers first = generator.GetOffers(UnitId, 0f);
            int[] before = { first.GetItem(0).Id, first.GetItem(1).Id, first.GetItem(2).Id };

            ShopOffers later = generator.GetOffers(UnitId, ShopGenerator.RefreshInterval - 1f);

            Assert.AreSame(first, later);
            Assert.AreEqual(before[0], later.GetItem(0).Id);
            Assert.AreEqual(before[1], later.GetItem(1).Id);
            Assert.AreEqual(before[2], later.GetItem(2).Id);
        }

        [Test]
        public void GetOffers_AfterRefreshInterval_SchedulesNextRefresh()
        {
            ShopGenerator generator = new ShopGenerator(Pool(4), new Random(42));
            generator.GetOffers(UnitId, 0f);

            ShopOffers offers = generator.GetOffers(UnitId, ShopGenerator.RefreshInterval);

            Assert.AreEqual(ShopGenerator.RefreshInterval * 2f, offers.NextRefreshTime, 0.001f);
        }

        [Test]
        public void NotifyKill_RestartsRefreshTimer()
        {
            ShopGenerator generator = new ShopGenerator(Pool(4), new Random(42));
            generator.GetOffers(UnitId, 0f);

            ShopOffers offers = generator.NotifyKill(UnitId, 10f);

            Assert.AreEqual(10f + ShopGenerator.RefreshInterval, offers.NextRefreshTime, 0.001f);
        }

        [Test]
        public void MarkSold_FirstTimeSucceedsSecondTimeFails()
        {
            ShopGenerator generator = new ShopGenerator(Pool(4), new Random(42));
            ShopOffers offers = generator.GetOffers(UnitId, 0f);

            Assert.IsTrue(generator.MarkSold(UnitId, 0));
            Assert.IsTrue(offers.IsSold(0));
            Assert.IsFalse(generator.MarkSold(UnitId, 0));
        }

        [Test]
        public void MarkSold_InvalidSlotOrUnknownUser_Fails()
        {
            ShopGenerator generator = new ShopGenerator(Pool(4), new Random(42));
            generator.GetOffers(UnitId, 0f);

            Assert.IsFalse(generator.MarkSold(UnitId, -1));
            Assert.IsFalse(generator.MarkSold(UnitId, ShopOffers.SlotCount));
            Assert.IsFalse(generator.MarkSold(999, 0));
        }

        [Test]
        public void GetSecondsLeft_UnknownUser_ReturnsFullInterval()
        {
            ShopGenerator generator = new ShopGenerator(Pool(4), new Random(42));

            Assert.AreEqual(ShopGenerator.RefreshInterval, generator.GetSecondsLeft(UnitId, 0f), 0.001f);
        }

        [Test]
        public void GetSecondsLeft_CountsDownAndClampsAtZero()
        {
            ShopGenerator generator = new ShopGenerator(Pool(4), new Random(42));
            generator.GetOffers(UnitId, 0f);

            Assert.AreEqual(ShopGenerator.RefreshInterval - 50f, generator.GetSecondsLeft(UnitId, 50f), 0.001f);
            Assert.AreEqual(0f, generator.GetSecondsLeft(UnitId, ShopGenerator.RefreshInterval + 500f), 0.001f);
        }

        [Test]
        public void Reset_ForgetsOffers()
        {
            ShopGenerator generator = new ShopGenerator(Pool(4), new Random(42));
            generator.GetOffers(UnitId, 0f);
            generator.MarkSold(UnitId, 0);

            generator.Reset();

            Assert.AreEqual(ShopGenerator.RefreshInterval, generator.GetSecondsLeft(UnitId, 0f), 0.001f);
            Assert.IsFalse(generator.GetOffers(UnitId, 0f).IsSold(0));
        }
    }
}
