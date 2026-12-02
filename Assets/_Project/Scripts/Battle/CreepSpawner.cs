using System;
using System.Collections.Generic;
using UnityEngine;

namespace Solutio.Battle
{
    /// <summary>
    /// День 17. Контроллер волн крипов: по времени SimulationEngine создаёт волну на каждой линии обеих сторон,
    /// ставит крипов у своей базы и запускает UnitMovement. Объекты берутся из пула (без Instantiate в бою).
    /// Погибший крип возвращается в пул и не воскресает.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CreepSpawner : MonoBehaviour
    {
        private const string LogTag = "<color=#E0A84C>[Creeps]</color>";
        private const int MarkerSortingOrder = 2;
        private const float MarkerSquash = 0.42f;
        private const float MarkerWidth = 0.025f;
        private const int FallbackSpriteSize = 64;

        private static readonly LaneId[] SpawnLanes = { LaneId.Top, LaneId.Mid, LaneId.Bot };

        [Header("Ссылки")]
        [SerializeField] private BattleUnitSpawner spawner;
        [SerializeField] private SimulationRunner runner;

        [Header("Спрайты (порядок: ближний, дальний, осадный)")]
        [Tooltip("Дружина пользователя. Пусто — рисуется запасной силуэт цвета стороны.")]
        [SerializeField] private Sprite[] userSprites = new Sprite[3];
        [Tooltip("Навьи ИИ. Пусто — рисуется запасной силуэт цвета стороны.")]
        [SerializeField] private Sprite[] aiSprites = new Sprite[3];
        [Tooltip("Второй кадр шага дружины (тот же порядок). Пусто — без покадровой анимации.")]
        [SerializeField] private Sprite[] userStepSprites = new Sprite[3];
        [Tooltip("Второй кадр шага навьих (тот же порядок). Пусто — без покадровой анимации.")]
        [SerializeField] private Sprite[] aiStepSprites = new Sprite[3];

        [Header("Размер на поле (высота, мировых единиц)")]
        [SerializeField, Range(0.2f, 1.5f)] private float meleeHeight = 0.5f;
        [SerializeField, Range(0.2f, 1.5f)] private float rangedHeight = 0.5f;
        [SerializeField, Range(0.2f, 1.5f)] private float siegeHeight = 0.7f;

        [Header("Расстановка волны")]
        [Tooltip("Расстояние по линии от базы до первого крипа.")]
        [SerializeField, Range(0f, 3f)] private float startDistance = 0.9f;
        [Tooltip("Шаг вдоль линии между крипами волны.")]
        [SerializeField, Range(0.1f, 1f)] private float spacing = 0.3f;
        [SerializeField, Range(0f, 0.2f)] private float lateralSpacing = 0.08f;

        [Header("Журнал")]
        [SerializeField] private bool logWaves = true;

        private readonly Dictionary<long, LaneRoute> _routes = new Dictionary<long, LaneRoute>(8);
        private readonly Stack<GameObject> _pool = new Stack<GameObject>(48);
        private readonly Dictionary<BattleUnit, GameObject> _active = new Dictionary<BattleUnit, GameObject>(64);
        private readonly TargetDecisionRoller _roller = TargetDecisionRoller.CreateAlwaysOptimal();

        private SimulationEngine _engine;
        private int _nextWave;
        private int _created;
        private Sprite _fallbackSprite;
        private Texture2D _fallbackTexture;

        /// <summary>Номер следующей волны (с нуля).</summary>
        public int NextWaveIndex => _nextWave;

        /// <summary>Всего крипов создано за бой.</summary>
        public int TotalSpawned => _created;

        /// <summary>Крипов сейчас на поле.</summary>
        public int ActiveCount => _active.Count;

        /// <summary>Волна создана: номер, число крипов на всех линиях.</summary>
        public event Action<int, int> OnWaveSpawned;

        private void Awake()
        {
            if (spawner == null)
            {
                spawner = GetComponent<BattleUnitSpawner>();
            }

            if (runner == null)
            {
                runner = GetComponent<SimulationRunner>();
            }
        }

        private void OnEnable()
        {
            if (runner == null)
            {
                Debug.LogError($"{LogTag} Не найден SimulationRunner — крипы не появятся.", this);
                return;
            }

            runner.OnEngineCreated += HandleEngineCreated;
            if (runner.Engine != null)
            {
                HandleEngineCreated(runner.Engine);
            }
        }

        private void OnDisable()
        {
            if (runner != null)
            {
                runner.OnEngineCreated -= HandleEngineCreated;
            }

            Detach();
        }

        private void OnDestroy()
        {
            if (_fallbackSprite != null)
            {
                Destroy(_fallbackSprite);
            }

            if (_fallbackTexture != null)
            {
                Destroy(_fallbackTexture);
            }
        }

        private void Update()
        {
            if (_engine == null || _engine.IsFinished || spawner.Profile == null)
            {
                return;
            }

            // Если кадр длинный, догоняем пропущенные волны по очереди.
            while (_engine.ElapsedTime >= WaveRules.GetWaveTime(_nextWave))
            {
                SpawnWave(_nextWave);
                _nextWave++;
            }
        }

        private void HandleEngineCreated(SimulationEngine engine)
        {
            Detach();
            ReleaseAll();
            _routes.Clear();
            _nextWave = 0;
            _created = 0;

            _engine = engine;
            _engine.OnUnitDied += HandleUnitDied;
        }

        private void Detach()
        {
            if (_engine != null)
            {
                _engine.OnUnitDied -= HandleUnitDied;
                _engine = null;
            }
        }

        private void HandleUnitDied(BattleUnit unit, BattleUnit killer)
        {
            if (unit.Kind != BattleUnitKind.Creep || !_active.TryGetValue(unit, out GameObject creepObject))
            {
                return;
            }

            _active.Remove(unit);
            DeathEffectView.Get(creepObject).Play(DeathStyle.Creep, () => Release(creepObject));
        }

        private void SpawnWave(int waveIndex)
        {
            MapProfile profile = spawner.Profile;
            WaveComposition composition = WaveRules.GetComposition(waveIndex);
            float scale = WaveRules.GetStatScale(_engine.ElapsedTime);
            int total = 0;

            for (int l = 0; l < SpawnLanes.Length; l++)
            {
                if (!profile.TryGetLane(SpawnLanes[l], out LanePath path))
                {
                    continue;
                }

                total += SpawnGroup(BattleSide.User, path, composition, scale);
                total += SpawnGroup(BattleSide.Ai, path, composition, scale);
            }

            if (logWaves)
            {
                Debug.Log($"{LogTag} {_engine.ElapsedTime:0.0} с: волна {waveIndex + 1}, состав на линию " +
                          $"{composition.Melee} ближних + {composition.Ranged} дальних + {composition.Siege} осадных, " +
                          $"всего {total}, сила ×{scale:0.00}. На поле крипов {_active.Count}.");
            }

            OnWaveSpawned?.Invoke(waveIndex, total);
        }

        private int SpawnGroup(BattleSide side, LanePath path, WaveComposition composition, float scale)
        {
            LaneRoute route = GetRoute(side, path);
            int total = composition.Total;
            int slot = 0;

            // Ближние идут впереди (дальше по линии), дальние и осадные — за ними.
            SpawnType(side, route, CreepType.Melee, composition.Melee, scale, total, ref slot);
            SpawnType(side, route, CreepType.Ranged, composition.Ranged, scale, total, ref slot);
            SpawnType(side, route, CreepType.Siege, composition.Siege, scale, total, ref slot);
            return total;
        }

        private void SpawnType(BattleSide side, LaneRoute route, CreepType type, int amount, float scale, int total, ref int slot)
        {
            for (int i = 0; i < amount; i++)
            {
                float distance = startDistance + (total - 1 - slot) * spacing;
                float lateral = (slot % 2 == 0 ? 1f : -1f) * lateralSpacing;
                SpawnCreep(side, route, type, scale, distance, lateral, slot);
                slot++;
            }
        }

        private void SpawnCreep(BattleSide side, LaneRoute route, CreepType type, float scale, float distance, float lateral, int slot)
        {
            BattleUnit unit = BattleUnit.CreateCreep(spawner.Registry.NextId(), side, route.Lane, type, scale);
            Vector2 start = route.Evaluate(distance);

            GameObject creepObject = GetFromPool();
            creepObject.name = $"Creep_{side}_{route.Lane}_{unit.Name}_{unit.Id}";
            creepObject.transform.position = new Vector3(start.x, start.y, 0f);

            CreepView view = creepObject.GetComponent<CreepView>();
            Sprite sprite = ResolveSprite(side, type);
            Color tint = sprite == _fallbackSprite ? spawner.Profile.GetSideLightColor(side) : Color.white;
            view.Setup(sprite, tint, GetHeight(type), side == BattleSide.Ai, ResolveStepSprite(side, type));

            SetupMarker(creepObject.transform, unit, side);

            UnitMovement movement = creepObject.GetComponent<UnitMovement>();
            spawner.Registry.Add(unit);
            movement.Initialize(
                unit,
                route,
                spawner.Registry,
                spawner.MoveContext,
                _roller,
                distance,
                lateral,
                (slot * 0.17f + (int)side * 0.5f) % 1f);

            _active.Add(unit, creepObject);
            creepObject.SetActive(true);
        }

        private void SetupMarker(Transform parent, BattleUnit unit, BattleSide side)
        {
            Material material = spawner.LineMaterial;
            if (material == null)
            {
                return;
            }

            Transform existing = parent.Find("SideMarker");
            LineRenderer marker;
            if (existing != null)
            {
                marker = existing.GetComponent<LineRenderer>();
            }
            else
            {
                marker = CircleLine.Create(parent, "SideMarker", material, MarkerWidth, MarkerSortingOrder);
            }

            CircleLine.SetEllipse(marker, unit.BodyRadius, MarkerSquash, 24);
            CircleLine.SetColor(marker, spawner.Profile.GetSideLightColor(side));
        }

        private LaneRoute GetRoute(BattleSide side, LanePath path)
        {
            long key = (long)(int)path.Lane * 4 + (int)side;
            if (!_routes.TryGetValue(key, out LaneRoute route))
            {
                route = new LaneRoute(path.Lane, side, path.Points, spawner.WorldSize);
                _routes.Add(key, route);
            }

            return route;
        }

        private GameObject GetFromPool()
        {
            while (_pool.Count > 0)
            {
                GameObject pooled = _pool.Pop();
                if (pooled != null)
                {
                    return pooled;
                }
            }

            GameObject created = new GameObject("Creep");
            created.transform.SetParent(spawner.UnitsRoot, false);
            created.AddComponent<CreepView>();
            created.AddComponent<UnitMovement>();
            created.SetActive(false);
            return created;
        }

        private void Release(GameObject creepObject)
        {
            if (creepObject == null)
            {
                return;
            }

            DeathEffectView effect = creepObject.GetComponent<DeathEffectView>();
            if (effect != null)
            {
                effect.ResetVisual();
            }

            creepObject.SetActive(false);
            _pool.Push(creepObject);
        }

        private void ReleaseAll()
        {
            foreach (KeyValuePair<BattleUnit, GameObject> pair in _active)
            {
                Release(pair.Value);
            }

            _active.Clear();
        }

        private float GetHeight(CreepType type)
        {
            switch (type)
            {
                case CreepType.Ranged:
                    return rangedHeight;
                case CreepType.Siege:
                    return siegeHeight;
                default:
                    return meleeHeight;
            }
        }

        private Sprite ResolveSprite(BattleSide side, CreepType type)
        {
            Sprite[] sprites = side == BattleSide.User ? userSprites : aiSprites;
            int index = (int)type;
            if (sprites != null && index < sprites.Length && sprites[index] != null)
            {
                return sprites[index];
            }

            return GetFallbackSprite();
        }

        /// <summary>Запасной силуэт (капля с «головой»), пока нет арта: рисуется один раз кодом.</summary>
        private Sprite ResolveStepSprite(BattleSide side, CreepType type)
        {
            Sprite[] sprites = side == BattleSide.User ? userStepSprites : aiStepSprites;
            int index = (int)type;
            return sprites != null && index < sprites.Length ? sprites[index] : null;
        }

        private Sprite GetFallbackSprite()
        {
            if (_fallbackSprite != null)
            {
                return _fallbackSprite;
            }

            int size = FallbackSpriteSize;
            _fallbackTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "T_CreepFallback_Runtime",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Color32[] pixels = new Color32[size * size];
            Color32 clear = new Color32(255, 255, 255, 0);
            Color32 fill = new Color32(255, 255, 255, 255);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float ny = (y + 0.5f) / size * 2f - 1f;
                    float headDx = nx;
                    float headDy = ny - 0.55f;
                    bool head = headDx * headDx + headDy * headDy <= 0.12f;
                    float bodyWidth = 0.55f * (1f - (ny + 1f) * 0.25f);
                    bool body = ny >= -0.95f && ny <= 0.3f && Mathf.Abs(nx) <= bodyWidth;
                    pixels[y * size + x] = head || body ? fill : clear;
                }
            }

            _fallbackTexture.SetPixels32(pixels);
            _fallbackTexture.Apply(false, true);
            _fallbackSprite = Sprite.Create(_fallbackTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0f), size);
            _fallbackSprite.name = "S_CreepFallback_Runtime";
            return _fallbackSprite;
        }
    }
}
