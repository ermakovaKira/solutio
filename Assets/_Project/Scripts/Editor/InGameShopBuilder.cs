using System.IO;
using Solutio.Shop;
using UnityEditor;
using UnityEngine;

namespace Solutio.EditorTools
{
    /// <summary>
    /// День 19. «Solutio → Собрать магазин»: создаёт префаб окна магазина
    /// Assets/_Project/Resources/InGameShopUI.prefab (его подхватывает ShopManager).
    /// </summary>
    public static class InGameShopBuilder
    {
        private const string ResourcesFolder = "Assets/_Project/Resources";
        private const string PrefabPath = ResourcesFolder + "/InGameShopUI.prefab";
        private const string LogTag = "[InGameShopBuilder]";

        [MenuItem("Solutio/Собрать магазин")]
        public static void Build()
        {
            if (!Directory.Exists(ResourcesFolder))
            {
                Directory.CreateDirectory(ResourcesFolder);
            }

            InGameShopUI view = InGameShopUI.BuildHierarchy();
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(view.gameObject, PrefabPath);
            Object.DestroyImmediate(view.gameObject);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"{LogTag} Префаб сохранён: {PrefabPath}", saved);
        }
    }
}
