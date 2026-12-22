using System;
using System.Collections.Generic;
using Solutio.Equipment;
using Solutio.Heroes;
using Solutio.Session;
using Solutio.Settings;
using UnityEngine;

namespace Solutio.Battle
{
    /// <summary>
    /// День 16. Расстановка боевых единиц после сборки карты (событие BattleSceneController.OnMapBuilt):
    /// регистрирует башни и базы с TowerAI (зоны агро), создаёт героев составов EquipmentController.LastResult
    /// на линиях в порядке пиков (Top, Mid, Bot, Top, Bot) и запускает UnitMovement.
    /// На картах с развилкой мида ветка (Mid / MidAlt) выбирается по seed матча.
    /// При прямом Play без драфта ставятся тестовые составы. Переключение карты пересобирает всё без утечек.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BattleUnitSpawner : MonoBehaviour
    {
        private const string LogTag = "<color=#B04CE0>[Units]</color>";
        private const string LaneLogTag = "<color=#E0A84C>[BattleSpawner]</color>";
        private const int FallbackSeed = 16016;
        private const float MarkerSquash = 0.42f;
        private const float MarkerWidth = 0.025f;
        private const int MarkerSortingOrder = 2;

        private static readonly LaneId[] PickLanes = { LaneId.Top, LaneId.Mid, LaneId.Bot, LaneId.Top, LaneId.Bot };

        [Header("Scene")]
        [SerializeField] private BattleSceneController sceneController;
        [SerializeField] private Transform unitsRoot;

        [Header("Prefabs")]
        [Tooltip("Префаб героя. Пока анимирована только Полуденница — её облик получают все герои.")]
        [SerializeField] private HeroAnimatorView heroPrefab;
        [Tooltip("Материал линий (кольца агро, метки сторон). Пусто — Sprite-Unlit-Default URP.")]
        [SerializeField] private Material lineMaterial;
        [SerializeField, Range(0.3f, 3f)] private float heroScale = 1f;

        [Header("Placement")]
        [Tooltip("Расстояние по линии от базы до первого героя, мировых единиц.")]
        [SerializeField, Range(0f, 3f)] private float startDistance = 0.9f;
        [Tooltip("Шаг вдоль линии между героями одной линии.")]
        [SerializeField, Range(0f, 1.5f)] private float laneSpacing = 0.45f;
        [Tooltip("Сдвиг поперёк линии между героями одной линии.")]
        [SerializeField, Range(0f, 0.25f)] private float lateralSpacing = 0.12f;

        [Header("Aggro")]
        [Tooltip("Радиус агро башни от края её основания, мировых единиц (до множителя особенности карты).")]
        [SerializeField, Range(0.5f, 4f)] private float towerAggroRadius = 1.6f;
        [SerializeField, Range(0.5f, 5f)] private float baseAggroRadius = 2f;
        [SerializeField] private TargetPriority towerPriority = TargetPriority.Nearest;
        [SerializeField] private TargetPriority basePriority = TargetPriority.HighestThreat;
        [SerializeField] private bool showAggroRings = true;

        [Header("Debug")]
        [SerializeField] private bool logTargetChanges = false;

        private readonly UnitRegistry _registry = new UnitRegistry(32);
        private HeroPrefabCatalog _catalog;
        private bool _catalogLoaded;
        private readonly List<GameObject> _heroObjects = new List<GameObject>(10);
        private readonly List<TowerAI> _towers = new List<TowerAI>(16);
        private readonly List<UnitMovement> _movers = new List<UnitMovement>(10);
        private readonly List<ZoneCircle> _zones = new List<ZoneCircle>(8);
        private readonly int[] _perLaneCount = new int[4];
        private Material _runtimeMaterial;
        private MapProfile _profile;
        private MovementContext _moveContext;
        private Material _lineMaterial;

        /// <summary>Реестр всех единиц текущего боя.</summary>
        public UnitRegistry Registry => _registry;

        /// <summary>Движение героев текущего боя.</summary>
        public IReadOnlyList<UnitMovement> Movers => _movers;

        /// <summary>Постройки текущей карты (без устаревших, уже удалённых).</summary>
        public IReadOnlyList<BattleStructureView> SceneStructures => sceneController != null ? sceneController.Structures : null;

        /// <summary>ИИ построек текущего боя.</summary>
        public IReadOnlyList<TowerAI> Towers => _towers;

        /// <summary>Профиль текущей карты (null до первой сборки).</summary>
        public MapProfile Profile => _profile;

        /// <summary>Контекст движения (зоны и модификаторы скорости карты).</summary>
        public MovementContext MoveContext => _moveContext;

        /// <summary>Материал линий (метки сторон).</summary>
        public Material LineMaterial => _lineMaterial;

        /// <summary>Размер мира карты, мировых единиц.</summary>
        public Vector2 WorldSize => sceneController != null ? sceneController.WorldSize : Vector2.zero;

        /// <summary>Родитель боевых объектов.</summary>
        public Transform UnitsRoot => unitsRoot;

        /// <summary>Единицы расставлены (после сборки карты).</summary>
        public event Action<UnitRegistry> OnUnitsSpawned;

        private void Awake()
        {
            if (sceneController == null)
            {
                sceneController = GetComponent<BattleSceneController>();
            }

            if (unitsRoot == null)
            {
                unitsRoot = new GameObject("Units").transform;
            }
        }

        private void OnEnable()
        {
            if (sceneController != null)
            {
                sceneController.OnMapBuilt += HandleMapBuilt;
            }
            else
            {
                Debug.LogError($"{LogTag} Не назначен BattleSceneController — юниты не появятся. Пересоберите «Solutio → Собрать BattleMap».", this);
            }
        }

        private void OnDisable()
        {
            if (sceneController != null)
            {
                sceneController.OnMapBuilt -= HandleMapBuilt;
            }
        }

        private void OnDestroy()
        {
            if (_runtimeMaterial != null)
            {
                Destroy(_runtimeMaterial);
            }
        }

        private void HandleMapBuilt(MapProfile profile)
        {
            float startedAt = Time.realtimeSinceStartup;
            Clear();

            if (heroPrefab == null)
            {
                Debug.LogError($"{LogTag} Не назначен префаб героя — пересоберите «Solutio → Собрать BattleMap».", this);
                return;
            }

            Vector2 worldSize = sceneController.WorldSize;
            MatchSessionConfig session = SessionConfigurator.ActiveSession;
            EquipmentResult equipment = EquipmentController.LastResult;
            int seed = session != null ? session.MatchSeed : (equipment != null ? equipment.MatchSeed : FallbackSeed);
            AiStrategyProfile aiProfile = session != null ? session.AiProfile : AiStrategyTable.Get(AiDifficulty.Normal);

            TargetDecisionRoller userRoller = TargetDecisionRoller.CreateAlwaysOptimal();
            TargetDecisionRoller aiRoller = new TargetDecisionRoller(aiProfile.TargetPriorityAccuracy, unchecked(seed * 31 + 16));
            Material material = ResolveLineMaterial();

            MapZone[] mapZones = profile.Zones;
            for (int i = 0; i < mapZones.Length; i++)
            {
                _zones.Add(ZoneCircle.FromProfile(mapZones[i], worldSize));
            }

            MovementContext context = new MovementContext(
                _zones,
                MovementSpeedRules.FromFeature(profile.FeatureType, profile.FeaturePrimaryValue, profile.FeatureSecondaryValue));
            float aggroMultiplier = MovementSpeedRules.GetAggroRadiusMultiplier(profile.FeatureType, profile.FeaturePrimaryValue);

            _profile = profile;
            _moveContext = context;
            _lineMaterial = material;

            RegisterStructures(profile, aggroMultiplier, userRoller, aiRoller, material);

            IReadOnlyList<HeroLoadout> userTeam = equipment != null ? equipment.UserTeam : CreateTestTeam(BattleSide.User);
            IReadOnlyList<HeroLoadout> aiTeam = equipment != null ? equipment.AiTeam : CreateTestTeam(BattleSide.Ai);
            System.Random laneRandom = new System.Random(seed);

            SpawnTeam(profile, BattleSide.User, userTeam, context, userRoller, material, laneRandom, null);
            SpawnTeam(profile, BattleSide.Ai, aiTeam, context, aiRoller, material, laneRandom, aiProfile);

            if (sceneController.DetailedLogging)
            {
                Debug.Log($"{LogTag} Расставлено за {(Time.realtimeSinceStartup - startedAt) * 1000f:0.0} мс: героев {_movers.Count} " +
                          $"(пользователь {_registry.CountAlive(BattleSide.User, BattleUnitKind.Hero)}, ИИ {_registry.CountAlive(BattleSide.Ai, BattleUnitKind.Hero)}), " +
                          $"построек с агро {_towers.Count}. Радиус агро: башня {towerAggroRadius * aggroMultiplier:0.00}, база {baseAggroRadius * aggroMultiplier:0.00} " +
                          $"(множитель карты ×{aggroMultiplier:0.00}). Скорость: ×{context.Modifiers.Global:0.00}, лёд ×{context.Modifiers.Ice:0.00}, топь ×{context.Modifiers.Bog:0.00}. " +
                          $"Точность выбора целей ИИ {aiProfile.TargetPriorityAccuracy:0.00}, seed {seed}" +
                          (equipment == null ? ", составы тестовые (прямой Play)." : "."));
            }

            OnUnitsSpawned?.Invoke(_registry);
        }

        private void RegisterStructures(MapProfile profile, float aggroMultiplier, TargetDecisionRoller userRoller, TargetDecisionRoller aiRoller, Material material)
        {
            IReadOnlyList<BattleStructureView> structures = sceneController.Structures;
            for (int i = 0; i < structures.Count; i++)
            {
                BattleStructureView view = structures[i];
                if (view == null)
                {
                    continue;
                }

                bool isBase = view.Kind == BattleStructureKind.Base;
                float radius = (isBase ? baseAggroRadius : towerAggroRadius) * aggroMultiplier;
                Vector2 position = view.transform.position;

                BattleUnit unit = BattleUnit.CreateStructure(
                    _registry.NextId(),
                    view.name,
                    isBase ? BattleUnitKind.Base : BattleUnitKind.Tower,
                    view.Side,
                    view.Lane,
                    position,
                    radius,
                    view.Tier);
                _registry.Add(unit);

                TowerAI ai = view.GetComponent<TowerAI>();
                if (ai == null)
                {
                    ai = view.gameObject.AddComponent<TowerAI>();
                }

                ai.Initialize(
                    unit,
                    _registry,
                    view.Side == BattleSide.User ? userRoller : aiRoller,
                    isBase ? basePriority : towerPriority,
                    profile.GetSideLightColor(view.Side),
                    material,
                    (i * 0.37f) % 1f,
                    logTargetChanges && sceneController.DetailedLogging);
                ai.ShowAggroRing = showAggroRings;
                _towers.Add(ai);
            }
        }

        private void SpawnTeam(
            MapProfile profile,
            BattleSide side,
            IReadOnlyList<HeroLoadout> team,
            MovementContext context,
            TargetDecisionRoller roller,
            Material material,
            System.Random laneRandom,
            AiStrategyProfile? aiProfile)
        {
            Vector2 worldSize = sceneController.WorldSize;
            bool hasFork = profile.TryGetLane(LaneId.MidAlt, out _);
            int[] perLane = _perLaneCount;
            Array.Clear(perLane, 0, perLane.Length);
            bool midHasTank = false;
            Color sideColor = profile.GetSideLightColor(side);

            for (int i = 0; i < team.Count; i++)
            {
                HeroLoadout loadout = team[i];
                if (loadout == null)
                {
                    continue;
                }

                LaneId lane;
                string laneSource;
                if (loadout.PreferredLane.HasValue)
                {
                    // Линия выбрана игроком в закупе; на карте без развилки MidAlt упадёт на Mid ниже
                    lane = loadout.PreferredLane.Value;
                    laneSource = "закупка";
                }
                else
                {
                    LaneId? smart = null;
                    if (aiProfile.HasValue)
                    {
                        // Бросок берём всегда у стороны ИИ, чтобы ход рандома был одинаков для любой сложности
                        smart = AiLaneChooser.Choose(aiProfile.Value.Difficulty, aiProfile.Value.RoleLaneAdherence,
                            loadout.Hero.Role, perLane, midHasTank, hasFork, laneRandom.NextDouble());
                    }

                    if (smart.HasValue)
                    {
                        lane = smart.Value;
                        laneSource = "по роли";
                    }
                    else
                    {
                        lane = PickLanes[i % PickLanes.Length];
                        laneSource = "рандом";
                        if (lane == LaneId.Mid && hasFork && laneRandom.Next(2) == 1)
                        {
                            lane = LaneId.MidAlt;
                            laneSource = "рандом (развилка)";
                        }
                    }
                }

                if (lane == LaneId.Mid && loadout.Hero.Role == HeroRole.Tank)
                {
                    midHasTank = true;
                }

                if (side == BattleSide.Ai && sceneController.DetailedLogging)
                {
                    Debug.Log($"{LaneLogTag} ИИ: {loadout.Hero.Name} ({loadout.Hero.Role}) → {lane} ({laneSource}).", this);
                }

                if (!profile.TryGetLane(lane, out LanePath path) && !profile.TryGetLane(LaneId.Mid, out path))
                {
                    Debug.LogError($"{LogTag} На карте «{profile.MapKey}» нет линии {lane} и запасной Mid — герой «{loadout.Hero.Name}» не создан.", this);
                    continue;
                }

                LaneRoute route = new LaneRoute(path.Lane, side, path.Points, worldSize);
                int slot = perLane[(int)path.Lane]++;
                float distance = startDistance + slot * laneSpacing;
                float lateral = (slot % 2 == 0 ? 1f : -1f) * lateralSpacing * ((slot + 1) / 2);

                BattleUnit unit = BattleUnit.CreateHero(_registry.NextId(), loadout.Hero, loadout.Stats, side, path.Lane, loadout.Slots);
                Vector2 start = route.Evaluate(distance);
                HeroAnimatorView view = Instantiate(ResolvePrefab(loadout.Hero.Name), new Vector3(start.x, start.y, 0f), Quaternion.identity, unitsRoot);
                view.name = $"Hero_{side}_{path.Lane}_{loadout.Hero.Name}";
                view.transform.localScale = new Vector3(heroScale, heroScale, 1f);

                if (material != null)
                {
                    LineRenderer marker = CircleLine.Create(view.transform, "SideMarker", material, MarkerWidth / heroScale, MarkerSortingOrder);
                    CircleLine.SetEllipse(marker, unit.BodyRadius / heroScale, MarkerSquash, 32);
                    CircleLine.SetColor(marker, sideColor);
                }

                UnitMovement movement = view.gameObject.AddComponent<UnitMovement>();
                _registry.Add(unit);
                movement.Initialize(unit, route, _registry, context, roller, distance, lateral, (i * 0.23f + (int)side * 0.5f) % 1f);

                _heroObjects.Add(view.gameObject);
                _movers.Add(movement);
            }
        }

        private void Clear()
        {
            for (int i = 0; i < _heroObjects.Count; i++)
            {
                if (_heroObjects[i] != null)
                {
                    Destroy(_heroObjects[i]);
                }
            }

            // Постройки уничтожает BattleSceneController при пересборке, TowerAI уходит вместе с ними.
            _heroObjects.Clear();
            _movers.Clear();
            _towers.Clear();
            _zones.Clear();
            _registry.Clear();
        }

        private Material ResolveLineMaterial()
        {
            if (lineMaterial != null)
            {
                return lineMaterial;
            }

            if (_runtimeMaterial == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                if (shader == null)
                {
                    shader = Shader.Find("Sprites/Default");
                }

                if (shader == null)
                {
                    Debug.LogWarning($"{LogTag} Не найден шейдер линий — кольца агро и метки сторон не отображаются.", this);
                    return null;
                }

                _runtimeMaterial = new Material(shader) { name = "M_BattleLines_Runtime" };
            }

            return _runtimeMaterial;
        }

        /// <summary>Тестовый состав для прямого Play сцены (Tank, Carry, Support, Carry, Tank) без предметов.</summary>
        private static IReadOnlyList<HeroLoadout> CreateTestTeam(BattleSide side)
        {
            bool user = side == BattleSide.User;
            HeroRecord[] heroes =
            {
                new HeroRecord(user ? 901 : 951, user ? "Тест-Танк С" : "Тест-Танк К", HeroRole.Tank, 40, 10, 900),
                new HeroRecord(user ? 902 : 952, user ? "Тест-Керри С" : "Тест-Керри К", HeroRole.Carry, 70, 4, 550),
                new HeroRecord(user ? 903 : 953, user ? "Тест-Поддержка С" : "Тест-Поддержка К", HeroRole.Support, 35, 6, 600),
                new HeroRecord(user ? 904 : 954, user ? "Тест-Керри2 С" : "Тест-Керри2 К", HeroRole.Carry, 65, 5, 580),
                new HeroRecord(user ? 905 : 955, user ? "Тест-Танк2 С" : "Тест-Танк2 К", HeroRole.Tank, 45, 9, 850)
            };

            List<HeroLoadout> team = new List<HeroLoadout>(heroes.Length);
            for (int i = 0; i < heroes.Length; i++)
            {
                HeroRecord hero = heroes[i];
                HeroCombatStats stats = new HeroCombatStats(hero.BaseAttack, hero.BaseArmor, hero.BaseHp, 0, 0, 0);
                team.Add(new HeroLoadout(hero, Array.Empty<Items.ItemRecord>(), stats));
            }

            return team;
        }

        private HeroAnimatorView ResolvePrefab(string heroName)
        {
            if (!_catalogLoaded)
            {
                _catalogLoaded = true;
                _catalog = Resources.Load<HeroPrefabCatalog>(HeroPrefabCatalog.ResourceName);
                if (_catalog == null)
                {
                    Debug.LogWarning($"{LogTag} Нет каталога героев — запустите «Solutio → Собрать каталог героев». Все герои будут с обликом по умолчанию.", this);
                }
            }

            if (_catalog != null && _catalog.TryGet(heroName, out HeroAnimatorView prefab))
            {
                return prefab;
            }

            if (_catalog != null)
            {
                Debug.LogWarning($"{LogTag} В каталоге нет героя «{heroName}» — взят облик по умолчанию.", this);
            }

            return heroPrefab;
        }

#if UNITY_EDITOR
        public void EditorAssign(BattleSceneController controller, Transform root, HeroAnimatorView prefab, Material material)
        {
            sceneController = controller;
            unitsRoot = root;
            heroPrefab = prefab;
            lineMaterial = material;
        }
#endif
    }
}
