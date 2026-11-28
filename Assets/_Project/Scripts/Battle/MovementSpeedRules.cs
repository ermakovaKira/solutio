using System;
using System.Collections.Generic;
using UnityEngine;

namespace Solutio.Battle
{
    /// <summary>Особая зона карты в мировых координатах (центр и радиус в единицах мира).</summary>
    public readonly struct ZoneCircle
    {
        public readonly MapZoneType Type;
        public readonly Vector2 Center;
        public readonly float Radius;

        public ZoneCircle(MapZoneType type, Vector2 center, float radius)
        {
            if (radius < 0f || float.IsNaN(radius))
            {
                throw new ArgumentOutOfRangeException(nameof(radius), radius, "Радиус зоны не может быть отрицательным.");
            }

            Type = type;
            Center = center;
            Radius = radius;
        }

        public bool Contains(Vector2 point)
        {
            return (point - Center).sqrMagnitude <= Radius * Radius;
        }

        /// <summary>Переводит зону профиля (нормализованные координаты, радиус — доля ширины) в мир.</summary>
        public static ZoneCircle FromProfile(MapZone zone, Vector2 worldSize)
        {
            return new ZoneCircle(zone.Type, BattleMapMath.ToWorld(zone.Position, worldSize), zone.Radius * worldSize.x);
        }
    }

    /// <summary>Множители скорости, которые даёт особенность карты (одинаковы для обеих сторон).</summary>
    public readonly struct MovementModifiers
    {
        /// <summary>Множитель скорости на всей карте.</summary>
        public readonly float Global;

        /// <summary>Множитель внутри зон льда.</summary>
        public readonly float Ice;

        /// <summary>Множитель внутри топей.</summary>
        public readonly float Bog;

        public MovementModifiers(float global, float ice, float bog)
        {
            Global = MovementSpeedRules.Sanitize(global);
            Ice = MovementSpeedRules.Sanitize(ice);
            Bog = MovementSpeedRules.Sanitize(bog);
        }

        /// <summary>Нейтральные множители (карта без влияния на скорость).</summary>
        public static MovementModifiers Neutral => new MovementModifiers(1f, 1f, 1f);
    }

    /// <summary>
    /// День 16. Правила скорости движения и радиуса агро по особенности карты и зонам (чистый C#, NUnit).
    /// «Стужа»: Primary — общий множитель скорости, Secondary — множитель на льду.
    /// «Туман»: Primary — множитель радиуса агро построек, Secondary — множитель скорости в топях.
    /// </summary>
    public static class MovementSpeedRules
    {
        /// <summary>Нижняя граница итогового множителя, чтобы юнит никогда не застывал полностью.</summary>
        public const float MinSpeedMultiplier = 0.1f;

        /// <summary>Множители скорости для особенности карты.</summary>
        public static MovementModifiers FromFeature(MapFeatureType feature, float primary, float secondary)
        {
            switch (feature)
            {
                case MapFeatureType.Frost:
                    return new MovementModifiers(primary, secondary, 1f);
                case MapFeatureType.Fog:
                    return new MovementModifiers(1f, 1f, secondary);
                default:
                    return MovementModifiers.Neutral;
            }
        }

        /// <summary>Множитель радиуса агро построек (меньше 1 только в «Тумане»).</summary>
        public static float GetAggroRadiusMultiplier(MapFeatureType feature, float primary)
        {
            return feature == MapFeatureType.Fog ? Sanitize(primary) : 1f;
        }

        /// <summary>Множитель скорости внутри зоны указанного типа.</summary>
        public static float GetZoneMultiplier(MapZoneType type, in MovementModifiers modifiers)
        {
            switch (type)
            {
                case MapZoneType.Ice:
                    return modifiers.Ice;
                case MapZoneType.Bog:
                    return modifiers.Bog;
                default:
                    return 1f;
            }
        }

        /// <summary>
        /// Итоговый множитель скорости в точке: общий множитель карты, умноженный на множители зон,
        /// в которые попадает точка (каждый тип зоны учитывается один раз, даже если зоны перекрываются).
        /// </summary>
        public static float GetSpeedMultiplier(Vector2 position, IReadOnlyList<ZoneCircle> zones, in MovementModifiers modifiers)
        {
            float multiplier = modifiers.Global;

            if (zones != null)
            {
                int appliedTypes = 0;
                for (int i = 0; i < zones.Count; i++)
                {
                    ZoneCircle zone = zones[i];
                    int bit = 1 << (int)zone.Type;
                    if ((appliedTypes & bit) != 0 || !zone.Contains(position))
                    {
                        continue;
                    }

                    appliedTypes |= bit;
                    multiplier *= GetZoneMultiplier(zone.Type, modifiers);
                }
            }

            return multiplier < MinSpeedMultiplier ? MinSpeedMultiplier : multiplier;
        }

        /// <summary>Неположительный или нечисловой множитель заменяется нейтральной единицей.</summary>
        public static float Sanitize(float value)
        {
            return value > 0f && !float.IsNaN(value) && !float.IsInfinity(value) ? value : 1f;
        }
    }
}
