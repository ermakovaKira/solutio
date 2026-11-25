using System.IO;
using Solutio.Draft;
using Solutio.Session;
using Solutio.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Solutio.EditorTools
{
    /// <summary>
    /// Сборщик интерфейса стадии драфта. Пункт меню «Solutio → Собрать DraftCanvas»:
    /// 1) генерирует процедурные спрайты (мягкое свечение, скруглённая панель, рамка, силуэт-заглушка портрета);
    /// 2) строит иерархию DraftCanvas в открытой сцене с ручной раскладкой без Layout Group
    ///    (нет пересчёта разметки во время игры — важно для 360+ FPS);
    /// 3) связывает все поля компонентов через SerializedObject и сохраняет префаб DraftCanvas.prefab;
    /// 4) назначает экземпляру в сцене ссылки на SessionConfigurator и MainMenuController.
    /// Пункт «Solutio → Перестроить сетку героев драфта» (День 15) меняет в префабе только HeroGrid:
    /// экземпляр в сцене, его ссылки (DraftController, EquipmentController, портреты) и остальная вёрстка не трогаются.
    /// Сетка — все 51 герой на одном экране, как в Dota 2: три ряда по 17 карточек (танки, керри, поддержка),
    /// без текстовых подписей ролей (роль видна по цвету ореола). Своего видеофона у канваса нет: позади драфта
    /// камера рисует подложку DraftBackdrop (видео святилища + Light2D + Bloom, «Solutio → Собрать подложку драфта»),
    /// поэтому затемнение, виньетка и тени здесь полупрозрачные и фиолетовые.
    /// </summary>
    public static class DraftCanvasBuilder
    {
        private const string SpriteFolder = "Assets/_Project/Sprites/UI/Draft";
        private const string HeroFrameArtPath = "Assets/_Project/Sprites/UI/Frames/Frame_HeroCard.png";
        private const string SlotFrameArtPath = "Assets/_Project/Sprites/UI/Frames/Frame_TeamSlot.png";
        private const string ButtonNormalArtPath = "Assets/_Project/Sprites/UI/Frames/Btn_Normal.png";
        private const string ButtonActiveArtPath = "Assets/_Project/Sprites/UI/Frames/Btn_Active.png";
        private const string PrefabFolder = "Assets/_Project/Prefabs/UI";
        private const string PrefabPath = PrefabFolder + "/DraftCanvas.prefab";
        private const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
        private const string CanvasName = "DraftCanvas";

        private const string HeroGridName = "HeroGrid";


        // Сетка под пул 17 / 17 / 17: ширина 17 × 96 + 16 × 10 = 1792 из 1920, высота 3 × 171 + 2 × 14 = 541.
        // Пропорции карточки взяты из нарисованной рамки, чтобы её не растягивать. Сетка стоит между
        // панелями команд (низ банов ~742 px от низа экрана) и панелью выбора / кнопкой выхода (верх ~176 px).
        private const int CardsPerRow = 17;
        private const float CardWidth = 96f;
        private const float CardHeight = 171f;
        private const float CardSpacing = 10f;
        // Между рядами 14 px: верхний и нижний гребни рамок соседних рядов (~7 px каждый) не сталкиваются
        private const float RowSpacing = 14f;
        private const float GridOffsetY = -83f;

        // Замеры арта Frame_HeroCard (в долях картинки 870 × 1524 до уменьшения): прямоугольник основной
        // линии рамки без шипов и поля вокруг него (шипы, гребни, свечение)
        private const float FrameArtAspect = 870f / 1524f;
        private const float FrameArtLineWidthShare = 745f / 870f;
        private const float FrameArtMarginLeftShare = 63f / 870f;
        private const float FrameArtMarginRightShare = 62f / 870f;
        private const float FrameArtMarginTopShare = 82f / 1524f;
        private const float FrameArtMarginBottomShare = 77f / 1524f;
        // Основная линия рамки отступает от края карточки на 3 px — шипы выходят за карточку лишь на ~4 px
        private const float FrameLineInset = 3f;
        // Окно рамки — ~8 px от краёв карточки: портрет и подпись живут внутри
        private const float FrameWindowInset = 8f;

        // Замеры арта Frame_TeamSlot (картинка 973 × 1272, линия рамки 887 × 1137, окно отстоит от линии на 56 / 48)
        private const float SlotArtAspect = 973f / 1272f;
        private const float SlotArtLineWidthShare = 887f / 973f;
        private const float SlotArtMarginLeftShare = 43f / 973f;
        private const float SlotArtMarginRightShare = 43f / 973f;
        private const float SlotArtMarginTopShare = 67f / 1272f;
        private const float SlotArtMarginBottomShare = 68f / 1272f;
        private const float SlotArtWindowShareX = 56f / 887f;
        private const float SlotArtWindowShareY = 48f / 1137f;

        // Кнопки Btn_Normal / Btn_Active (1012 × 210): каменное поле для надписи — по замерам плашки
        private const float ButtonArtAspect = 1012f / 210f;
        private const float ConfirmButtonHeight = 84f;
        private const float LeaveButtonHeight = 70f;
        private static readonly Vector2 ButtonLabelAnchorMin = new Vector2(0.14f, 0.25f);
        private static readonly Vector2 ButtonLabelAnchorMax = new Vector2(0.86f, 0.64f);

        private const float TeamPanelWidth = 740f;
        // Слоты — пропорции рамки Frame_TeamSlot (линия рамки 887 × 1137): 118 × 150 и 46 × 58
        private const float PickSlotWidth = 118f;
        private const float PickSlotHeight = 150f;
        private const float PickSlotFrameInset = 3f;
        private const float PickSlotStep = 143f;
        private const float BanSlotWidth = 46f;
        private const float BanSlotHeight = 58f;
        private const float BanSlotFrameInset = 2f;

        // Слои поверх подложки DraftBackdrop: достаточно тёмные для читаемости, но пропускают свет святилища
        private const float DimAlpha = 0.24f;
        private const float VignetteAlpha = 0.6f;
        private const float ShadeAlpha = 0.82f;
        private const float BanSlotStep = 66f;

        private static TMP_FontAsset _font;
        private static Sprite _glowSprite;
        private static Sprite _panelSprite;
        private static Sprite _outlineSprite;
        private static Sprite _heroFrameSprite;
        private static Sprite _slotFrameSprite;
        private static Sprite _buttonNormalSprite;
        private static Sprite _buttonActiveSprite;
        private static Sprite _silhouetteSprite;
        private static Sprite _radialSprite;
        private static Sprite _gradientSprite;
        private static Sprite _shineSprite;
        private static Sprite _lineSprite;
        private static Sprite _lineFadeRightSprite;
        private static Sprite _vignetteSprite;
        private static int _uiLayer;

        [MenuItem("Solutio/Собрать DraftCanvas")]
        public static void Build()
        {
            GameObject existing = GameObject.Find(CanvasName);
            if (existing != null)
            {
                bool replace = EditorUtility.DisplayDialog(
                    "DraftCanvas уже есть в сцене",
                    "Пересобрать DraftCanvas? Старый объект в сцене будет удалён, префаб перезаписан.",
                    "Пересобрать",
                    "Отмена");

                if (!replace)
                {
                    return;
                }

                Object.DestroyImmediate(existing);
            }

            if (!PrepareAssets())
            {
                return;
            }

            _uiLayer = LayerMask.NameToLayer("UI");

            GameObject canvasObject = BuildCanvas(out DraftViewController view);

            Directory.CreateDirectory(PrefabFolder);
            GameObject prefabInstance = PrefabUtility.SaveAsPrefabAssetAndConnect(canvasObject, PrefabPath, InteractionMode.UserAction);

            // Ссылки на объекты сцены назначаются уже экземпляру (в префаб-ассет их записать нельзя)
            SessionConfigurator configurator = FindInActiveScene<SessionConfigurator>();
            MainMenuController mainMenu = FindInActiveScene<MainMenuController>();

            DraftViewController instanceView = prefabInstance.GetComponent<DraftViewController>();
            SerializedObject viewSo = new SerializedObject(instanceView);
            viewSo.FindProperty("sessionConfigurator").objectReferenceValue = configurator;
            viewSo.FindProperty("mainMenu").objectReferenceValue = mainMenu;
            viewSo.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(instanceView);

            EditorSceneManager.MarkSceneDirty(prefabInstance.scene);
            Selection.activeGameObject = prefabInstance;

            Debug.Log($"<color=#307082>[DraftCanvasBuilder]</color> DraftCanvas собран и сохранён: {PrefabPath}. " +
                      $"SessionConfigurator: {(configurator != null ? "найден" : "НЕ найден")}, MainMenuController: {(mainMenu != null ? "найден" : "НЕ найден")}.");
        }

        /// <summary>
        /// Перестраивает содержимое префаба DraftCanvas, не трогая корень: компоненты Canvas, DraftViewController
        /// и его настройки (портреты, тайминги), экземпляр в сцене и его ссылки (DraftController, EquipmentController,
        /// SessionConfigurator, MainMenuController, DraftBackdrop) остаются прежними.
        /// </summary>
        [MenuItem("Solutio/Перестроить драфт (связи сохраняются)")]
        public static void RebuildContent()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
            {
                EditorUtility.DisplayDialog("Префаб не найден", $"Не найден {PrefabPath}. Сначала соберите его: Solutio → Собрать DraftCanvas.", "OK");
                return;
            }

            if (SceneManager.GetActiveScene().isDirty)
            {
                bool proceed = EditorUtility.DisplayDialog(
                    "В сцене есть несохранённые изменения",
                    "Префаб будет перезаписан, экземпляр в сцене обновится сам. Продолжить?",
                    "Продолжить",
                    "Отмена");

                if (!proceed)
                {
                    return;
                }
            }

            if (!PrepareAssets())
            {
                return;
            }

            _uiLayer = LayerMask.NameToLayer("UI");

            GameObject contents = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                DraftViewController view = contents.GetComponent<DraftViewController>();
                CanvasGroup rootGroup = contents.GetComponent<CanvasGroup>();
                if (view == null || rootGroup == null)
                {
                    Debug.LogError($"[DraftCanvasBuilder] В корне {PrefabPath} нет DraftViewController или CanvasGroup — драфт не перестроен.");
                    return;
                }

                RectTransform rootRect = (RectTransform)contents.transform;
                int oldChildCount = rootRect.childCount;
                for (int i = rootRect.childCount - 1; i >= 0; i--)
                {
                    Object.DestroyImmediate(rootRect.GetChild(i).gameObject);
                }

                BuildContent(rootRect, view, rootGroup);

                PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath, out bool saved);
                if (!saved)
                {
                    Debug.LogError($"[DraftCanvasBuilder] Не удалось сохранить {PrefabPath}.");
                    return;
                }

                Debug.Log($"<color=#307082>[DraftCanvasBuilder]</color> Драфт перестроен: заменено блоков {oldChildCount} → {rootRect.childCount}; " +
                          $"сетка {CardsPerRow} × 3, карточка {CardWidth:0}×{CardHeight:0}, слот пика {PickSlotWidth:0}×{PickSlotHeight:0}, " +
                          $"слот бана {BanSlotWidth:0}×{BanSlotHeight:0}, кнопки из рамок Btn_Normal / Btn_Active. Экземпляр в сцене и его ссылки сохранены.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static T FindInActiveScene<T>() where T : Component
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid())
            {
                return null;
            }

            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                T component = roots[i].GetComponentInChildren<T>(true);
                if (component != null)
                {
                    return component;
                }
            }

            return null;
        }

        #region Assets

        private static bool PrepareAssets()
        {
            // Шрифт интерфейса задается в TMP Settings (Solutio → Применить шрифты); LiberationSans — запасной.
            _font = TMP_Settings.defaultFontAsset;
            if (_font == null)
            {
                _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            }

            if (_font == null)
            {
                EditorUtility.DisplayDialog("Шрифт не найден", "Не найден LiberationSans SDF. Импортируйте TMP Essential Resources.", "OK");
                return false;
            }

            Directory.CreateDirectory(SpriteFolder);

            _glowSprite = CreateSprite("Draft_Glow.png", 128, 128, 48, GlowPixel);
            _panelSprite = CreateSprite("Draft_Panel.png", 64, 64, 16, PanelPixel);
            _outlineSprite = CreateSprite("Draft_Outline.png", 64, 64, 16, OutlinePixel);
            _silhouetteSprite = CreateSprite("Draft_Silhouette.png", 256, 320, 0, SilhouettePixel);
            _radialSprite = CreateSprite("Draft_Radial.png", 128, 128, 0, RadialPixel);
            _gradientSprite = CreateSprite("Draft_GradientV.png", 16, 128, 0, GradientPixel);
            _shineSprite = CreateSprite("Draft_Shine.png", 64, 256, 0, ShinePixel);
            _lineSprite = CreateSprite("Draft_Line.png", 256, 8, 0, LinePixel);
            _lineFadeRightSprite = CreateSprite("Draft_LineFadeRight.png", 256, 8, 0, LineFadeRightPixel);
            _vignetteSprite = CreateSprite("Draft_Vignette.png", 256, 256, 0, VignettePixel);

            _heroFrameSprite = LoadArtSprite(HeroFrameArtPath);
            _slotFrameSprite = LoadArtSprite(SlotFrameArtPath);
            _buttonNormalSprite = LoadArtSprite(ButtonNormalArtPath);
            _buttonActiveSprite = LoadArtSprite(ButtonActiveArtPath);
            if (_heroFrameSprite == null || _slotFrameSprite == null || _buttonNormalSprite == null || _buttonActiveSprite == null)
            {
                EditorUtility.DisplayDialog(
                    "Не найден арт рамок",
                    $"Положите в Assets/_Project/Sprites/UI/Frames/ файлы Frame_HeroCard.png, Frame_TeamSlot.png, Btn_Normal.png и Btn_Active.png.",
                    "OK");
                return false;
            }

            return _glowSprite != null && _panelSprite != null && _outlineSprite != null && _silhouetteSprite != null
                   && _radialSprite != null && _gradientSprite != null && _shineSprite != null
                   && _lineSprite != null && _lineFadeRightSprite != null && _vignetteSprite != null;
        }

        /// <summary>
        /// Нарисованный спрайт: прозрачность из PNG, мип-карты включены — рамка 313 × 549 выводится примерно в 105 × 184,
        /// без мип-карт уменьшение в 3 раза даёт «зернистые» тонкие линии.
        /// </summary>
        private static Sprite LoadArtSprite(string assetPath)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                return null;
            }

            bool needsReimport = importer.textureType != TextureImporterType.Sprite
                                 || importer.spriteImportMode != SpriteImportMode.Single
                                 || !importer.mipmapEnabled
                                 || !importer.alphaIsTransparency;
            if (needsReimport)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = true;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Trilinear;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.maxTextureSize = 1024;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private delegate float PixelAlpha(float x, float y, int width, int height);

        private static Sprite CreateSprite(string fileName, int width, int height, int border, PixelAlpha alphaFunction)
        {
            string assetPath = SpriteFolder + "/" + fileName;
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[width * height];

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float alpha = Mathf.Clamp01(alphaFunction(x + 0.5f, y + 0.5f, width, height));
                    pixels[y * width + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(Path.GetFullPath(assetPath), texture.EncodeToPNG());
            Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMode = (int)SpriteImportMode.Single;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteBorder = new Vector4(border, border, border, border);
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static float RoundedRectDistance(float x, float y, float centerX, float centerY, float halfWidth, float halfHeight, float radius)
        {
            float qx = Mathf.Abs(x - centerX) - (halfWidth - radius);
            float qy = Mathf.Abs(y - centerY) - (halfHeight - radius);
            float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
            float inside = Mathf.Min(Mathf.Max(qx, qy), 0f);
            return outside + inside - radius;
        }

        private static float GlowPixel(float x, float y, int width, int height)
        {
            float distance = RoundedRectDistance(x, y, width * 0.5f, height * 0.5f, 18f, 18f, 12f);
            if (distance <= 0f)
            {
                return 1f;
            }

            float falloff = 1f - Mathf.Clamp01(distance / 44f);
            return falloff * falloff;
        }

        private static float PanelPixel(float x, float y, int width, int height)
        {
            float distance = RoundedRectDistance(x, y, width * 0.5f, height * 0.5f, width * 0.5f - 1f, height * 0.5f - 1f, 12f);
            return 0.5f - distance;
        }

        private static float OutlinePixel(float x, float y, int width, int height)
        {
            const float thickness = 2.5f;
            float distance = RoundedRectDistance(x, y, width * 0.5f, height * 0.5f, width * 0.5f - 1f, height * 0.5f - 1f, 12f);
            return Mathf.Clamp01(0.5f - distance) * Mathf.Clamp01(0.5f + distance + thickness);
        }

        private static float SilhouettePixel(float x, float y, int width, int height)
        {
            Vector2 point = new Vector2(x, y);
            float centerX = width * 0.5f;

            float head = Vector2.Distance(point, new Vector2(centerX, 200f)) - 56f;

            Vector2 shoulderOffset = new Vector2((x - centerX) / 112f, (y - 20f) / 100f);
            float shoulders = (shoulderOffset.magnitude - 1f) * 100f;

            float neck = RoundedRectDistance(x, y, centerX, 128f, 26f, 30f, 8f);
            float shape = Mathf.Min(head, Mathf.Min(shoulders, neck));

            float alpha = Mathf.Clamp01(0.5f - shape / 1.5f);
            float verticalFade = Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(y / (height * 0.75f)));
            return alpha * verticalFade;
        }

        private static float RadialPixel(float x, float y, int width, int height)
        {
            float radius = Vector2.Distance(new Vector2(x, y), new Vector2(width * 0.5f, height * 0.5f)) / (width * 0.5f);
            float falloff = 1f - Mathf.Clamp01(radius);
            return falloff * falloff;
        }

        private static float GradientPixel(float x, float y, int width, int height)
        {
            float t = 1f - y / height;
            return t * t;
        }

        private static float ShinePixel(float x, float y, int width, int height)
        {
            float band = (x - width * 0.5f) / (width * 0.16f);
            float vertical = Mathf.Sin(Mathf.PI * y / height);
            return Mathf.Exp(-band * band) * vertical;
        }

        private static float LinePixel(float x, float y, int width, int height)
        {
            float horizontal = Mathf.Pow(1f - Mathf.Abs(x - width * 0.5f) / (width * 0.5f), 1.5f);
            float vertical = 1f - Mathf.Abs(y - height * 0.5f) / (height * 0.5f);
            return horizontal * vertical;
        }

        private static float LineFadeRightPixel(float x, float y, int width, int height)
        {
            float horizontal = 1f - x / width;
            float vertical = 1f - Mathf.Abs(y - height * 0.5f) / (height * 0.5f);
            return horizontal * vertical;
        }

        private static float VignettePixel(float x, float y, int width, int height)
        {
            float nx = (x / width - 0.5f) * 2f;
            float ny = (y / height - 0.5f) * 2f;
            float radius = Mathf.Sqrt(nx * nx + ny * ny) / 1.4142f;
            return Mathf.SmoothStep(0f, 0.92f, Mathf.InverseLerp(0.3f, 1f, radius));
        }

        #endregion

        #region Canvas

        private static GameObject BuildCanvas(out DraftViewController view)
        {
            GameObject root = new GameObject(CanvasName, typeof(RectTransform));
            root.layer = _uiLayer;

            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;

            CanvasScaler scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            root.AddComponent<GraphicRaycaster>();
            CanvasGroup rootGroup = root.AddComponent<CanvasGroup>();
            rootGroup.alpha = 0f;
            rootGroup.interactable = false;
            rootGroup.blocksRaycasts = false;

            view = root.AddComponent<DraftViewController>();
            RectTransform rootRect = (RectTransform)root.transform;

            BuildContent(rootRect, view, rootGroup);
            return root;
        }

        /// <summary>
        /// Всё содержимое канваса (фон, панели команд, заголовок, сетка, панель выбора, кнопка выхода)
        /// и ссылки DraftViewController на него. Общая часть полной сборки и перестройки префаба.
        /// </summary>
        private static void BuildContent(RectTransform rootRect, DraftViewController view, CanvasGroup rootGroup)
        {
            // Фон рисует камера (подложка DraftBackdrop); здесь только затемнение, перехватывающее клики по меню
            RectTransform dimRect = CreateRect("Bg_Dim", rootRect);
            Stretch(dimRect, 0f, 0f, 0f, 0f);
            Image dim = AddImage(dimRect, null, WithAlpha(DraftPalette.MysticDeep, DimAlpha));
            dim.raycastTarget = true;

            RectTransform vignetteRect = CreateRect("Bg_Vignette", rootRect);
            Stretch(vignetteRect, 0f, 0f, 0f, 0f);
            AddImage(vignetteRect, _vignetteSprite, WithAlpha(DraftPalette.MysticVignette, VignetteAlpha));

            RectTransform topShade = CreateRect("Bg_TopShade", rootRect);
            Place(topShade, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -210f), new Vector2(0f, 420f), new Vector2(0.5f, 0.5f));
            topShade.localRotation = Quaternion.Euler(0f, 0f, 180f);
            AddImage(topShade, _gradientSprite, WithAlpha(DraftPalette.MysticDeep, ShadeAlpha));

            RectTransform bottomShade = CreateRect("Bg_BottomShade", rootRect);
            Place(bottomShade, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 260f), new Vector2(0.5f, 0f));
            AddImage(bottomShade, _gradientSprite, WithAlpha(DraftPalette.MysticDeep, ShadeAlpha));

            // Верхняя полоса: команды по краям, заголовок фазы по центру
            BuildTeamPanel(rootRect, DraftSide.User, out TMP_Text userTitle, out DraftSlotView[] userPicks, out DraftSlotView[] userBans, out DraftTimerBar userTimer);
            BuildTeamPanel(rootRect, DraftSide.Ai, out TMP_Text aiTitle, out DraftSlotView[] aiPicks, out DraftSlotView[] aiBans, out DraftTimerBar aiTimer);
            BuildHeader(rootRect, out TMP_Text phaseText, out TMP_Text turnText, out Image turnGlow, out TMP_Text stepText, out TMP_Text matchInfoText);

            // Сетка героев по ролям
            BuildHeroGrid(rootRect, out DraftHeroCard[] tankCards, out DraftHeroCard[] carryCards, out DraftHeroCard[] supportCards);

            DraftSelectionPanel selectionPanel = BuildSelectionPanel(rootRect);
            Button leaveButton = BuildLeaveButton(rootRect);

            SerializedObject so = new SerializedObject(view);
            SetRef(so, "rootCanvasGroup", rootGroup);
            SetRef(so, "phaseText", phaseText);
            SetRef(so, "turnText", turnText);
            SetRef(so, "turnGlow", turnGlow);
            SetRef(so, "stepCounterText", stepText);
            SetRef(so, "matchInfoText", matchInfoText);
            SetRef(so, "userTeamTitle", userTitle);
            SetRef(so, "aiTeamTitle", aiTitle);
            SetArray(so, "tankCards", tankCards);
            SetArray(so, "carryCards", carryCards);
            SetArray(so, "supportCards", supportCards);
            SetArray(so, "userPickSlots", userPicks);
            SetArray(so, "aiPickSlots", aiPicks);
            SetArray(so, "userBanSlots", userBans);
            SetArray(so, "aiBanSlots", aiBans);
            SetRef(so, "userTimer", userTimer);
            SetRef(so, "aiTimer", aiTimer);
            SetRef(so, "selectionPanel", selectionPanel);
            SetRef(so, "leaveButton", leaveButton);
            SetRef(so, "placeholderPortrait", _silhouetteSprite);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildHeader(RectTransform parent, out TMP_Text phaseText, out TMP_Text turnText, out Image turnGlow, out TMP_Text stepText, out TMP_Text matchInfoText)
        {
            RectTransform header = CreateRect("Header", parent);
            Place(header, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(360f, 210f));

            phaseText = CreateText("Txt_Phase", header, "ФАЗА БАНОВ I", 20f, DraftPalette.TextLight, TextAlignmentOptions.Center, true);
            Place(phaseText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(360f, 30f));
            phaseText.characterSpacing = 6f;

            RectTransform turnGlowRect = CreateRect("TurnGlow", header);
            Place(turnGlowRect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(480f, 100f));
            turnGlow = AddImage(turnGlowRect, _radialSprite, WithAlpha(DraftPalette.SapphireGlow, 0.35f));

            turnText = CreateText("Txt_Turn", header, "ВАШ БАН", 40f, DraftPalette.SapphireGlow, TextAlignmentOptions.Center, true);
            Place(turnText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(360f, 56f));
            turnText.enableAutoSizing = true;
            turnText.fontSizeMin = 22f;
            turnText.fontSizeMax = 40f;
            turnText.characterSpacing = 3f;

            RectTransform ornament = CreateRect("Ornament_Line", header);
            Place(ornament, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(340f, 3f));
            AddImage(ornament, _lineSprite, WithAlpha(DraftPalette.SapphireGlow, 0.8f));

            RectTransform diamond = CreateRect("Ornament_Diamond", header);
            Place(diamond, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -95f), new Vector2(10f, 10f));
            diamond.pivot = new Vector2(0.5f, 0.5f);
            diamond.localRotation = Quaternion.Euler(0f, 0f, 45f);
            AddImage(diamond, null, DraftPalette.SapphireGlow);

            stepText = CreateText("Txt_StepCounter", header, "Ход 1 из 16", 18f, DraftPalette.Muted, TextAlignmentOptions.Center, false);
            Place(stepText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -106f), new Vector2(360f, 28f));

            matchInfoText = CreateText("Txt_MatchInfo", header, "Страж  ·  Руины Собора", 18f, DraftPalette.TextLight, TextAlignmentOptions.Center, false);
            Place(matchInfoText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(360f, 28f));
        }

        #endregion

        #region Team Panels

        private static void BuildTeamPanel(RectTransform parent, DraftSide side, out TMP_Text title, out DraftSlotView[] picks, out DraftSlotView[] bans, out DraftTimerBar timer)
        {
            bool isAi = side == DraftSide.Ai;
            float sign = isAi ? -1f : 1f;
            Vector2 corner = isAi ? new Vector2(1f, 1f) : new Vector2(0f, 1f);

            RectTransform panel = CreateRect(isAi ? "Panel_AiTeam" : "Panel_UserTeam", parent);
            Place(panel, corner, corner, new Vector2(40f * sign, -24f), new Vector2(TeamPanelWidth, 320f));

            Color sideColor = DraftPalette.GetSideGlowColor(side);
            TextAlignmentOptions alignment = isAi ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft;

            title = CreateText(isAi ? "Txt_AiTeam" : "Txt_UserTeam", panel, isAi ? "КОМАНДА ИИ" : "ВАША КОМАНДА", 24f, sideColor, alignment, true);
            Place(title.rectTransform, corner, corner, Vector2.zero, new Vector2(TeamPanelWidth, 34f));
            title.characterSpacing = 4f;

            RectTransform underline = CreateRect("Underline", panel);
            Place(underline, corner, corner, new Vector2(260f * sign, -35.5f), new Vector2(520f, 3f), new Vector2(0.5f, 0.5f));
            underline.localScale = new Vector3(sign, 1f, 1f);

            AddImage(underline, _lineFadeRightSprite, WithAlpha(sideColor, 0.9f));

            RectTransform pickRow = CreateRect("PickSlots", panel);
            Place(pickRow, corner, corner, new Vector2(0f, -42f), new Vector2(TeamPanelWidth, PickSlotHeight));

            picks = new DraftSlotView[DraftSequence.TeamSize];
            float pickOffset = (TeamPanelWidth - ((DraftSequence.TeamSize - 1) * PickSlotStep + PickSlotWidth)) * 0.5f;

            for (int i = 0; i < picks.Length; i++)
            {
                RectTransform slotRect = CreateRect($"PickSlot_{i + 1}", pickRow);
                Place(slotRect, corner, corner, new Vector2((pickOffset + i * PickSlotStep) * sign, 0f), new Vector2(PickSlotWidth, PickSlotHeight));
                picks[i] = BuildSlot(slotRect, DraftActionType.Pick, side);
            }

            timer = BuildTimer(panel, side, corner, sign);

            TMP_Text banLabel = CreateText("Txt_Bans", panel, "БАНЫ", 16f, DraftPalette.Muted, alignment, true);
            Place(banLabel.rectTransform, corner, corner, new Vector2(0f, -258f), new Vector2(80f, BanSlotHeight));
            banLabel.characterSpacing = 4f;

            RectTransform banRow = CreateRect("BanSlots", panel);
            Place(banRow, corner, corner, new Vector2(90f * sign, -258f), new Vector2(DraftSequence.BansPerSide * BanSlotStep, BanSlotHeight));

            bans = new DraftSlotView[DraftSequence.BansPerSide];
            for (int i = 0; i < bans.Length; i++)
            {
                RectTransform slotRect = CreateRect($"BanSlot_{i + 1}", banRow);
                Place(slotRect, corner, corner, new Vector2(i * BanSlotStep * sign, 0f), new Vector2(BanSlotWidth, BanSlotHeight));
                bans[i] = BuildSlot(slotRect, DraftActionType.Ban, side);
            }
        }

        /// <summary>
        /// Нарисованная рамка слота (Frame_TeamSlot): основная линия совпадает с прямоугольником слота
        /// с отступом inset, шипы выходят наружу; пропорции арта сохраняются.
        /// </summary>
        private static Image CreateSlotFrame(RectTransform parent, float width, float height, float inset, Color color)
        {
            RectTransform frameRect = CreateRect("Frame", parent);
            float frameWidth = (width - 2f * inset) / SlotArtLineWidthShare;
            float frameHeight = frameWidth / SlotArtAspect;
            Stretch(
                frameRect,
                inset - SlotArtMarginLeftShare * frameWidth,
                inset - SlotArtMarginRightShare * frameWidth,
                inset - SlotArtMarginTopShare * frameHeight,
                inset - SlotArtMarginBottomShare * frameHeight);
            Image frame = AddImage(frameRect, _slotFrameSprite, color);
            frame.type = Image.Type.Simple;
            frame.raycastTarget = false;
            return frame;
        }

        private static DraftSlotView BuildSlot(RectTransform root, DraftActionType slotType, DraftSide side)
        {
            bool isBan = slotType == DraftActionType.Ban;
            float width = isBan ? BanSlotWidth : PickSlotWidth;
            float height = isBan ? BanSlotHeight : PickSlotHeight;
            float inset = isBan ? BanSlotFrameInset : PickSlotFrameInset;
            float windowX = inset + SlotArtWindowShareX * (width - 2f * inset);
            float windowY = inset + SlotArtWindowShareY * (height - 2f * inset);
            const float namePlateHeight = 26f;

            RectTransform content = CreateRect("Content", root);
            Stretch(content, 0f, 0f, 0f, 0f);

            RectTransform glowRect = CreateRect("Glow", content);
            float slotGlow = isBan ? -18f : -26f;
            Stretch(glowRect, slotGlow, slotGlow, slotGlow, slotGlow);
            Image glow = AddImage(glowRect, _glowSprite, WithAlpha(DraftPalette.GetSideGlowColor(side), 0f));
            glow.type = Image.Type.Sliced;

            // Фон — под линией рамки, края скрыты ею
            RectTransform bodyRect = CreateRect("Body", content);
            Stretch(bodyRect, inset + 2f, inset + 2f, inset + 2f, inset + 2f);
            Image body = AddImage(bodyRect, _panelSprite, DraftPalette.MysticPanel);
            body.type = Image.Type.Sliced;
            body.raycastTarget = false;

            RectTransform portraitGroupRect = CreateRect("PortraitGroup", content);
            Stretch(portraitGroupRect, windowX, windowX, windowY, isBan ? windowY : windowY + namePlateHeight);
            CanvasGroup portraitGroup = portraitGroupRect.gameObject.AddComponent<CanvasGroup>();
            portraitGroup.alpha = 0f;

            RectTransform slotHaloRect = CreateRect("Halo", portraitGroupRect);
            Stretch(slotHaloRect, -10f, -10f, -10f, -10f);
            Image slotHalo = AddImage(slotHaloRect, _radialSprite, WithAlpha(DraftPalette.Muted, 0f));

            RectTransform portraitRect = CreateRect("Portrait", portraitGroupRect);
            Stretch(portraitRect, 0f, 0f, 0f, 0f);
            Image portrait = AddImage(portraitRect, _silhouetteSprite, Color.white);
            portrait.preserveAspect = true;

            if (!isBan)
            {
                RectTransform plateRect = CreateRect("NamePlate", content);
                Place(plateRect, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, windowY), new Vector2(-2f * windowX, namePlateHeight + 12f), new Vector2(0.5f, 0f));
                AddImage(plateRect, _gradientSprite, WithAlpha(DraftPalette.MysticDeep, 0.9f));
            }

            TMP_Text placeholder = CreateText("Txt_Placeholder", content, isBan ? "БАН" : "1", isBan ? 12f : 40f, DraftPalette.Muted, TextAlignmentOptions.Center, true);
            Stretch(placeholder.rectTransform, windowX, windowX, windowY, isBan ? windowY : windowY + namePlateHeight);

            TMP_Text nameText = null;
            if (!isBan)
            {
                nameText = CreateText("Txt_Name", content, string.Empty, 14f, DraftPalette.TextBright, TextAlignmentOptions.Center, false);
                Place(nameText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, windowY), new Vector2(-(2f * windowX + 4f), namePlateHeight), new Vector2(0.5f, 0f));
                nameText.enableAutoSizing = true;
                nameText.fontSizeMin = 10f;
                nameText.fontSizeMax = 14f;
            }

            // Перечёркивание бана — из угла в угол окна рамки
            float windowWidth = width - 2f * windowX;
            float windowHeight = height - 2f * windowY;
            Image strike = CreateStrike(
                content,
                Mathf.Sqrt(windowWidth * windowWidth + windowHeight * windowHeight),
                isBan ? 3f : 5f,
                Mathf.Atan2(windowHeight, windowWidth) * Mathf.Rad2Deg);

            Image frame = CreateSlotFrame(content, width, height, inset, DraftPalette.FrameArtDim);

            DraftSlotView slot = root.gameObject.AddComponent<DraftSlotView>();
            SerializedObject so = new SerializedObject(slot);
            so.FindProperty("slotType").enumValueIndex = (int)slotType;
            SetRef(so, "content", content);
            SetRef(so, "glow", glow);
            SetRef(so, "frame", frame);
            SetRef(so, "portraitGroup", portraitGroup);
            SetRef(so, "halo", slotHalo);
            SetRef(so, "portrait", portrait);
            SetRef(so, "placeholderText", placeholder);
            SetRef(so, "nameText", nameText);
            SetRef(so, "banStrike", strike);
            so.ApplyModifiedPropertiesWithoutUndo();

            return slot;
        }

        private static DraftTimerBar BuildTimer(RectTransform panel, DraftSide side, Vector2 corner, float sign)
        {
            bool isAi = side == DraftSide.Ai;

            RectTransform root = CreateRect(isAi ? "TimerBar_Ai" : "TimerBar_User", panel);
            Place(root, corner, corner, new Vector2(0f, -204f), new Vector2(TeamPanelWidth, 46f));
            CanvasGroup group = root.gameObject.AddComponent<CanvasGroup>();

            TMP_Text seconds = CreateText("Txt_Seconds", root, "30", 34f, DraftPalette.SapphireGlow, TextAlignmentOptions.Center, true);
            Place(seconds.rectTransform, corner, corner, Vector2.zero, new Vector2(64f, 46f));

            RectTransform turnTrack = CreateRect("TurnTrack", root);
            Place(turnTrack, corner, corner, new Vector2(76f * sign, -8f), new Vector2(520f, 16f));
            Image turnTrackImage = AddImage(turnTrack, _panelSprite, DraftPalette.Obsidian);
            turnTrackImage.type = Image.Type.Sliced;
            turnTrackImage.raycastTarget = false;

            RectTransform glowRect = CreateRect("TurnFillGlow", turnTrack);
            Stretch(glowRect, -3f, -3f, -3f, -3f);
            Image turnFillGlowImage = AddImage(glowRect, null, WithAlpha(DraftPalette.SapphireGlow, 0.3f));
            ConfigureFill(turnFillGlowImage, isAi);

            RectTransform fillRect = CreateRect("TurnFill", turnTrack);
            Stretch(fillRect, 2f, 2f, 2f, 2f);
            Image turnFill = AddImage(fillRect, null, DraftPalette.SapphireGlow);
            ConfigureFill(turnFill, isAi);

            RectTransform reserveTrack = CreateRect("ReserveTrack", root);
            Place(reserveTrack, corner, corner, new Vector2(76f * sign, -32f), new Vector2(520f, 6f));
            Image reserveTrackImage = AddImage(reserveTrack, null, DraftPalette.Obsidian);
            reserveTrackImage.raycastTarget = false;

            RectTransform reserveRect = CreateRect("ReserveFill", reserveTrack);
            Stretch(reserveRect, 0f, 0f, 0f, 0f);
            Image reserveFill = AddImage(reserveRect, null, DraftPalette.Reserve);
            ConfigureFill(reserveFill, isAi);

            TMP_Text reserveText = CreateText("Txt_Reserve", root, "ЗАПАС 1:00", 16f, DraftPalette.Reserve, isAi ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.MidlineRight, false);
            Place(reserveText.rectTransform, corner, corner, new Vector2(606f * sign, 0f), new Vector2(134f, 46f));

            DraftTimerBar timer = root.gameObject.AddComponent<DraftTimerBar>();
            SerializedObject so = new SerializedObject(timer);
            SetRef(so, "canvasGroup", group);
            SetRef(so, "turnFill", turnFill);
            SetRef(so, "turnFillGlow", turnFillGlowImage);
            SetRef(so, "reserveFill", reserveFill);
            SetRef(so, "secondsText", seconds);
            SetRef(so, "reserveText", reserveText);
            SetRef(so, "pulseTarget", seconds.rectTransform);
            so.ApplyModifiedPropertiesWithoutUndo();

            return timer;
        }

        private static void ConfigureFill(Image image, bool fromRight)
        {
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Horizontal;
            image.fillOrigin = fromRight ? (int)Image.OriginHorizontal.Right : (int)Image.OriginHorizontal.Left;
            image.fillAmount = 1f;
            image.raycastTarget = false;
        }

        #endregion

        #region Hero Grid

        private static RectTransform BuildHeroGrid(RectTransform rootRect, out DraftHeroCard[] tankCards, out DraftHeroCard[] carryCards, out DraftHeroCard[] supportCards)
        {
            RectTransform gridRect = CreateRect(HeroGridName, rootRect);
            float gridWidth = CardsPerRow * CardWidth + (CardsPerRow - 1) * CardSpacing;
            float gridHeight = 3f * CardHeight + 2f * RowSpacing;
            Place(gridRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, GridOffsetY), new Vector2(gridWidth, gridHeight));

            tankCards = BuildRow(gridRect, 0, "Tank", DraftPalette.RoleTank);
            carryCards = BuildRow(gridRect, 1, "Carry", DraftPalette.RoleCarry);
            supportCards = BuildRow(gridRect, 2, "Support", DraftPalette.RoleSupport);
            return gridRect;
        }

        private static DraftHeroCard[] BuildRow(RectTransform grid, int rowIndex, string roleKey, Color roleColor)
        {
            Vector2 topLeft = new Vector2(0f, 1f);
            float rowY = -rowIndex * (CardHeight + RowSpacing);

            // Подписи ролей не выводятся: роль читается по цвету ореола и полосы карточки,
            // а освободившаяся высота отдана карточкам (крупнее портрет и имя)
            RectTransform row = CreateRect($"Row_{roleKey}", grid);
            Place(row, topLeft, topLeft, new Vector2(0f, rowY), new Vector2(grid.sizeDelta.x, CardHeight));

            DraftHeroCard[] cards = new DraftHeroCard[CardsPerRow];
            for (int i = 0; i < CardsPerRow; i++)
            {
                RectTransform cardRect = CreateRect($"Card_{roleKey}_{i + 1}", row);
                Place(cardRect, topLeft, topLeft, new Vector2(i * (CardWidth + CardSpacing), 0f), new Vector2(CardWidth, CardHeight));
                cards[i] = BuildCard(cardRect, roleColor);
            }

            return cards;
        }

        private static DraftHeroCard BuildCard(RectTransform root, Color roleColor)
        {
            CanvasGroup group = root.gameObject.AddComponent<CanvasGroup>();

            RectTransform content = CreateRect("Content", root);
            Stretch(content, 0f, 0f, 0f, 0f);

            // Мягкий ореол вокруг рамки: фиолетовый у доступного героя, цвет хода при наведении
            RectTransform glowRect = CreateRect("Glow", content);
            Stretch(glowRect, -14f, -14f, -14f, -14f);
            Image glow = AddImage(glowRect, _glowSprite, WithAlpha(DraftPalette.FrameArtGlow, 0f));
            glow.type = Image.Type.Sliced;

            // Фон — под линией рамки, его края скрыты рамкой
            RectTransform bodyRect = CreateRect("Body", content);
            Stretch(bodyRect, FrameLineInset + 2f, FrameLineInset + 2f, FrameLineInset + 2f, FrameLineInset + 2f);
            Image body = AddImage(bodyRect, _panelSprite, DraftPalette.MysticPanel);
            body.type = Image.Type.Sliced;
            body.raycastTarget = true;

            // Всё, что внутри карточки, обрезается по окну рамки (RectMask2D — без стенсил-буфера)
            RectTransform clip = CreateRect("Clip", content);
            Stretch(clip, FrameWindowInset, FrameWindowInset, FrameWindowInset, FrameWindowInset);
            clip.gameObject.AddComponent<RectMask2D>();

            RectTransform haloRect = CreateRect("Halo", clip);
            Place(haloRect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 8f), new Vector2(150f, 150f), new Vector2(0.5f, 1f));
            Image halo = AddImage(haloRect, _radialSprite, WithAlpha(roleColor, 0.35f));

            RectTransform portraitRect = CreateRect("Portrait", clip);
            Stretch(portraitRect, 0f, 0f, 2f, 36f);
            Image portrait = AddImage(portraitRect, _silhouetteSprite, roleColor);
            portrait.preserveAspect = true;

            RectTransform plateRect = CreateRect("NamePlate", clip);
            Place(plateRect, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 60f), new Vector2(0.5f, 0f));
            AddImage(plateRect, _gradientSprite, WithAlpha(DraftPalette.MysticDeep, 0.94f));

            RectTransform shadeRect = CreateRect("Shade", clip);
            Stretch(shadeRect, 0f, 0f, 0f, 0f);
            Image shade = AddImage(shadeRect, null, WithAlpha(Color.black, 0f));

            RectTransform shineRect = CreateRect("Shine", clip);
            Place(shineRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-CardWidth, 0f), new Vector2(34f, 220f));
            shineRect.localRotation = Quaternion.Euler(0f, 0f, -20f);
            Image shineImage = AddImage(shineRect, _shineSprite, WithAlpha(Color.white, 0f));

            RectTransform stripeRect = CreateRect("RoleStripe", content);
            Place(stripeRect, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -(FrameWindowInset + 2f)), new Vector2(-40f, 3f), new Vector2(0.5f, 1f));
            AddImage(stripeRect, _lineSprite, roleColor);

            // Перечёркивание бана — по диагонали окна рамки и внутри маски Clip, чтобы не вылезало за карточку
            float windowWidth = CardWidth - 2f * FrameWindowInset;
            float windowHeight = CardHeight - 2f * FrameWindowInset;
            float strikeAngle = Mathf.Atan2(windowHeight, windowWidth) * Mathf.Rad2Deg;
            float strikeLength = Mathf.Sqrt(windowWidth * windowWidth + windowHeight * windowHeight);
            Image strike = CreateStrike(clip, strikeLength, 4f, strikeAngle);

            RectTransform overlayRect = CreateRect("StateOverlay", content);
            Place(overlayRect, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 50f), new Vector2(-(FrameWindowInset * 2f + 6f), 20f), new Vector2(0.5f, 0f));
            CanvasGroup overlay = overlayRect.gameObject.AddComponent<CanvasGroup>();
            overlay.alpha = 0f;
            Image overlayBackground = AddImage(overlayRect, _panelSprite, WithAlpha(DraftPalette.Sapphire, 0.92f));
            overlayBackground.type = Image.Type.Sliced;

            TMP_Text stateText = CreateText("Txt_State", overlayRect, "ВЫ", 11f, DraftPalette.TextBright, TextAlignmentOptions.Center, true);
            Stretch(stateText.rectTransform, 0f, 0f, 0f, 0f);
            stateText.characterSpacing = 4f;

            // Длинные имена («Хозяйка Медной горы») переносятся на вторую строку и при необходимости ужимаются
            TMP_Text nameText = CreateText("Txt_Name", content, "Hero", 15f, DraftPalette.TextBright, TextAlignmentOptions.Bottom, true);
            Place(nameText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, FrameWindowInset + 1f), new Vector2(-(FrameWindowInset * 2f + 2f), 38f), new Vector2(0.5f, 0f));
            nameText.textWrappingMode = TextWrappingModes.Normal;
            nameText.lineSpacing = -12f;
            nameText.enableAutoSizing = true;
            nameText.fontSizeMin = 11f;
            nameText.fontSizeMax = 15f;

            // Нарисованная рамка: основная линия совпадает с карточкой (отступ FrameLineInset),
            // шипы и гребни выходят наружу; пропорции арта сохраняются
            RectTransform frameRect = CreateRect("Frame", content);
            float frameWidth = (CardWidth - 2f * FrameLineInset) / FrameArtLineWidthShare;
            float frameHeight = frameWidth / FrameArtAspect;
            Stretch(
                frameRect,
                FrameLineInset - FrameArtMarginLeftShare * frameWidth,
                FrameLineInset - FrameArtMarginRightShare * frameWidth,
                FrameLineInset - FrameArtMarginTopShare * frameHeight,
                FrameLineInset - FrameArtMarginBottomShare * frameHeight);
            Image frame = AddImage(frameRect, _heroFrameSprite, DraftPalette.FrameArtIdle);
            frame.type = Image.Type.Simple;

            DraftHeroCard card = root.gameObject.AddComponent<DraftHeroCard>();
            SerializedObject so = new SerializedObject(card);
            SetRef(so, "canvasGroup", group);
            SetRef(so, "content", content);
            SetRef(so, "glow", glow);
            SetRef(so, "frame", frame);
            SetRef(so, "halo", halo);
            SetRef(so, "portrait", portrait);
            SetRef(so, "roleStripe", stripeRect.GetComponent<Image>());
            SetRef(so, "shade", shade);
            SetRef(so, "shine", shineRect);
            SetRef(so, "shineImage", shineImage);
            SetRef(so, "nameText", nameText);
            SetRef(so, "stateOverlay", overlay);
            SetRef(so, "stateOverlayBackground", overlayBackground);
            SetRef(so, "stateText", stateText);
            SetRef(so, "banStrike", strike);
            so.ApplyModifiedPropertiesWithoutUndo();

            return card;
        }

        #endregion

        #region Bottom

        private static DraftSelectionPanel BuildSelectionPanel(RectTransform parent)
        {
            RectTransform root = CreateRect("SelectionPanel", parent);
            Place(root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(980f, 150f), new Vector2(0.5f, 0f));
            CanvasGroup group = root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;

            Image background = AddImage(root, _panelSprite, WithAlpha(DraftPalette.PanelLight, 0.95f));
            background.type = Image.Type.Sliced;

            RectTransform borderRect = CreateRect("Frame", root);
            Stretch(borderRect, 0f, 0f, 0f, 0f);
            Image border = AddImage(borderRect, _outlineSprite, DraftPalette.Sapphire);
            border.type = Image.Type.Sliced;
            border.raycastTarget = false;

            // Портрет выбранного героя — в той же рамке, что и слоты команд (100 × 126 — пропорции рамки)
            const float holderWidth = 100f;
            const float holderHeight = 126f;
            const float holderInset = 3f;
            float holderWindowX = holderInset + SlotArtWindowShareX * (holderWidth - 2f * holderInset);
            float holderWindowY = holderInset + SlotArtWindowShareY * (holderHeight - 2f * holderInset);

            Vector2 leftCenter = new Vector2(0f, 0.5f);
            RectTransform holder = CreateRect("PortraitHolder", root);
            Place(holder, leftCenter, leftCenter, new Vector2(22f, 0f), new Vector2(holderWidth, holderHeight), leftCenter);

            RectTransform selHaloRect = CreateRect("Halo", holder);
            Stretch(selHaloRect, -20f, -20f, -20f, -20f);
            Image selHalo = AddImage(selHaloRect, _radialSprite, WithAlpha(DraftPalette.RoleTank, 0.55f));

            RectTransform portraitRect = CreateRect("Portrait", holder);
            Stretch(portraitRect, holderWindowX, holderWindowX, holderWindowY, holderWindowY);
            Image portrait = AddImage(portraitRect, _silhouetteSprite, Color.white);
            portrait.preserveAspect = true;

            Image portraitFrame = CreateSlotFrame(holder, holderWidth, holderHeight, holderInset, DraftPalette.FrameArtIdle);
            portraitFrame.gameObject.name = "PortraitFrame";

            Vector2 topLeft = new Vector2(0f, 1f);
            TMP_Text nameText = CreateText("Txt_SelName", root, "Hero", 30f, DraftPalette.TextBright, TextAlignmentOptions.MidlineLeft, true);
            Place(nameText.rectTransform, topLeft, topLeft, new Vector2(146f, -16f), new Vector2(400f, 40f));

            TMP_Text roleText = CreateText("Txt_SelRole", root, "Танк", 20f, DraftPalette.RoleTank, TextAlignmentOptions.MidlineLeft, true);
            Place(roleText.rectTransform, topLeft, topLeft, new Vector2(146f, -58f), new Vector2(400f, 30f));

            TMP_Text statsText = CreateText("Txt_SelStats", root, "Атака 0   ·   Броня 0   ·   Здоровье 0", 20f, DraftPalette.TextLight, TextAlignmentOptions.MidlineLeft, false);
            Place(statsText.rectTransform, topLeft, topLeft, new Vector2(146f, -96f), new Vector2(400f, 30f));
            statsText.enableAutoSizing = true;
            statsText.fontSizeMin = 16f;
            statsText.fontSizeMax = 20f;

            Vector2 rightCenter = new Vector2(1f, 0.5f);
            float confirmWidth = ConfirmButtonHeight * ButtonArtAspect;
            RectTransform confirmGlowRect = CreateRect("ConfirmGlow", root);
            Place(confirmGlowRect, rightCenter, rightCenter, new Vector2(2f, 0f), new Vector2(confirmWidth + 20f, ConfirmButtonHeight - 4f), rightCenter);
            Image confirmGlow = AddImage(confirmGlowRect, _glowSprite, WithAlpha(DraftPalette.SapphireGlow, 0.25f));
            confirmGlow.type = Image.Type.Sliced;

            Button button = CreateArtButton(
                root,
                "Btn_Confirm",
                rightCenter,
                new Vector2(-16f, 0f),
                ConfirmButtonHeight,
                "Txt_Confirm",
                "ВЫБРАТЬ",
                26f,
                DraftPalette.TextBright,
                out Image buttonImage,
                out Image buttonHover,
                out TMP_Text confirmLabel);

            DraftSelectionPanel panel = root.gameObject.AddComponent<DraftSelectionPanel>();
            SerializedObject so = new SerializedObject(panel);
            SetRef(so, "canvasGroup", group);
            SetRef(so, "halo", selHalo);
            SetRef(so, "portrait", portrait);
            SetRef(so, "portraitFrame", portraitFrame);
            SetRef(so, "nameText", nameText);
            SetRef(so, "roleText", roleText);
            SetRef(so, "statsText", statsText);
            SetRef(so, "confirmButton", button);
            SetRef(so, "confirmButtonImage", buttonImage);
            SetRef(so, "confirmButtonHover", buttonHover);
            SetRef(so, "confirmLabel", confirmLabel);
            SetRef(so, "confirmGlow", confirmGlow);
            so.ApplyModifiedPropertiesWithoutUndo();

            return panel;
        }

        private static Button BuildLeaveButton(RectTransform parent)
        {
            return CreateArtButton(
                parent,
                "Btn_Leave",
                Vector2.zero,
                new Vector2(40f, 112f),
                LeaveButtonHeight,
                "Txt_Leave",
                "ПОКИНУТЬ ДРАФТ",
                17f,
                DraftPalette.TextLight,
                out _,
                out _,
                out _);
        }

        /// <summary>
        /// Кнопка из нарисованных рамок: в покое Btn_Normal, при наведении поверх плавно проявляется светящаяся
        /// Btn_Active (стандартный переход Button ColorTint по альфе слоя Hover, без своего скрипта).
        /// Надпись — в каменном поле плашки. Пропорции арта сохраняются: ширина = высота × ButtonArtAspect.
        /// </summary>
        private static Button CreateArtButton(
            RectTransform parent,
            string objectName,
            Vector2 anchorAndPivot,
            Vector2 position,
            float height,
            string labelName,
            string labelText,
            float fontSize,
            Color labelColor,
            out Image baseImage,
            out Image hoverImage,
            out TMP_Text label)
        {
            RectTransform buttonRect = CreateRect(objectName, parent);
            Place(buttonRect, anchorAndPivot, anchorAndPivot, position, new Vector2(height * ButtonArtAspect, height), anchorAndPivot);

            baseImage = AddImage(buttonRect, _buttonNormalSprite, DraftPalette.FrameArtIdle);
            baseImage.type = Image.Type.Simple;
            baseImage.raycastTarget = true;

            RectTransform hoverRect = CreateRect("Hover", buttonRect);
            Stretch(hoverRect, 0f, 0f, 0f, 0f);
            hoverImage = AddImage(hoverRect, _buttonActiveSprite, DraftPalette.FrameArtIdle);
            hoverImage.type = Image.Type.Simple;
            hoverImage.raycastTarget = false;

            Button button = buttonRect.gameObject.AddComponent<Button>();
            button.targetGraphic = hoverImage;
            button.transition = Selectable.Transition.ColorTint;
            button.colors = CreateArtButtonColors();

            label = CreateText(labelName, buttonRect, labelText, fontSize, labelColor, TextAlignmentOptions.Center, true);
            RectTransform labelRect = label.rectTransform;
            labelRect.anchorMin = ButtonLabelAnchorMin;
            labelRect.anchorMax = ButtonLabelAnchorMax;
            labelRect.pivot = new Vector2(0.5f, 0.5f);
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;
            label.characterSpacing = 3f;
            label.enableAutoSizing = true;
            label.fontSizeMin = fontSize * 0.7f;
            label.fontSizeMax = fontSize;

            return button;
        }

        /// <summary>
        /// Переход для слоя Hover: в покое и после клика он прозрачен, при наведении и нажатии виден.
        /// </summary>
        private static ColorBlock CreateArtButtonColors()
        {
            ColorBlock colors = ColorBlock.defaultColorBlock;
            colors.normalColor = new Color(1f, 1f, 1f, 0f);
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(0.8f, 0.8f, 0.85f, 1f);
            colors.selectedColor = new Color(1f, 1f, 1f, 0f);
            colors.disabledColor = new Color(1f, 1f, 1f, 0f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.15f;
            return colors;
        }

        #endregion

        #region Helpers

        private static RectTransform CreateRect(string objectName, Transform parent)
        {
            GameObject gameObject = new GameObject(objectName, typeof(RectTransform));
            gameObject.layer = _uiLayer;
            RectTransform rect = (RectTransform)gameObject.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static void Place(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPosition, Vector2 sizeDelta)
        {
            Place(rect, anchorMin, anchorMax, anchoredPosition, sizeDelta, anchorMin == anchorMax ? anchorMin : new Vector2(0.5f, 0.5f));
        }

        private static void Place(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPosition, Vector2 sizeDelta, Vector2 pivot)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.sizeDelta = sizeDelta;
            rect.anchoredPosition = anchoredPosition;
        }

        private static void Stretch(RectTransform rect, float left, float right, float top, float bottom)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        private static Image AddImage(RectTransform rect, Sprite sprite, Color color)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Image CreateStrike(RectTransform parent, float length, float thickness, float angleDegrees = 50f)
        {
            RectTransform strikeRect = CreateRect("BanStrike", parent);
            Place(strikeRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(length, thickness));
            strikeRect.localRotation = Quaternion.Euler(0f, 0f, angleDegrees);
            Image strike = AddImage(strikeRect, null, DraftPalette.Critical);
            strike.enabled = false;
            return strike;
        }

        private static TMP_Text CreateText(string objectName, RectTransform parent, string text, float size, Color color, TextAlignmentOptions alignment, bool bold)
        {
            RectTransform rect = CreateRect(objectName, parent);
            TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = _font;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;
            return label;
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        private static void SetRef(SerializedObject so, string propertyName, Object value)
        {
            SerializedProperty property = so.FindProperty(propertyName);
            if (property == null)
            {
                Debug.LogError($"[DraftCanvasBuilder] Поле «{propertyName}» не найдено у {so.targetObject.GetType().Name}.");
                return;
            }

            property.objectReferenceValue = value;
        }

        private static void SetArray<T>(SerializedObject so, string propertyName, T[] values) where T : Object
        {
            SerializedProperty property = so.FindProperty(propertyName);
            if (property == null)
            {
                Debug.LogError($"[DraftCanvasBuilder] Массив «{propertyName}» не найден у {so.targetObject.GetType().Name}.");
                return;
            }

            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
        }

        #endregion
    }
}
