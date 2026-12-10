using System;

namespace Solutio.Items
{
    /// <summary>
    /// День 20. Инвентарь одного героя в бою: SlotCount (4) ячеек, чистый C# без Unity (под NUnit).
    /// Хранит только раскладку; золото и бонусы применяет ItemTransactionManager.
    /// </summary>
    public sealed class HeroInventory
    {
        public const int SlotCount = 4;

        /// <summary>Доля цены, возвращаемая при продаже, в процентах.</summary>
        public const int SellPercent = 50;

        private readonly ItemRecord[] _slots = new ItemRecord[SlotCount];

        /// <summary>Число занятых ячеек.</summary>
        public int Count { get; private set; }

        public bool IsFull => Count >= SlotCount;

        /// <summary>Предмет в ячейке (null — пусто или номер вне диапазона).</summary>
        public ItemRecord Get(int slot)
        {
            return slot < 0 || slot >= SlotCount ? null : _slots[slot];
        }

        /// <summary>Первая пустая ячейка или -1.</summary>
        public int FindFree()
        {
            for (int i = 0; i < SlotCount; i++)
            {
                if (_slots[i] == null)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>Занятая ячейка с самым дешёвым предметом (при равенстве — первая) или -1, если инвентарь пуст.</summary>
        public int FindCheapest()
        {
            int best = -1;
            for (int i = 0; i < SlotCount; i++)
            {
                if (_slots[i] != null && (best < 0 || _slots[i].Cost < _slots[best].Cost))
                {
                    best = i;
                }
            }

            return best;
        }

        /// <summary>Кладёт предмет в ячейку; возвращает прежний предмет (null, если было пусто).</summary>
        public ItemRecord Set(int slot, ItemRecord item)
        {
            if (slot < 0 || slot >= SlotCount)
            {
                throw new ArgumentOutOfRangeException(nameof(slot));
            }

            ItemRecord previous = _slots[slot];
            _slots[slot] = item;
            Count += (item != null ? 1 : 0) - (previous != null ? 1 : 0);
            return previous;
        }

        /// <summary>Очищает ячейку и возвращает убранный предмет (null, если было пусто).</summary>
        public ItemRecord Clear(int slot)
        {
            return slot < 0 || slot >= SlotCount ? null : Set(slot, null);
        }

        /// <summary>Сумма возврата при продаже предмета.</summary>
        public static int GetSellPrice(ItemRecord item)
        {
            return item == null ? 0 : item.Cost * SellPercent / 100;
        }
    }
}
