using System;
using System.Collections.Generic;
using Solutio.Items;

namespace Solutio.Shop
{
    /// <summary>День 19. Текущее предложение магазина для одного героя: 3 разных предмета и признаки продажи.</summary>
    public sealed class ShopOffers
    {
        public const int SlotCount = 3;

        private readonly ItemRecord[] _items = new ItemRecord[SlotCount];
        private readonly bool[] _sold = new bool[SlotCount];

        /// <summary>Игровое время (секунды боя), когда предложение сменится само.</summary>
        public float NextRefreshTime { get; internal set; }

        public ItemRecord GetItem(int slot)
        {
            return _items[slot];
        }

        public bool IsSold(int slot)
        {
            return _sold[slot];
        }

        internal void Set(int slot, ItemRecord item)
        {
            _items[slot] = item;
            _sold[slot] = false;
        }

        internal void MarkSold(int slot)
        {
            _sold[slot] = true;
        }
    }

    /// <summary>
    /// День 19. Выборка 3 случайных модификаторов (предметов типа Shop) без повторов, роль героя не учитывается.
    /// У каждого героя свой таймер: предложение меняется через 180 с игрового времени или сразу после
    /// убийства, совершённого этим героем. Чистый C# без UnityEngine — готов к NUnit (День 24).
    /// </summary>
    public sealed class ShopGenerator
    {
        public const float RefreshInterval = 180f;

        private readonly List<ItemRecord> _pool;
        private readonly Random _random;
        private readonly Dictionary<int, ShopOffers> _offers = new Dictionary<int, ShopOffers>(16);
        private readonly int[] _indices;

        public ShopGenerator(IReadOnlyList<ItemRecord> pool, Random random = null)
        {
            if (pool == null)
            {
                throw new ArgumentNullException(nameof(pool));
            }

            _pool = new List<ItemRecord>(pool.Count);
            for (int i = 0; i < pool.Count; i++)
            {
                if (pool[i] != null && pool[i].Type == ItemType.Shop)
                {
                    _pool.Add(pool[i]);
                }
            }

            _indices = new int[_pool.Count];
            _random = random ?? new Random();
        }

        /// <summary>Сколько предметов магазина доступно для выборки.</summary>
        public int PoolSize => _pool.Count;

        /// <summary>Предложение героя. Если таймер истёк (или героя ещё нет в списке), выбираются новые 3 предмета.</summary>
        public ShopOffers GetOffers(int unitId, float now)
        {
            if (!_offers.TryGetValue(unitId, out ShopOffers offers))
            {
                offers = new ShopOffers();
                _offers.Add(unitId, offers);
                Roll(offers, now);
            }
            else if (now >= offers.NextRefreshTime)
            {
                Roll(offers, now);
            }

            return offers;
        }

        /// <summary>Герой кого-то убил: предложение меняется, таймер начинается заново.</summary>
        public ShopOffers NotifyKill(int unitId, float now)
        {
            if (!_offers.TryGetValue(unitId, out ShopOffers offers))
            {
                offers = new ShopOffers();
                _offers.Add(unitId, offers);
            }

            Roll(offers, now);
            return offers;
        }

        /// <summary>Отмечает слот проданным (до следующей смены предложения).</summary>
        public bool MarkSold(int unitId, int slot)
        {
            if (slot < 0 || slot >= ShopOffers.SlotCount || !_offers.TryGetValue(unitId, out ShopOffers offers)
                || offers.GetItem(slot) == null || offers.IsSold(slot))
            {
                return false;
            }

            offers.MarkSold(slot);
            return true;
        }

        /// <summary>Секунд до автоматической смены предложения (не меньше 0).</summary>
        public float GetSecondsLeft(int unitId, float now)
        {
            if (!_offers.TryGetValue(unitId, out ShopOffers offers))
            {
                return RefreshInterval;
            }

            float left = offers.NextRefreshTime - now;
            return left > 0f ? left : 0f;
        }

        /// <summary>Новый бой: все предложения забываются.</summary>
        public void Reset()
        {
            _offers.Clear();
        }

        private void Roll(ShopOffers offers, float now)
        {
            int count = _pool.Count;
            for (int i = 0; i < count; i++)
            {
                _indices[i] = i;
            }

            int take = count < ShopOffers.SlotCount ? count : ShopOffers.SlotCount;
            for (int slot = 0; slot < ShopOffers.SlotCount; slot++)
            {
                if (slot < take)
                {
                    int pick = slot + _random.Next(count - slot);
                    int index = _indices[pick];
                    _indices[pick] = _indices[slot];
                    _indices[slot] = index;
                    offers.Set(slot, _pool[index]);
                }
                else
                {
                    offers.Set(slot, null);
                }
            }

            offers.NextRefreshTime = now + RefreshInterval;
        }
    }
}
