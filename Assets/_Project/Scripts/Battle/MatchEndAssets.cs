using System.Collections.Generic;
using UnityEngine;

namespace Solutio.Battle
{
    /// <summary>День 21. Загрузка ассетов экрана итогов из Resources/MatchEnd с кешем.</summary>
    public static class MatchEndAssets
    {
        private const string Path = "MatchEnd/";
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>(32);

        public static Sprite Load(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return null;
            }

            if (Cache.TryGetValue(key, out Sprite cached))
            {
                return cached;
            }

            Texture2D texture = Resources.Load<Texture2D>(Path + key);
            Sprite sprite = null;
            if (texture != null)
            {
                sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
            }
            else
            {
                Debug.LogWarning($"[MatchEnd] Нет ассета Resources/{Path}{key}.png");
            }

            Cache[key] = sprite;
            return sprite;
        }
    }
}
