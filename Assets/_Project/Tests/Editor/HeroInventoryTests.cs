using System;
using NUnit.Framework;
using Solutio.Items;

namespace Solutio.Tests
{
    public sealed class HeroInventoryTests
    {
        private static ItemRecord Item(int id, int cost)
        {
            return new ItemRecord(id, "Предмет" + id, ItemType.Shop, ItemRarity.Common, 1, 0, 0, cost);
        }

        [Test]
        public void NewInventory_IsEmpty()
        {
            HeroInventory inventory = new HeroInventory();

            Assert.AreEqual(0, inventory.Count);
            Assert.IsFalse(inventory.IsFull);
            Assert.AreEqual(0, inventory.FindFree());
            Assert.AreEqual(-1, inventory.FindCheapest());
        }

        [Test]
        public void Set_IntoEmptySlot_ReturnsNullAndIncrementsCount()
        {
            HeroInventory inventory = new HeroInventory();
            ItemRecord item = Item(1, 100);

            Assert.IsNull(inventory.Set(0, item));
            Assert.AreEqual(1, inventory.Count);
            Assert.AreSame(item, inventory.Get(0));
        }

        [Test]
        public void Set_IntoOccupiedSlot_ReturnsPreviousAndKeepsCount()
        {
            HeroInventory inventory = new HeroInventory();
            ItemRecord first = Item(1, 100);
            ItemRecord second = Item(2, 200);
            inventory.Set(0, first);

            ItemRecord previous = inventory.Set(0, second);

            Assert.AreSame(first, previous);
            Assert.AreEqual(1, inventory.Count);
        }

        [Test]
        public void Fill_AllSlots_MakesInventoryFull()
        {
            HeroInventory inventory = new HeroInventory();
            for (int i = 0; i < HeroInventory.SlotCount; i++)
            {
                inventory.Set(i, Item(i + 1, 10));
            }

            Assert.AreEqual(HeroInventory.SlotCount, inventory.Count);
            Assert.IsTrue(inventory.IsFull);
            Assert.AreEqual(-1, inventory.FindFree());
        }

        [Test]
        public void FindCheapest_ReturnsLowestCostSlot()
        {
            HeroInventory inventory = new HeroInventory();
            inventory.Set(0, Item(1, 300));
            inventory.Set(1, Item(2, 50));
            inventory.Set(2, Item(3, 120));

            Assert.AreEqual(1, inventory.FindCheapest());
        }

        [Test]
        public void FindCheapest_TieReturnsFirstSlot()
        {
            HeroInventory inventory = new HeroInventory();
            inventory.Set(2, Item(1, 80));
            inventory.Set(3, Item(2, 80));

            Assert.AreEqual(2, inventory.FindCheapest());
        }

        [Test]
        public void Clear_OccupiedSlot_ReturnsItemAndDecrementsCount()
        {
            HeroInventory inventory = new HeroInventory();
            ItemRecord item = Item(1, 100);
            inventory.Set(1, item);

            ItemRecord removed = inventory.Clear(1);

            Assert.AreSame(item, removed);
            Assert.AreEqual(0, inventory.Count);
            Assert.IsNull(inventory.Get(1));
        }

        [Test]
        public void Clear_EmptySlot_ReturnsNull()
        {
            HeroInventory inventory = new HeroInventory();
            Assert.IsNull(inventory.Clear(0));
            Assert.AreEqual(0, inventory.Count);
        }

        [Test]
        public void Clear_InvalidSlot_ReturnsNullWithoutThrowing()
        {
            HeroInventory inventory = new HeroInventory();
            Assert.IsNull(inventory.Clear(-1));
            Assert.IsNull(inventory.Clear(HeroInventory.SlotCount));
        }

        [Test]
        public void Set_OutOfRange_Throws()
        {
            HeroInventory inventory = new HeroInventory();
            Assert.Throws<ArgumentOutOfRangeException>(() => inventory.Set(-1, Item(1, 10)));
            Assert.Throws<ArgumentOutOfRangeException>(() => inventory.Set(HeroInventory.SlotCount, Item(1, 10)));
        }

        [TestCase(100, 50)]
        [TestCase(1, 0)]
        public void GetSellPrice_IsHalfOfCostRoundedDown(int cost, int expected)
        {
            Assert.AreEqual(expected, HeroInventory.GetSellPrice(Item(1, cost)));
        }

        [Test]
        public void GetSellPrice_NullItem_IsZero()
        {
            Assert.AreEqual(0, HeroInventory.GetSellPrice(null));
        }
    }
}
