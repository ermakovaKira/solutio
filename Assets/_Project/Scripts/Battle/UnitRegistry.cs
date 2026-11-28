using System;
using System.Collections.Generic;

namespace Solutio.Battle
{
    /// <summary>
    /// День 16. Общий реестр боевых единиц на поле (герои и постройки обеих сторон).
    /// Источник кандидатов для UnitMovement и TowerAI. Чистый C#, без аллокаций при обходе.
    /// </summary>
    public sealed class UnitRegistry
    {
        private readonly List<BattleUnit> _units;
        private int _nextId = 1;

        /// <summary>Все единицы в порядке регистрации.</summary>
        public IReadOnlyList<BattleUnit> All => _units;

        public int Count => _units.Count;

        public UnitRegistry(int capacity = 32)
        {
            _units = new List<BattleUnit>(capacity);
        }

        /// <summary>Выдаёт следующий уникальный идентификатор единицы.</summary>
        public int NextId()
        {
            return _nextId++;
        }

        public void Add(BattleUnit unit)
        {
            if (unit == null)
            {
                throw new ArgumentNullException(nameof(unit));
            }

            if (_units.Contains(unit))
            {
                throw new InvalidOperationException($"Единица «{unit.Name}» уже зарегистрирована.");
            }

            _units.Add(unit);
        }

        public bool Remove(BattleUnit unit)
        {
            if (unit == null || !_units.Remove(unit))
            {
                return false;
            }

            // Никто не должен продолжать целиться в удалённую единицу.
            for (int i = 0; i < _units.Count; i++)
            {
                if (_units[i].CurrentTarget == unit)
                {
                    _units[i].CurrentTarget = null;
                }
            }

            return true;
        }

        /// <summary>Очищает реестр (пересборка карты). Счётчик Id продолжается, чтобы Id не повторялись в логах.</summary>
        public void Clear()
        {
            _units.Clear();
        }

        /// <summary>Количество живых единиц стороны указанного типа.</summary>
        public int CountAlive(BattleSide side, BattleUnitKind kind)
        {
            int count = 0;
            for (int i = 0; i < _units.Count; i++)
            {
                BattleUnit unit = _units[i];
                if (unit.Side == side && unit.Kind == kind && unit.IsAlive)
                {
                    count++;
                }
            }

            return count;
        }
    }
}
