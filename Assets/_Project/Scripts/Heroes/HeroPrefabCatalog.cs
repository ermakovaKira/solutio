using System;
using System.Collections.Generic;
using UnityEngine;

namespace Solutio.Heroes
{
    /// <summary>
    /// День 18. Каталог «имя героя (heroes.hero_name) → префаб с анимациями».
    /// Лежит в Assets/_Project/Resources/HeroPrefabCatalog.asset, собирается меню «Solutio → Собрать каталог героев».
    /// </summary>
    [CreateAssetMenu(fileName = "HeroPrefabCatalog", menuName = "Solutio/Hero Prefab Catalog")]
    public sealed class HeroPrefabCatalog : ScriptableObject
    {
        public const string ResourceName = "HeroPrefabCatalog";

        [Serializable]
        public struct Entry
        {
            public string heroName;
            public HeroAnimatorView prefab;
        }

        [SerializeField] private List<Entry> entries = new List<Entry>();

        private Dictionary<string, HeroAnimatorView> _lookup;

        public int Count => entries.Count;

        public bool TryGet(string heroName, out HeroAnimatorView prefab)
        {
            if (_lookup == null)
            {
                _lookup = new Dictionary<string, HeroAnimatorView>(entries.Count, StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < entries.Count; i++)
                {
                    Entry entry = entries[i];
                    if (!string.IsNullOrEmpty(entry.heroName) && entry.prefab != null)
                    {
                        _lookup[entry.heroName.Trim()] = entry.prefab;
                    }
                }
            }

            prefab = null;
            return !string.IsNullOrEmpty(heroName) && _lookup.TryGetValue(heroName.Trim(), out prefab);
        }

#if UNITY_EDITOR
        public void EditorSetEntries(List<Entry> newEntries)
        {
            entries = newEntries;
            _lookup = null;
        }

        private void OnValidate()
        {
            _lookup = null;
        }
#endif
    }
}
