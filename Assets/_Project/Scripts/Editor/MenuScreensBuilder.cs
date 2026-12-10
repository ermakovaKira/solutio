using System.IO;
using UnityEditor;
using UnityEngine;

namespace Solutio.EditorTools
{
    /// <summary>
    /// Solutio → Build Menu Screens. Экраны меню строятся кодом при запуске (MenuHub),
    /// поэтому сборщик настраивает импорт спрайтов Resources/MenuUI: без сжатия и мипмапов,
    /// Clamp, прозрачность сохранена. Сцены не изменяются.
    /// </summary>
    public static class MenuScreensBuilder
    {
        private const string Folder = "Assets/_Project/Resources/MenuUI";

        [MenuItem("Solutio/Build Menu Screens")]
        public static void Build()
        {
            string[] files = Directory.GetFiles(Folder, "*.png");
            int changed = 0;

            AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < files.Length; i++)
                {
                    string path = files[i].Replace('\\', '/');
                    TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (importer == null)
                    {
                        continue;
                    }

                    importer.textureType = TextureImporterType.Default;
                    importer.alphaIsTransparency = true;
                    importer.mipmapEnabled = false;
                    importer.wrapMode = TextureWrapMode.Clamp;
                    importer.filterMode = FilterMode.Bilinear;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.npotScale = TextureImporterNPOTScale.None;
                    importer.maxTextureSize = 2048;
                    importer.isReadable = false;
                    importer.SaveAndReimport();
                    changed++;
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            AssetDatabase.Refresh();
            Debug.Log($"<color=#307082>[MenuScreensBuilder]</color> Настроено спрайтов меню: {changed}. Экраны строятся при запуске (MenuHub).");
        }
    }
}
