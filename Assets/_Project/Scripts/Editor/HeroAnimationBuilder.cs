using System.Collections.Generic;
using System.IO;
using Solutio.Heroes;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace Solutio.EditorTools
{
    /// <summary>
    /// День 15. Сборщик анимаций героев «Solutio → Собрать анимации героев».
    /// Для каждого героя из реестра: настраивает импорт спрайт-листов Run и Idle
    /// (нарезка на кадры, пивот у ступней, без сжатия), создаёт клипы Idle.anim и Run.anim,
    /// Animator Controller с параметром Speed и переходами Idle ↔ Run
    /// и префаб героя (SpriteRenderer + Animator + HeroAnimatorView).
    /// Если листа Idle ещё нет, Idle собирается из первого кадра Run.
    /// Повторный запуск пересобирает всё, сохраняя GUID клипов, контроллера и префаба.
    /// </summary>
    public static class HeroAnimationBuilder
    {
        private const string RunFolder = "Assets/_Project/Sprites/Heroes/Run";
        private const string IdleFolder = "Assets/_Project/Sprites/Heroes/Idle";
        private const string AnimationsRoot = "Assets/_Project/Animations/Heroes";
        private const string PrefabsFolder = "Assets/_Project/Prefabs/Heroes";
        private const string LogTag = "[HeroAnimationBuilder]";

        /// <summary>Описание спрайт-листов героя. Все листы одного героя нарезаны одинаковыми ячейками.</summary>
        private sealed class HeroSheetSpec
        {
            public string Key;
            public string DisplayName;
            public int CellWidth;
            public int CellHeight;
            /// <summary>Линия ступней в ячейке, пикселей от верхнего края.</summary>
            public int BaselineFromTop;
            /// <summary>Пикселей на мировую единицу: фигура ~470 px → ~0.65 ед., примерно половина башни.</summary>
            public float PixelsPerUnit;
            public float RunFps;
            public float IdleFps;
        }

        private static readonly HeroSheetSpec[] Heroes =
        {
            new HeroSheetSpec
            {
                Key = "Poludennitsa",
                DisplayName = "Полуденница",
                CellWidth = 320,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 8.33f,
                IdleFps = 5.5f
            },
            new HeroSheetSpec
            {
                Key = "BabaYaga",
                DisplayName = "Баба-Яга",
                CellWidth = 416,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 9f,
                IdleFps = 5.5f
            },
            new HeroSheetSpec
            {
                Key = "Svyatogor",
                DisplayName = "Святогор",
                CellWidth = 448,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 4.5f,
                IdleFps = 5.5f
            },
            new HeroSheetSpec
            {
                Key = "Alkonost",
                DisplayName = "Алконост",
                CellWidth = 352,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 7.0f,
                IdleFps = 5.5f
            },
            new HeroSheetSpec
            {
                Key = "Bannik",
                DisplayName = "Банник",
                CellWidth = 512,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 8.5f,
                IdleFps = 5.5f
            },
            new HeroSheetSpec
            {
                Key = "Beregynya",
                DisplayName = "Берегиня",
                CellWidth = 320,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 9.0f,
                IdleFps = 5.5f
            },
            new HeroSheetSpec
            {
                Key = "Bolotnik",
                DisplayName = "Болотник",
                CellWidth = 352,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 7.5f,
                IdleFps = 5.5f
            },
            new HeroSheetSpec
            {
                Key = "VasilisaPremudraya",
                DisplayName = "Василиса Премудрая",
                CellWidth = 320,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 7.0f,
                IdleFps = 4.5f
            },
            new HeroSheetSpec
            {
                Key = "Viy",
                DisplayName = "Вий",
                CellWidth = 416,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 6.5f,
                IdleFps = 5.5f
            },
            new HeroSheetSpec
            {
                Key = "Vila",
                DisplayName = "Вила",
                CellWidth = 352,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 8.5f,
                IdleFps = 4.0f
            },
            new HeroSheetSpec
            {
                Key = "Vodyanoy",
                DisplayName = "Водяной",
                CellWidth = 448,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 8.5f,
                IdleFps = 5.5f
            },
            new HeroSheetSpec
            {
                Key = "Volkodlak",
                DisplayName = "Волкодлак",
                CellWidth = 512,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 9.0f,
                IdleFps = 5.5f
            },
            new HeroSheetSpec
            {
                Key = "Gamayun",
                DisplayName = "Гамаюн",
                CellWidth = 320,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 9.0f,
                IdleFps = 5.5f
            },
            new HeroSheetSpec
            {
                Key = "Gorynya",
                DisplayName = "Горыня",
                CellWidth = 352,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 9.0f,
                IdleFps = 4.5f
            },
            new HeroSheetSpec
            {
                Key = "Domovoy",
                DisplayName = "Домовой",
                CellWidth = 384,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 9.0f,
                IdleFps = 7.0f
            },
            new HeroSheetSpec
            {
                Key = "Dubynya",
                DisplayName = "Дубыня",
                CellWidth = 480,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 9.0f,
                IdleFps = 4.5f
            },
            new HeroSheetSpec
            {
                Key = "ZharPtitsa",
                DisplayName = "Жар-птица",
                CellWidth = 320,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 7.0f,
                IdleFps = 4.5f
            },
            new HeroSheetSpec
            {
                Key = "Zhiva",
                DisplayName = "Жива",
                CellWidth = 320,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 8.5f,
                IdleFps = 4.0f
            },
            new HeroSheetSpec
            {
                Key = "ZmeyGorynych",
                DisplayName = "Змей Горыныч",
                CellWidth = 544,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 8.5f,
                IdleFps = 2.0f
            },
            new HeroSheetSpec
            {
                Key = "IdolishchePoganoe",
                DisplayName = "Идолище Поганое",
                CellWidth = 384,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 9.0f,
                IdleFps = 4.5f
            },
            new HeroSheetSpec
            {
                Key = "Kikimora",
                DisplayName = "Кикимора",
                CellWidth = 352,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 8.5f,
                IdleFps = 5.5f
            },
            new HeroSheetSpec
            {
                Key = "KotBayun",
                DisplayName = "Кот Баюн",
                CellWidth = 416,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 7.0f,
                IdleFps = 4.5f
            },
            new HeroSheetSpec
            {
                Key = "KoshcheevaDoch",
                DisplayName = "Кощеева дочь",
                CellWidth = 416,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 9.0f,
                IdleFps = 5.5f
            },
            new HeroSheetSpec
            {
                Key = "KoscheyBessmertny",
                DisplayName = "Кощей Бессмертный",
                CellWidth = 512,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 11.0f,
                IdleFps = 5.5f
            },
            new HeroSheetSpec
            {
                Key = "Leshy",
                DisplayName = "Леший",
                CellWidth = 352,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 8.5f,
                IdleFps = 5.5f
            },
            new HeroSheetSpec
            {
                Key = "LikhoOdnoglazoe",
                DisplayName = "Лихо Одноглазое",
                CellWidth = 416,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 9.0f,
                IdleFps = 4.0f
            },
            new HeroSheetSpec
            {
                Key = "Likhoradka",
                DisplayName = "Лихорадка",
                CellWidth = 352,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 9.0f,
                IdleFps = 5.5f
            },
            new HeroSheetSpec
            {
                Key = "Mavka",
                DisplayName = "Мавка",
                CellWidth = 320,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 9.0f,
                IdleFps = 5.5f
            },
            new HeroSheetSpec
            {
                Key = "Makosh",
                DisplayName = "Макошь",
                CellWidth = 320,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 9.0f,
                IdleFps = 3.5f
            },
            new HeroSheetSpec
            {
                Key = "Mara",
                DisplayName = "Мара",
                CellWidth = 352,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 9.0f,
                IdleFps = 4.5f
            },
            new HeroSheetSpec
            {
                Key = "MaryaMorevna",
                DisplayName = "Марья Моревна",
                CellWidth = 352,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 8.5f,
                IdleFps = 5.5f
            },
            new HeroSheetSpec
            {
                Key = "MatSyraZemlya",
                DisplayName = "Мать Сыра Земля",
                CellWidth = 448,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 8.5f,
                IdleFps = 4.0f
            },
            new HeroSheetSpec
            {
                Key = "Morena",
                DisplayName = "Морена",
                CellWidth = 352,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 4.0f,
                IdleFps = 5.5f
            },
            new HeroSheetSpec
            {
                Key = "Navka",
                DisplayName = "Навка",
                CellWidth = 352,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 8.5f,
                IdleFps = 5.5f
            },
            new HeroSheetSpec
            {
                Key = "NastasyaPolyanitsa",
                DisplayName = "Настасья-поляница",
                CellWidth = 448,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 7.0f,
                IdleFps = 5.5f
            },
            new HeroSheetSpec
            {
                Key = "Nochnitsa",
                DisplayName = "Ночница",
                CellWidth = 352,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 8.5f,
                IdleFps = 4.0f
            },
            new HeroSheetSpec
            {
                Key = "Oderikha",
                DisplayName = "Обдериха",
                CellWidth = 320,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 8.5f,
                IdleFps = 5.5f
            },
            new HeroSheetSpec
            {
                Key = "OgnennyZmey",
                DisplayName = "Огненный Змей",
                CellWidth = 352,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 8.5f,
                IdleFps = 5.5f
            },
            new HeroSheetSpec
            {
                Key = "Sirin",
                DisplayName = "Сирин",
                CellWidth = 416,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 8.5f,
                IdleFps = 4.5f
            },
            new HeroSheetSpec
            {
                Key = "SoloveyRazboynik",
                DisplayName = "Соловей-Разбойник",
                CellWidth = 384,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 8.5f,
                IdleFps = 5.5f
            },
            new HeroSheetSpec
            {
                Key = "Striga",
                DisplayName = "Стрига",
                CellWidth = 352,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 8.5f,
                IdleFps = 5.5f
            },
            new HeroSheetSpec
            {
                Key = "TugarinZmeevich",
                DisplayName = "Тугарин Змеевич",
                CellWidth = 352,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 8.5f,
                IdleFps = 6.0f
            },
            new HeroSheetSpec
            {
                Key = "Upyr",
                DisplayName = "Упырь",
                CellWidth = 352,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 9.0f,
                IdleFps = 5.5f
            },
            new HeroSheetSpec
            {
                Key = "Usynya",
                DisplayName = "Усыня",
                CellWidth = 352,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 8.5f,
                IdleFps = 5.5f
            },
            new HeroSheetSpec
            {
                Key = "KhozyaykaMednoyGory",
                DisplayName = "Хозяйка Медной горы",
                CellWidth = 384,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 8.5f,
                IdleFps = 5.5f
            },
            new HeroSheetSpec
            {
                Key = "TsarDevitsa",
                DisplayName = "Царь-девица",
                CellWidth = 352,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 6.5f,
                IdleFps = 5.5f
            },
            new HeroSheetSpec
            {
                Key = "ChudoYudo",
                DisplayName = "Чудо-Юдо",
                CellWidth = 416,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 8.5f,
                IdleFps = 5.5f
            },
            new HeroSheetSpec
            {
                Key = "Chur",
                DisplayName = "Чур",
                CellWidth = 352,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 8.5f,
                IdleFps = 5.5f
            },
            new HeroSheetSpec
            {
                Key = "ChernyVsadnik",
                DisplayName = "Чёрный всадник",
                CellWidth = 352,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 8.5f,
                IdleFps = 4.0f
            },
            new HeroSheetSpec
            {
                Key = "Shishiga",
                DisplayName = "Шишига",
                CellWidth = 416,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 9.0f,
                IdleFps = 4.5f
            },
            new HeroSheetSpec
            {
                Key = "Yrka",
                DisplayName = "Ырка",
                CellWidth = 480,
                CellHeight = 512,
                BaselineFromTop = 500,
                PixelsPerUnit = 730f,
                RunFps = 8.5f,
                IdleFps = 4.5f
            }
        };

        [MenuItem("Solutio/Собрать анимации героев")]
        public static void BuildAll()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                Debug.LogError($"{LogTag} Unity ещё компилирует скрипты или импортирует ассеты. Дождитесь окончания и запустите пункт меню снова.");
                return;
            }

            if (EditorApplication.isPlaying)
            {
                Debug.LogError($"{LogTag} Выйдите из режима Play перед сборкой анимаций.");
                return;
            }

            int built = 0;
            foreach (HeroSheetSpec spec in Heroes)
            {
                if (BuildHero(spec))
                {
                    built++;
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"{LogTag} Готово: собрано героев {built} из {Heroes.Length}.");
        }

        private static bool BuildHero(HeroSheetSpec spec)
        {
            string runPath = $"{RunFolder}/{spec.Key}_Run.png";
            string idlePath = $"{IdleFolder}/{spec.Key}_Idle.png";

            List<Sprite> runFrames = ImportSheet(runPath, spec);
            if (runFrames == null || runFrames.Count == 0)
            {
                Debug.LogError($"{LogTag} {spec.DisplayName}: не найден лист бега {runPath}.");
                return false;
            }

            List<Sprite> idleFrames = null;
            bool hasIdleSheet = File.Exists(idlePath);
            if (hasIdleSheet)
            {
                idleFrames = ImportSheet(idlePath, spec);
            }

            if (idleFrames == null || idleFrames.Count == 0)
            {
                idleFrames = new List<Sprite> { runFrames[0] };
                hasIdleSheet = false;
            }

            string heroFolder = $"{AnimationsRoot}/{spec.Key}";
            EnsureFolder(heroFolder);
            EnsureFolder(PrefabsFolder);

            AnimationClip runClip = WriteClip($"{heroFolder}/{spec.Key}_Run.anim", runFrames, spec.RunFps);
            AnimationClip idleClip = WriteClip($"{heroFolder}/{spec.Key}_Idle.anim", idleFrames, spec.IdleFps);
            AnimatorController controller = WriteController($"{heroFolder}/{spec.Key}.controller", idleClip, runClip);
            WritePrefab($"{PrefabsFolder}/Hero_{spec.Key}.prefab", spec, idleFrames[0], controller);

            string idleInfo = hasIdleSheet ? $"Idle {idleFrames.Count} кадр." : "Idle — временно первый кадр Run (листа Idle нет)";
            Debug.Log($"{LogTag} {spec.DisplayName}: Run {runFrames.Count} кадр. ({spec.RunFps:0.##} к/с), {idleInfo}, ячейка {spec.CellWidth}×{spec.CellHeight}, PPU {spec.PixelsPerUnit:0}.");
            return true;
        }

        #region Import

        private static List<Sprite> ImportSheet(string path, HeroSheetSpec spec)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                return null;
            }

            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null)
            {
                return null;
            }

            int width = GetSourceWidth(importer, texture);
            int height = GetSourceHeight(importer, texture);
            if (height != spec.CellHeight || width % spec.CellWidth != 0)
            {
                Debug.LogError($"{LogTag} {path}: размер {width}×{height} не делится на ячейки {spec.CellWidth}×{spec.CellHeight}.");
                return null;
            }

            int frameCount = width / spec.CellWidth;
            string baseName = Path.GetFileNameWithoutExtension(path);

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = spec.PixelsPerUnit;
            importer.mipmapEnabled = true;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.maxTextureSize = 8192;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.isReadable = false;

            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteExtrude = 1;
            importer.SetTextureSettings(settings);

            SpriteDataProviderFactories factories = new SpriteDataProviderFactories();
            factories.Init();
            ISpriteEditorDataProvider provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();

            Dictionary<string, GUID> existingIds = new Dictionary<string, GUID>();
            foreach (SpriteRect existing in provider.GetSpriteRects())
            {
                existingIds[existing.name] = existing.spriteID;
            }

            Vector2 pivot = new Vector2(0.5f, (spec.CellHeight - spec.BaselineFromTop) / (float)spec.CellHeight);
            SpriteRect[] rects = new SpriteRect[frameCount];
            List<SpriteNameFileIdPair> pairs = new List<SpriteNameFileIdPair>(frameCount);
            for (int i = 0; i < frameCount; i++)
            {
                string frameName = $"{baseName}_{i:00}";
                GUID id = existingIds.TryGetValue(frameName, out GUID kept) ? kept : GUID.Generate();
                rects[i] = new SpriteRect
                {
                    name = frameName,
                    rect = new Rect(i * spec.CellWidth, 0f, spec.CellWidth, spec.CellHeight),
                    alignment = SpriteAlignment.Custom,
                    pivot = pivot,
                    border = Vector4.zero,
                    spriteID = id
                };
                pairs.Add(new SpriteNameFileIdPair(frameName, id));
            }

            provider.SetSpriteRects(rects);
            ISpriteNameFileIdDataProvider nameProvider = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            if (nameProvider != null)
            {
                nameProvider.SetNameFileIdPairs(pairs);
            }

            provider.Apply();
            importer.SaveAndReimport();

            List<Sprite> sprites = new List<Sprite>(frameCount);
            foreach (Object asset in AssetDatabase.LoadAllAssetRepresentationsAtPath(path))
            {
                if (asset is Sprite sprite)
                {
                    sprites.Add(sprite);
                }
            }

            sprites.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return sprites;
        }

        private static int GetSourceWidth(TextureImporter importer, Texture2D texture)
        {
            importer.GetSourceTextureWidthAndHeight(out int width, out int _);
            return width > 0 ? width : texture.width;
        }

        private static int GetSourceHeight(TextureImporter importer, Texture2D texture)
        {
            importer.GetSourceTextureWidthAndHeight(out int _, out int height);
            return height > 0 ? height : texture.height;
        }

        #endregion

        #region Animation

        private static AnimationClip WriteClip(string path, List<Sprite> frames, float fps)
        {
            AnimationClip clip = new AnimationClip { frameRate = Mathf.Max(fps, 1f) };
            EditorCurveBinding binding = EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite");

            // Лишний последний ключ держит последний кадр полную длительность перед зацикливанием.
            ObjectReferenceKeyframe[] keys = new ObjectReferenceKeyframe[frames.Count + 1];
            for (int i = 0; i < frames.Count; i++)
            {
                keys[i] = new ObjectReferenceKeyframe { time = i / fps, value = frames[i] };
            }

            keys[frames.Count] = new ObjectReferenceKeyframe { time = frames.Count / fps, value = frames[frames.Count - 1] };
            AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);

            AnimationClipSettings clipSettings = AnimationUtility.GetAnimationClipSettings(clip);
            clipSettings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, clipSettings);

            AnimationClip existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(clip, existing);
                existing.name = Path.GetFileNameWithoutExtension(path);
                Object.DestroyImmediate(clip);
                EditorUtility.SetDirty(existing);
                return existing;
            }

            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        private static AnimatorController WriteController(string path, AnimationClip idleClip, AnimationClip runClip)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            }

            foreach (AnimatorControllerParameter parameter in controller.parameters)
            {
                controller.RemoveParameter(parameter);
            }

            controller.AddParameter(HeroAnimatorView.SpeedParameter, AnimatorControllerParameterType.Float);

            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            foreach (ChildAnimatorState child in machine.states)
            {
                machine.RemoveState(child.state);
            }

            foreach (AnimatorStateTransition transition in machine.anyStateTransitions)
            {
                machine.RemoveAnyStateTransition(transition);
            }

            AnimatorState idle = machine.AddState("Idle", new Vector3(300f, 100f, 0f));
            idle.motion = idleClip;
            idle.writeDefaultValues = true;

            AnimatorState run = machine.AddState("Run", new Vector3(560f, 100f, 0f));
            run.motion = runClip;
            run.writeDefaultValues = true;

            machine.defaultState = idle;

            AddSpeedTransition(idle, run, AnimatorConditionMode.Greater);
            AddSpeedTransition(run, idle, AnimatorConditionMode.Less);

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static void AddSpeedTransition(AnimatorState from, AnimatorState to, AnimatorConditionMode mode)
        {
            AnimatorStateTransition transition = from.AddTransition(to);
            transition.hasExitTime = false;
            transition.hasFixedDuration = true;
            transition.duration = 0f;
            transition.offset = 0f;
            transition.interruptionSource = TransitionInterruptionSource.None;
            transition.AddCondition(mode, HeroAnimatorView.RunThreshold, HeroAnimatorView.SpeedParameter);
        }

        #endregion

        #region Prefab

        private static void WritePrefab(string path, HeroSheetSpec spec, Sprite firstFrame, AnimatorController controller)
        {
            GameObject root = new GameObject($"Hero_{spec.Key}");
            try
            {
                SpriteRenderer body = root.AddComponent<SpriteRenderer>();
                body.sprite = firstFrame;
                body.sortingOrder = 0;

                Animator animator = root.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                animator.updateMode = AnimatorUpdateMode.Normal;
                animator.applyRootMotion = false;

                HeroAnimatorView view = root.AddComponent<HeroAnimatorView>();
                SerializedObject serializedView = new SerializedObject(view);
                serializedView.FindProperty("body").objectReferenceValue = body;
                serializedView.FindProperty("animator").objectReferenceValue = animator;
                serializedView.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        #endregion

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
            {
                return;
            }

            string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent))
            {
                EnsureFolder(parent);
            }

            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
