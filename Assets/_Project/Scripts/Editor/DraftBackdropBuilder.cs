using System.IO;
using Solutio.Battle;
using Solutio.Draft;
using Solutio.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

namespace Solutio.EditorTools
{
    /// <summary>
    /// Сборщик подложки экрана драфта. Пункт меню «Solutio → Собрать подложку драфта» (сцена MainMenu):
    /// 1) готовит ассеты в Data/Draft: прямоугольник с белыми вершинными цветами, материал Sprite-Lit-Default
    ///    с кадром-постером, профиль постобработки VP_Draft (Bloom);
    /// 2) строит в сцене объект DraftBackdrop: видео святилища (VideoPlayer → MaterialOverride → _MainTex),
    ///    глобальный Light2D, две заливки сторон (сапфир — пользователь, кровь — ИИ) и 16 точечных Light2D
    ///    на кристаллах, свечах и жаровне (координаты сняты с кадра фона), Volume с Bloom, BattleLightAnimator;
    /// 3) связывает DraftBackdropController с объектами сцены (DraftCanvas, камера меню, видеофон меню).
    /// Ссылки на сцену хранит обычный объект сцены, а не префаб (правило 15).
    /// </summary>
    public static class DraftBackdropBuilder
    {
        private const string RootName = "DraftBackdrop";
        private const string MenuSceneName = "MainMenu";
        private const string VideoPath = "Assets/_Project/Video/Bg_Draft_Sanctuary.mp4";
        private const string PosterPath = "Assets/_Project/Sprites/UI/Backgrounds/Bg_Draft_Sanctuary.png";
        private const string DataFolder = "Assets/_Project/Data/Draft";
        private const string MeshPath = DataFolder + "/Mesh_DraftBackdropQuad.asset";
        private const string MaterialPath = DataFolder + "/Mat_DraftBackdrop.mat";
        private const string VolumeProfilePath = DataFolder + "/VP_Draft.asset";
        private const string LitShaderName = "Universal Render Pipeline/2D/Sprite-Lit-Default";
        private const int BackdropSortingOrder = -1000;

        private enum LightKind
        {
            Crystal,
            Candle,
            Fire
        }

        private readonly struct PointSpec
        {
            public readonly string Name;
            public readonly float X;
            public readonly float Y;
            public readonly LightKind Kind;
            public readonly Color Color;

            public PointSpec(string name, float xPercent, float yPercent, LightKind kind, string hexColor)
            {
                Name = name;
                X = xPercent / 100f;
                Y = yPercent / 100f;
                Kind = kind;
                Color = ParseColor(hexColor);
            }
        }

        // Координаты в процентах кадра (0;0 — левый верхний угол), сняты с Twilight_Ritual_Hall_of_Crystals.png
        private static readonly PointSpec[] Points =
        {
            new PointSpec("L1_Crystal", 3f, 34f, LightKind.Crystal, "#5A6BFF"),
            new PointSpec("L2_Candles", 9.5f, 46f, LightKind.Candle, "#FFB060"),
            new PointSpec("L3_Crystal", 9f, 64f, LightKind.Crystal, "#8A5BFF"),
            new PointSpec("L4_Candles", 18.5f, 57f, LightKind.Candle, "#FFB060"),
            new PointSpec("L5_Crystal", 20f, 27f, LightKind.Crystal, "#4F6BFF"),
            new PointSpec("L6_Crystal", 28.5f, 40f, LightKind.Crystal, "#9A5BFF"),
            new PointSpec("L7_Crystal", 8f, 90f, LightKind.Crystal, "#8B4BFF"),
            new PointSpec("R1_Crystal", 77f, 36f, LightKind.Crystal, "#E040C0"),
            new PointSpec("R2_Brazier", 78.5f, 55f, LightKind.Fire, "#FF5A28"),
            new PointSpec("R3_Candles", 89.5f, 47f, LightKind.Candle, "#FFB060"),
            new PointSpec("R4_Crystal", 96.5f, 47f, LightKind.Crystal, "#FF3FA0"),
            new PointSpec("R5_Crystal", 92.5f, 64f, LightKind.Crystal, "#C050FF"),
            new PointSpec("R6_Candles", 88.5f, 66f, LightKind.Candle, "#FFB060"),
            new PointSpec("R7_Crystal", 95f, 88f, LightKind.Crystal, "#A050FF"),
            new PointSpec("R8_Crystal", 70f, 40f, LightKind.Crystal, "#9A50E0"),
            new PointSpec("R9_Candles", 67f, 47f, LightKind.Candle, "#FFB060")
        };

        [MenuItem("Solutio/Собрать подложку драфта")]
        public static void Build()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.name != MenuSceneName)
            {
                EditorUtility.DisplayDialog("Не та сцена", $"Откройте сцену {MenuSceneName}.unity — подложка строится в ней.", "OK");
                return;
            }

            VideoClip clip = AssetDatabase.LoadAssetAtPath<VideoClip>(VideoPath);
            if (clip == null)
            {
                EditorUtility.DisplayDialog("Видео не найдено", $"Положите ролик в {VideoPath}.", "OK");
                return;
            }

            Texture2D poster = PreparePoster();
            if (poster == null)
            {
                EditorUtility.DisplayDialog("Постер не найден", $"Положите кадр фона в {PosterPath}.", "OK");
                return;
            }

            Shader litShader = Shader.Find(LitShaderName);
            if (litShader == null)
            {
                EditorUtility.DisplayDialog("Нет шейдера URP 2D", $"Не найден шейдер «{LitShaderName}». Проверьте URP: Solutio → Настроить URP 2D.", "OK");
                return;
            }

            DraftViewController draftView = FindInScene<DraftViewController>(scene);
            if (draftView == null)
            {
                EditorUtility.DisplayDialog("Нет DraftCanvas", "В сцене не найден DraftViewController (экземпляр DraftCanvas).", "OK");
                return;
            }

            Camera camera = FindMenuCamera(scene);
            if (camera == null)
            {
                EditorUtility.DisplayDialog("Нет камеры", "В сцене не найдена камера меню.", "OK");
                return;
            }

            GameObject existing = FindRoot(scene, RootName);
            if (existing != null)
            {
                bool replace = EditorUtility.DisplayDialog(
                    "DraftBackdrop уже есть в сцене",
                    "Пересобрать подложку драфта? Старый объект будет удалён.",
                    "Пересобрать",
                    "Отмена");

                if (!replace)
                {
                    return;
                }

                Object.DestroyImmediate(existing);
            }

            Directory.CreateDirectory(DataFolder);
            Mesh quadMesh = PrepareQuadMesh();
            Material material = PrepareMaterial(litShader, poster);
            VolumeProfile profile = CreateVolumeProfile();
            AssetDatabase.SaveAssets();

            MainMenuController mainMenu = FindInScene<MainMenuController>(scene);
            VideoPlayer menuVideo = mainMenu != null ? mainMenu.GetComponentInChildren<VideoPlayer>(true) : null;

            DraftBackdropController controller = BuildSceneObject(scene, camera, draftView, menuVideo, clip, quadMesh, material, profile, out int lightCount);

            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = controller.gameObject;

            Debug.Log($"<color=#9B59D0>[DraftBackdropBuilder]</color> Подложка драфта собрана: видео {clip.width}×{clip.height}, {clip.length:0.00} с; " +
                      $"источников света {lightCount}; камера «{camera.name}»; видеофон меню {(menuVideo != null ? "найден" : "НЕ найден (пауза меню отключена)")}. Сохраните сцену (Ctrl+S).");
        }

        #region Assets

        private static Texture2D PreparePoster()
        {
            TextureImporter importer = AssetImporter.GetAtPath(PosterPath) as TextureImporter;
            if (importer == null)
            {
                return null;
            }

            bool changed = importer.textureType != TextureImporterType.Default
                           || importer.mipmapEnabled
                           || importer.wrapMode != TextureWrapMode.Clamp
                           || importer.maxTextureSize != 2048;
            if (changed)
            {
                importer.textureType = TextureImporterType.Default;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.sRGBTexture = true;
                importer.maxTextureSize = 2048;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(PosterPath);
        }

        /// <summary>
        /// Прямоугольник 1×1 с белыми вершинными цветами: шейдер Sprite-Lit умножает текстуру на цвет вершины,
        /// у встроенного Quad вершинных цветов нет.
        /// </summary>
        private static Mesh PrepareQuadMesh()
        {
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
            bool isNew = mesh == null;
            if (isNew)
            {
                mesh = new Mesh { name = "DraftBackdropQuad" };
            }

            mesh.Clear();
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(0.5f, -0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f)
            };
            mesh.colors32 = new[]
            {
                new Color32(255, 255, 255, 255),
                new Color32(255, 255, 255, 255),
                new Color32(255, 255, 255, 255),
                new Color32(255, 255, 255, 255)
            };
            mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.RecalculateBounds();

            if (isNew)
            {
                AssetDatabase.CreateAsset(mesh, MeshPath);
            }
            else
            {
                EditorUtility.SetDirty(mesh);
            }

            return mesh;
        }

        private static Material PrepareMaterial(Shader litShader, Texture2D poster)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(litShader) { name = "Mat_DraftBackdrop" };
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            else
            {
                material.shader = litShader;
            }

            // Постер виден, пока видео готовится; затем VideoPlayer подменяет _MainTex кадрами ролика
            material.SetTexture("_MainTex", poster);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static VolumeProfile CreateVolumeProfile()
        {
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath) != null)
            {
                AssetDatabase.DeleteAsset(VolumeProfilePath);
            }

            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);

            Bloom bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(1.35f);
            bloom.threshold.Override(0.8f);
            bloom.scatter.Override(0.7f);
            bloom.tint.Override(new Color(0.9f, 0.8f, 1f, 1f));
            bloom.highQualityFiltering.Override(false);
            bloom.name = "Bloom";
            AssetDatabase.AddObjectToAsset(bloom, profile);

            EditorUtility.SetDirty(profile);
            return profile;
        }

        #endregion

        #region Scene

        private static DraftBackdropController BuildSceneObject(
            Scene scene,
            Camera camera,
            DraftViewController draftView,
            VideoPlayer menuVideo,
            VideoClip clip,
            Mesh quadMesh,
            Material material,
            VolumeProfile profile,
            out int lightCount)
        {
            GameObject root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            Vector3 cameraPosition = camera.transform.position;
            root.transform.position = new Vector3(cameraPosition.x, cameraPosition.y, 0f);

            // Кадр видео
            GameObject quadObject = new GameObject("Backdrop_Video");
            quadObject.transform.SetParent(root.transform, false);
            quadObject.AddComponent<MeshFilter>().sharedMesh = quadMesh;
            MeshRenderer renderer = quadObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = BackdropSortingOrder;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

            VideoPlayer video = quadObject.AddComponent<VideoPlayer>();
            video.source = VideoSource.VideoClip;
            video.clip = clip;
            video.playOnAwake = false;
            video.isLooping = true;
            video.skipOnDrop = true;
            video.waitForFirstFrame = true;
            video.renderMode = VideoRenderMode.MaterialOverride;
            video.targetMaterialRenderer = renderer;
            video.targetMaterialProperty = "_MainTex";
            video.audioOutputMode = VideoAudioOutputMode.None;

            // Свет
            GameObject lightsRoot = new GameObject("Lights");
            lightsRoot.transform.SetParent(root.transform, false);

            DraftBackdropLightData[] data = new DraftBackdropLightData[Points.Length + 3];
            int index = 0;
            data[index++] = new DraftBackdropLightData(
                CreateLight(lightsRoot.transform, "Global", Light2D.LightType.Global, new Color(0.93f, 0.9f, 1f), 0.85f),
                new Vector2(0.5f, 0.5f), 0f, 0f, 0f);
            data[index++] = new DraftBackdropLightData(
                CreateLight(lightsRoot.transform, "Fill_Sapphire_User", Light2D.LightType.Point, ParseColor("#3A64FF"), 0.55f),
                new Vector2(0.1f, 0.5f), 0.62f, 0.08f, 0.35f);
            data[index++] = new DraftBackdropLightData(
                CreateLight(lightsRoot.transform, "Fill_Blood_Ai", Light2D.LightType.Point, ParseColor("#D8243A"), 0.55f),
                new Vector2(0.9f, 0.5f), 0.62f, 0.08f, 0.35f);

            for (int i = 0; i < Points.Length; i++)
            {
                PointSpec spec = Points[i];
                GetKindSettings(spec.Kind, out float radius, out float intensity, out float amplitude, out float speed);
                data[index++] = new DraftBackdropLightData(
                    CreateLight(lightsRoot.transform, spec.Name, Light2D.LightType.Point, spec.Color, intensity),
                    new Vector2(spec.X, spec.Y), radius, amplitude, speed);
            }

            lightCount = data.Length;
            BattleLightAnimator animator = root.AddComponent<BattleLightAnimator>();

            // Постобработка — только на время драфта (контроллер включает её у камеры)
            GameObject volumeObject = new GameObject("Post Volume");
            volumeObject.transform.SetParent(root.transform, false);
            Volume volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = profile;

            DraftBackdropController controller = root.AddComponent<DraftBackdropController>();
            SerializedObject so = new SerializedObject(controller);
            SetRef(so, "draftView", draftView);
            SetRef(so, "targetCamera", camera);
            SetRef(so, "menuVideoPlayer", menuVideo);
            SetRef(so, "backdropQuad", quadObject.transform);
            SetRef(so, "backdropRenderer", renderer);
            SetRef(so, "backdropVideo", video);
            SetRef(so, "lightsRoot", lightsRoot);
            SetRef(so, "lightAnimator", animator);
            SetRef(so, "postVolume", volume);

            SerializedProperty lights = so.FindProperty("lights");
            lights.arraySize = data.Length;
            for (int i = 0; i < data.Length; i++)
            {
                SerializedProperty element = lights.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("light").objectReferenceValue = data[i].Light;
                element.FindPropertyRelative("normalizedPosition").vector2Value = data[i].Position;
                element.FindPropertyRelative("radiusFraction").floatValue = data[i].RadiusFraction;
                element.FindPropertyRelative("flickerAmplitude").floatValue = data[i].Amplitude;
                element.FindPropertyRelative("flickerSpeed").floatValue = data[i].Speed;
            }

            so.ApplyModifiedPropertiesWithoutUndo();

            // В редакторе сразу подгоняем кадр под камеру — подложку видно в окне Scene
            controller.FitToCamera();
            return controller;
        }

        private readonly struct DraftBackdropLightData
        {
            public readonly Light2D Light;
            public readonly Vector2 Position;
            public readonly float RadiusFraction;
            public readonly float Amplitude;
            public readonly float Speed;

            public DraftBackdropLightData(Light2D light, Vector2 position, float radiusFraction, float amplitude, float speed)
            {
                Light = light;
                Position = position;
                RadiusFraction = radiusFraction;
                Amplitude = amplitude;
                Speed = speed;
            }
        }

        private static void GetKindSettings(LightKind kind, out float radius, out float intensity, out float amplitude, out float speed)
        {
            switch (kind)
            {
                case LightKind.Candle:
                    // Свечи дрожат быстро и сильно
                    radius = 0.075f;
                    intensity = 1.3f;
                    amplitude = 0.35f;
                    speed = 6f;
                    break;
                case LightKind.Fire:
                    radius = 0.17f;
                    intensity = 1.7f;
                    amplitude = 0.4f;
                    speed = 4.5f;
                    break;
                default:
                    // Кристаллы медленно «дышат»
                    radius = 0.13f;
                    intensity = 1.1f;
                    amplitude = 0.22f;
                    speed = 0.7f;
                    break;
            }
        }

        private static Light2D CreateLight(Transform parent, string objectName, Light2D.LightType type, Color color, float intensity)
        {
            GameObject lightObject = new GameObject(objectName);
            lightObject.transform.SetParent(parent, false);
            Light2D light = lightObject.AddComponent<Light2D>();
            light.lightType = type;
            light.color = color;
            light.intensity = intensity;

            if (type == Light2D.LightType.Point)
            {
                light.falloffIntensity = 0.6f;
            }

            // Свет из кода по умолчанию не освещает ни один слой сортировки — включаем все
            SerializedObject serialized = new SerializedObject(light);
            SerializedProperty layers = serialized.FindProperty("m_ApplyToSortingLayers");
            if (layers == null)
            {
                Debug.LogWarning($"[DraftBackdropBuilder] У Light2D «{objectName}» не найдено поле m_ApplyToSortingLayers — проверьте Target Sorting Layers вручную.");
                return light;
            }

            SortingLayer[] sortingLayers = SortingLayer.layers;
            layers.arraySize = sortingLayers.Length;
            for (int i = 0; i < sortingLayers.Length; i++)
            {
                layers.GetArrayElementAtIndex(i).intValue = sortingLayers[i].id;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            return light;
        }

        #endregion

        #region Helpers

        private static T FindInScene<T>(Scene scene) where T : Component
        {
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

        private static Camera FindMenuCamera(Scene scene)
        {
            Camera fallback = null;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Camera[] cameras = roots[i].GetComponentsInChildren<Camera>(true);
                for (int j = 0; j < cameras.Length; j++)
                {
                    if (cameras[j].CompareTag("MainCamera"))
                    {
                        return cameras[j];
                    }

                    if (fallback == null)
                    {
                        fallback = cameras[j];
                    }
                }
            }

            return fallback;
        }

        private static GameObject FindRoot(Scene scene, string objectName)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].name == objectName)
                {
                    return roots[i];
                }
            }

            return null;
        }

        private static Color ParseColor(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color color) ? color : Color.white;
        }

        private static void SetRef(SerializedObject so, string propertyName, Object value)
        {
            SerializedProperty property = so.FindProperty(propertyName);
            if (property == null)
            {
                Debug.LogError($"[DraftBackdropBuilder] Поле «{propertyName}» не найдено у {so.targetObject.GetType().Name}.");
                return;
            }

            property.objectReferenceValue = value;
        }

        #endregion
    }
}
