using System.Collections.Generic;
using UnityEngine;

namespace Solutio.Heroes
{
    /// <summary>
    /// Портреты героев 2:3 из Resources/Portraits/hero_XX.png (XX — id_hero из базы).
    /// Спрайт создаётся один раз и кешируется. Если портрета нет, возвращает null,
    /// и вызывающий код показывает свою заглушку.
    /// </summary>
    public static class HeroPortraitLibrary
    {
        private const string ResourcePrefix = "Portraits/hero_";
        private const float PixelsPerUnit = 100f;

        private static readonly Dictionary<int, Sprite> Cache = new Dictionary<int, Sprite>(64);
        private static readonly HashSet<int> Missing = new HashSet<int>();

        /// <summary>Возвращает портрет героя по id_hero или null, если портрета нет.</summary>
        public static Sprite Get(int heroId)
        {
            if (heroId <= 0)
            {
                return null;
            }

            if (Cache.TryGetValue(heroId, out Sprite cached))
            {
                return cached;
            }

            if (Missing.Contains(heroId))
            {
                return null;
            }

            Texture2D texture = Resources.Load<Texture2D>($"{ResourcePrefix}{heroId:00}");
            if (texture == null)
            {
                Missing.Add(heroId);
                Debug.LogWarning($"[Portraits] Нет портрета Resources/{ResourcePrefix}{heroId:00}");
                return null;
            }

            Sprite sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f),
                PixelsPerUnit);
            Cache[heroId] = sprite;
            return sprite;
        }
    }
}
