using System.Collections.Generic;
using UnityEngine;

namespace Solutio.Items
{
    /// <summary>
    /// Единый источник иконок предметов: Resources/Shop/Icons/Item_{id}.png (id = items.id_item, 1–30).
    /// Спрайты кешируются; отсутствующий файл возвращает null (один раз пишется предупреждение).
    /// </summary>
    public static class ItemIconLibrary
    {
        public const string Folder = "Shop/Icons/Item_";

        private static readonly Dictionary<int, Sprite> Cache = new Dictionary<int, Sprite>(32);

        public static Sprite Get(int itemId)
        {
            if (itemId <= 0)
            {
                return null;
            }

            if (Cache.TryGetValue(itemId, out Sprite cached) && cached != null)
            {
                return cached;
            }

            Sprite sprite = Resources.Load<Sprite>(Folder + itemId);
            if (sprite == null)
            {
                Debug.LogWarning($"[ItemIconLibrary] Нет иконки Resources/{Folder}{itemId}.png");
            }

            Cache[itemId] = sprite;
            return sprite;
        }
    }
}
