using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Solutio.Heroes;
using UnityEditor;
using UnityEngine;

namespace Solutio.EditorTools
{
    /// <summary>
    /// День 18. «Solutio → Собрать каталог героев»: сопоставляет имена героев из HeroAnimationBuilder
    /// (Key → DisplayName) с префабами Hero_{Key}.prefab и сохраняет Resources/HeroPrefabCatalog.asset.
    /// </summary>
    public static class HeroPrefabCatalogBuilder
    {
        private const string BuilderPath = "Assets/_Project/Scripts/Editor/HeroAnimationBuilder.cs";
        private const string PrefabsFolder = "Assets/_Project/Prefabs/Heroes";
        private const string ResourcesFolder = "Assets/_Project/Resources";
        private const string AssetPath = ResourcesFolder + "/HeroPrefabCatalog.asset";
        private const string LogTag = "[HeroPrefabCatalog]";

        [MenuItem("Solutio/Собрать каталог героев")]
        public static void Build()
        {
            if (!File.Exists(BuilderPath))
            {
                Debug.LogError($"{LogTag} Не найден {BuilderPath}.");
                return;
            }

            string source = File.ReadAllText(BuilderPath);
            MatchCollection matches = Regex.Matches(source, "Key\\s*=\\s*\"([^\"]+)\"\\s*,\\s*DisplayName\\s*=\\s*\"([^\"]+)\"");
            List<HeroPrefabCatalog.Entry> entries = new List<HeroPrefabCatalog.Entry>(matches.Count);
            int missing = 0;

            foreach (Match match in matches)
            {
                string key = match.Groups[1].Value;
                string displayName = match.Groups[2].Value;
                string path = $"{PrefabsFolder}/Hero_{key}.prefab";
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                HeroAnimatorView view = prefab != null ? prefab.GetComponent<HeroAnimatorView>() : null;
                if (view == null)
                {
                    missing++;
                    Debug.LogWarning($"{LogTag} Нет префаба или HeroAnimatorView: {path} («{displayName}»).");
                    continue;
                }

                entries.Add(new HeroPrefabCatalog.Entry { heroName = displayName, prefab = view });
            }

            if (!AssetDatabase.IsValidFolder(ResourcesFolder))
            {
                AssetDatabase.CreateFolder("Assets/_Project", "Resources");
            }

            HeroPrefabCatalog catalog = AssetDatabase.LoadAssetAtPath<HeroPrefabCatalog>(AssetPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<HeroPrefabCatalog>();
                AssetDatabase.CreateAsset(catalog, AssetPath);
            }

            catalog.EditorSetEntries(entries);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"{LogTag} Каталог собран: героев {entries.Count}, без префаба {missing}. Файл: {AssetPath}");
        }
    }
}
