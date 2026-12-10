using UnityEditor;
using UnityEngine;

namespace Solutio.EditorTools
{
    /// <summary>
    /// Настраивает импорт портретов героев (Resources/Portraits/hero_XX.png) как Sprite (2D and UI).
    /// Запуск: меню Solutio → Портреты: настроить импорт.
    /// </summary>
    public static class HeroPortraitImporter
    {
        private const string Folder = "Assets/_Project/Resources/Portraits";

        [MenuItem("Solutio/Портреты: настроить импорт")]
        public static void ConfigureAll()
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { Folder });
            int changed = 0;

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null)
                {
                    continue;
                }

                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 100f;
                importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Compressed;
                importer.maxTextureSize = 512;
                importer.alphaIsTransparency = false;
                importer.SaveAndReimport();
                changed++;
            }

            Debug.Log($"[Portraits] Импорт настроен: {changed} файлов в {Folder}");
        }
    }
}
