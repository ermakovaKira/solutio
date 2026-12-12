namespace Solutio.Items
{
    /// <summary>Тип операции с предметом. Строковые имена совпадают с CHECK колонки match_purchases.action_type.</summary>
    public enum ItemAction
    {
        Buy = 0,
        Replace = 1,
        Sell = 2
    }

    /// <summary>Итог попытки покупки или продажи.</summary>
    public enum ItemTxResult
    {
        Success = 0,
        NoGold = 1,
        InvalidUnit = 2,
        InvalidItem = 3,
        BadSlot = 4,
        EmptySlot = 5,
        SlotRequired = 6
    }

    /// <summary>
    /// День 20. Одна запись буфера покупок (хранится в оперативной памяти до конца боя).
    /// Структура: запись в буфер не создаёт мусора для сборщика.
    /// </summary>
    public readonly struct ItemTransaction
    {
        /// <summary>Тип операции.</summary>
        public readonly ItemAction Action;

        /// <summary>Идентификатор боевой единицы (BattleUnit.Id).</summary>
        public readonly int UnitId;

        /// <summary>Имя героя (match_purchases.hero_name).</summary>
        public readonly string HeroName;

        /// <summary>Идентификатор предмета (items.id_item).</summary>
        public readonly int ItemId;

        /// <summary>Изменение золота: покупка и замена — отрицательное, продажа — положительное, уход без возврата — 0.</summary>
        public readonly int GoldDelta;

        /// <summary>Время боя в секундах.</summary>
        public readonly float BattleTime;

        public ItemTransaction(ItemAction action, int unitId, string heroName, int itemId, int goldDelta, float battleTime)
        {
            Action = action;
            UnitId = unitId;
            HeroName = heroName;
            ItemId = itemId;
            GoldDelta = goldDelta;
            BattleTime = battleTime;
        }
    }
}
