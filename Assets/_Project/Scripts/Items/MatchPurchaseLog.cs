using System;
using System.Collections.Generic;
using Mono.Data.Sqlite;
using Solutio.Database;
using UnityEngine;

namespace Solutio.Items
{
    /// <summary>
    /// День 21. Журнал покупок матча из match_purchases (только чтение, sqlite через DatabaseManager).
    /// Имя предмета берётся из items по id_item. Вызывается с экрана итогов по кнопке «ПОЛНАЯ ИСТОРИЯ МАТЧА».
    /// </summary>
    public static class MatchPurchaseLog
    {
        private const string LogTag = "<color=#307082>[MatchLog]</color>";

        private const string Sql =
            "SELECT p.battle_time, p.hero_name, p.action_type, p.gold_delta, COALESCE(i.item_name, '—') AS item_name " +
            "FROM match_purchases p " +
            "LEFT JOIN items i ON i.id_item = p.id_item " +
            "WHERE p.id_match = @id_match " +
            "ORDER BY p.battle_time, p.id_purchase;";

        /// <summary>Строка журнала: время, герой, действие, предмет, золото.</summary>
        public readonly struct Entry
        {
            public readonly double Time;
            public readonly string Hero;
            public readonly string Action;
            public readonly string Item;
            public readonly int GoldDelta;

            public Entry(double time, string hero, string action, string item, int goldDelta)
            {
                Time = time;
                Hero = hero;
                Action = action;
                Item = item;
                GoldDelta = goldDelta;
            }
        }

        /// <summary>Читает журнал матча. Возвращает false, если базы нет или запрос не удался.</summary>
        public static bool TryLoad(DatabaseManager database, int matchId, List<Entry> buffer)
        {
            buffer.Clear();
            if (database == null || matchId <= 0)
            {
                return false;
            }

            try
            {
                using (SqliteConnection connection = database.GetOpenConnection())
                using (SqliteCommand command = new SqliteCommand(Sql, connection))
                {
                    command.Parameters.Add(new SqliteParameter("@id_match", System.Data.DbType.Int32) { Value = matchId });
                    using (SqliteDataReader reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            buffer.Add(new Entry(
                                reader.GetDouble(0),
                                reader.GetString(1),
                                reader.GetString(2),
                                reader.GetString(4),
                                reader.GetInt32(3)));
                        }
                    }
                }

                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"{LogTag} Не удалось прочитать match_purchases: {e.Message}");
                return false;
            }
        }
    }
}
