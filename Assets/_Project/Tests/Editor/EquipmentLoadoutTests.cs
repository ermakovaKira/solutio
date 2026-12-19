using System;
using System.Collections.Generic;
using NUnit.Framework;
using Solutio.Equipment;
using Solutio.Heroes;
using Solutio.Items;

namespace Solutio.Tests
{
    public sealed class EquipmentLoadoutTests
    {
        private static List<HeroRecord> Team()
        {
            return new List<HeroRecord>
            {
                new HeroRecord(1, "Первый", HeroRole.Tank, 10, 5, 100),
                new HeroRecord(2, "Второй", HeroRole.Carry, 12, 3, 90)
            };
        }

        private static List<ItemRecord> Items()
        {
            return new List<ItemRecord>
            {
                new ItemRecord(10, "Меч", ItemType.Free, ItemRarity.Common, 2, 0, 0, 0),
                new ItemRecord(11, "Щит", ItemType.Free, ItemRarity.Common, 0, 2, 0, 0),
                new ItemRecord(12, "Амулет", ItemType.Free, ItemRarity.Rare, 0, 0, 20, 0)
            };
        }

        [Test]
        public void Constructor_NullTeam_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new EquipmentLoadout(null, Items()));
        }

        [Test]
        public void Constructor_EmptyTeam_Throws()
        {
            Assert.Throws<ArgumentException>(() => new EquipmentLoadout(new List<HeroRecord>(), Items()));
        }

        [Test]
        public void Constructor_MoreItemsThanSlots_Throws()
        {
            List<ItemRecord> many = new List<ItemRecord>();
            for (int i = 0; i < EquipmentLoadout.SlotsPerHero * 2 + 1; i++)
            {
                many.Add(new ItemRecord(100 + i, "Предмет" + i, ItemType.Free, ItemRarity.Common, 1, 0, 0, 0));
            }

            Assert.Throws<ArgumentException>(() => new EquipmentLoadout(Team(), many));
        }

        [Test]
        public void NewLoadout_AllItemsInStashSortedById()
        {
            EquipmentLoadout loadout = new EquipmentLoadout(Team(), Items());

            Assert.AreEqual(2, loadout.HeroCount);
            Assert.AreEqual(3, loadout.TotalItems);
            Assert.AreEqual(0, loadout.EquippedItems);
            Assert.AreEqual(3, loadout.Stash.Count);
            Assert.AreEqual(10, loadout.Stash[0].Id);
            Assert.AreEqual(12, loadout.Stash[2].Id);
        }

        [Test]
        public void IndexOfHero_ReturnsPickOrderOrMinusOne()
        {
            EquipmentLoadout loadout = new EquipmentLoadout(Team(), Items());

            Assert.AreEqual(0, loadout.IndexOfHero(1));
            Assert.AreEqual(1, loadout.IndexOfHero(2));
            Assert.AreEqual(-1, loadout.IndexOfHero(999));
        }

        [Test]
        public void EquipFromStash_MovesItemIntoHeroSlot()
        {
            EquipmentLoadout loadout = new EquipmentLoadout(Team(), Items());

            EquipMoveResult result = loadout.EquipFromStash(0, 0, out int slot);

            Assert.AreEqual(EquipMoveResult.Moved, result);
            Assert.IsNotNull(loadout.GetItem(0, slot));
            Assert.AreEqual(2, loadout.Stash.Count);
            Assert.AreEqual(1, loadout.EquippedItems);
            Assert.AreEqual(1, loadout.CountEquipped(0));
        }

        [Test]
        public void TryFindFreeSlot_OnEmptyHero_ReturnsFirstSlot()
        {
            EquipmentLoadout loadout = new EquipmentLoadout(Team(), Items());

            Assert.IsTrue(loadout.TryFindFreeSlot(0, out int slot));
            Assert.AreEqual(0, slot);
        }

        [Test]
        public void Move_ToEmptySlot_ReturnsMoved()
        {
            EquipmentLoadout loadout = new EquipmentLoadout(Team(), Items());
            loadout.EquipFromStash(0, 0, out int source);
            EquipLocation from = EquipLocation.InSlot(0, source);
            EquipLocation to = EquipLocation.InSlot(0, (source + 1) % EquipmentLoadout.SlotsPerHero);

            Assert.AreEqual(EquipMoveResult.Moved, loadout.Preview(from, to));
            Assert.AreEqual(EquipMoveResult.Moved, loadout.Move(from, to));
            Assert.IsNull(loadout.GetItem(0, source));
            Assert.IsNotNull(loadout.GetItem(0, to.SlotIndex));
        }

        [Test]
        public void Move_ToOccupiedSlot_SwapsItems()
        {
            EquipmentLoadout loadout = new EquipmentLoadout(Team(), Items());
            loadout.EquipFromStash(0, 0, out int first);
            loadout.EquipFromStash(0, 0, out int second);
            ItemRecord firstItem = loadout.GetItem(0, first);
            ItemRecord secondItem = loadout.GetItem(0, second);

            EquipMoveResult result = loadout.Move(EquipLocation.InSlot(0, first), EquipLocation.InSlot(0, second));

            Assert.AreEqual(EquipMoveResult.Swapped, result);
            Assert.AreSame(secondItem, loadout.GetItem(0, first));
            Assert.AreSame(firstItem, loadout.GetItem(0, second));
        }

        [Test]
        public void Unequip_ReturnsItemToStash()
        {
            EquipmentLoadout loadout = new EquipmentLoadout(Team(), Items());
            loadout.EquipFromStash(0, 0, out int slot);

            EquipMoveResult result = loadout.Unequip(0, slot);

            Assert.AreEqual(EquipMoveResult.ReturnedToStash, result);
            Assert.AreEqual(3, loadout.Stash.Count);
            Assert.AreEqual(0, loadout.CountEquipped(0));
        }

        [Test]
        public void UnequipAll_ReturnsCountAndEmptiesHeroes()
        {
            EquipmentLoadout loadout = new EquipmentLoadout(Team(), Items());
            loadout.EquipFromStash(0, 0, out _);
            loadout.EquipFromStash(0, 1, out _);

            int removed = loadout.UnequipAll();

            Assert.AreEqual(2, removed);
            Assert.AreEqual(0, loadout.EquippedItems);
            Assert.AreEqual(3, loadout.Stash.Count);
        }

        [Test]
        public void Move_StashToStash_ReturnsNoChange()
        {
            EquipmentLoadout loadout = new EquipmentLoadout(Team(), Items());

            Assert.AreEqual(EquipMoveResult.NoChange, loadout.Move(EquipLocation.InStash(0), EquipLocation.InStash(1)));
        }

        [Test]
        public void Move_FromEmptySlot_ReturnsEmptySource()
        {
            EquipmentLoadout loadout = new EquipmentLoadout(Team(), Items());

            Assert.AreEqual(EquipMoveResult.EmptySource, loadout.Move(EquipLocation.InSlot(0, 0), EquipLocation.Stash));
        }

        [Test]
        public void Move_ToInvalidHero_ReturnsInvalidTarget()
        {
            EquipmentLoadout loadout = new EquipmentLoadout(Team(), Items());

            Assert.AreEqual(EquipMoveResult.InvalidTarget, loadout.Move(EquipLocation.InStash(0), EquipLocation.InSlot(5, 0)));
        }
    }
}
