using System;
using System.Collections.Generic;
using UnityEngine;

namespace Solutio.Battle
{
    /// <summary>
    /// День 16. Маршрут линии в мировых координатах для одной стороны (чистый C#, кандидат на NUnit).
    /// Для пользователя точки идут как в профиле (от своей базы к базе ИИ), для ИИ — в обратном порядке.
    /// Хранит накопленные длины отрезков: позиция по пройденному расстоянию считается
    /// бинарным поиском за O(log n) без выделения памяти.
    /// </summary>
    public sealed class LaneRoute
    {
        private const float Epsilon = 1e-5f;

        private readonly Vector2[] _points;
        private readonly float[] _cumulative;
        private readonly Vector2 _startDirection;
        private readonly Vector2 _endDirection;

        /// <summary>Линия карты.</summary>
        public LaneId Lane { get; }

        /// <summary>Сторона, для которой построен маршрут.</summary>
        public BattleSide Side { get; }

        /// <summary>Полная длина маршрута, мировых единиц.</summary>
        public float Length { get; }

        /// <summary>Количество точек ломаной.</summary>
        public int PointCount => _points.Length;

        /// <summary>Первая точка маршрута (у своей базы).</summary>
        public Vector2 Start => _points[0];

        /// <summary>Последняя точка маршрута (у базы противника).</summary>
        public Vector2 End => _points[_points.Length - 1];

        /// <param name="lane">Линия.</param>
        /// <param name="side">Сторона: для ИИ порядок точек разворачивается.</param>
        /// <param name="normalizedPoints">Точки профиля карты (0..1, от базы пользователя к базе ИИ).</param>
        /// <param name="worldSize">Мировой размер картинки карты.</param>
        public LaneRoute(LaneId lane, BattleSide side, IReadOnlyList<Vector2> normalizedPoints, Vector2 worldSize)
        {
            if (normalizedPoints == null || normalizedPoints.Count < 2)
            {
                throw new ArgumentException("Маршрут линии должен содержать минимум две точки.", nameof(normalizedPoints));
            }

            if (worldSize.x <= 0f || worldSize.y <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(worldSize), "Размер мира должен быть положительным.");
            }

            int count = normalizedPoints.Count;
            _points = new Vector2[count];
            _cumulative = new float[count];

            for (int i = 0; i < count; i++)
            {
                int source = side == BattleSide.User ? i : count - 1 - i;
                _points[i] = BattleMapMath.ToWorld(normalizedPoints[source], worldSize);
            }

            for (int i = 1; i < count; i++)
            {
                _cumulative[i] = _cumulative[i - 1] + Vector2.Distance(_points[i - 1], _points[i]);
            }

            Length = _cumulative[count - 1];
            if (Length <= Epsilon)
            {
                throw new ArgumentException("Все точки маршрута совпадают — длина линии нулевая.", nameof(normalizedPoints));
            }

            _startDirection = FindDirection(0, 1);
            _endDirection = FindDirection(count - 2, -1);
            Lane = lane;
            Side = side;
        }

        /// <summary>Точка ломаной по индексу (в порядке движения стороны).</summary>
        public Vector2 GetPoint(int index)
        {
            return _points[index];
        }

        /// <summary>Пройденное расстояние до точки ломаной с указанным индексом.</summary>
        public float GetDistanceAtPoint(int index)
        {
            return _cumulative[index];
        }

        /// <summary>
        /// Позиция на маршруте по пройденному расстоянию (с ограничением в [0; Length])
        /// и единичное направление движения в этой точке.
        /// </summary>
        public Vector2 Evaluate(float distance, out Vector2 direction)
        {
            if (distance <= 0f)
            {
                direction = _startDirection;
                return _points[0];
            }

            if (distance >= Length)
            {
                direction = _endDirection;
                return _points[_points.Length - 1];
            }

            int segment = FindSegment(distance);
            Vector2 from = _points[segment];
            Vector2 to = _points[segment + 1];
            float segmentLength = _cumulative[segment + 1] - _cumulative[segment];
            float t = (distance - _cumulative[segment]) / segmentLength;

            direction = (to - from) / segmentLength;
            return from + (to - from) * t;
        }

        /// <summary>Позиция на маршруте по пройденному расстоянию.</summary>
        public Vector2 Evaluate(float distance)
        {
            return Evaluate(distance, out _);
        }

        /// <summary>Пройденное расстояние до ближайшей к точке позиции на маршруте (проекция на ломаную).</summary>
        public float FindNearestDistance(Vector2 worldPoint)
        {
            float bestDistance = 0f;
            float bestSqr = float.MaxValue;

            for (int i = 0; i < _points.Length - 1; i++)
            {
                Vector2 from = _points[i];
                Vector2 segment = _points[i + 1] - from;
                float segmentSqr = segment.sqrMagnitude;
                if (segmentSqr <= Epsilon * Epsilon)
                {
                    continue;
                }

                float t = Mathf.Clamp01(Vector2.Dot(worldPoint - from, segment) / segmentSqr);
                Vector2 projected = from + segment * t;
                float sqr = (worldPoint - projected).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    bestDistance = _cumulative[i] + Mathf.Sqrt(segmentSqr) * t;
                }
            }

            return bestDistance;
        }

        private int FindSegment(float distance)
        {
            // Последний отрезок i, у которого _cumulative[i] <= distance. Вырожденные отрезки пропускаются сами.
            int low = 0;
            int high = _points.Length - 2;

            while (low < high)
            {
                int middle = (low + high + 1) >> 1;
                if (_cumulative[middle] <= distance)
                {
                    low = middle;
                }
                else
                {
                    high = middle - 1;
                }
            }

            return low;
        }

        private Vector2 FindDirection(int startSegment, int step)
        {
            for (int i = startSegment; i >= 0 && i < _points.Length - 1; i += step)
            {
                Vector2 delta = _points[i + 1] - _points[i];
                float length = delta.magnitude;
                if (length > Epsilon)
                {
                    return delta / length;
                }
            }

            return Vector2.right;
        }
    }
}
