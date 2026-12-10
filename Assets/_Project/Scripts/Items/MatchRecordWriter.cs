using System;
using System.Collections.Generic;
using System.Data;
using Mono.Data.Sqlite;
using Solutio.Database;
using UnityEngine;

namespace Solutio.Items
{
    /// <summary>Итоговая строка матча для таблицы match_history.</summary>
    public readonly struct MatchRecord
    {
        public readonly int UserId;
        public readonly string MapName;
        public readonly string AiDifficulty;
        public readonly string Result;
        public readonly int TotalPoints;
        public readonly int Kills;
        public readonly int Deaths;
        public readonly int Assists;

        public MatchRecord(int userId, string mapName, string aiDifficulty, string result, int totalPoints, int kills, int deaths, int assists)
        {
            UserId = userId;
            MapName = mapName;
            AiDifficulty = aiDifficulty;
            Result = result;
            TotalPoints = totalPoints;
            Kills = kills;
            Deaths = deaths;
            Assists = assists;
        }
    }

    /// <summary>
    /// День 20. Пакетная запись итога боя в SQLite одной транзакцией: строка match_history и все покупки из буфера
    /// (match_purchases) с полученным id_match. Любая ошибка откатывает всё. Только типизированные SqliteParameter.
    /// </summary>
    public static class MatchRecordWriter
    {
        private const string LogTag = "<color=#6FB5A0>[Inventory]</color>";

        private const string InsertMatchSql =
            "INSERT INTO match_history (id_user, map_name, ai_difficulty, match_result, total_points, kills, deaths, assists) " +
            "VALUES (@id_user, @map_name, @ai_difficulty, @match_result, @total_points, @kills, @deaths, @assists); " +
            "SELECT last_insert_rowid();";

        private const string InsertPurchaseSql =
            "INSERT INTO match_purchases (id_match, id_user, hero_name, id_item, action_type, gold_delta, battle_time) " +
            "VALUES (@id_match, @id_user, @hero_name, @id_item, @action_type, @gold_delta, @battle_time);";

        /// <summary>Записывает матч и покупки. false — запись не удалась (ничего не сохранено).</summary>
        public static bool TryWrite(DatabaseManager database, in MatchRecord match, IReadOnlyList<ItemTransaction> log, out int matchId)
        {
            matchId = -1;
            if (database == null)
            {
                return false;
            }

            try
            {
                using (SqliteConnection connection = database.GetOpenConnection())
                using (SqliteTransaction transaction = connection.BeginTransaction())
                {
                    try
                    {
                        using (SqliteCommand insertMatch = new SqliteCommand(InsertMatchSql, connection, transaction))
                        {
                            insertMatch.Parameters.Add(Param("@id_user", DbType.Int32, match.UserId));
                            insertMatch.Parameters.Add(Param("@map_name", DbType.String, match.MapName));
                            insertMatch.Parameters.Add(Param("@ai_difficulty", DbType.String, match.AiDifficulty));
                            insertMatch.Parameters.Add(Param("@match_result", DbType.String, match.Result));
                            insertMatch.Parameters.Add(Param("@total_points", DbType.Int32, match.TotalPoints));
                            insertMatch.Parameters.Add(Param("@kills", DbType.Int32, match.Kills));
                            insertMatch.Parameters.Add(Param("@deaths", DbType.Int32, match.Deaths));
                            insertMatch.Parameters.Add(Param("@assists", DbType.Int32, match.Assists));
                            matchId = Convert.ToInt32(insertMatch.ExecuteScalar());
                        }

                        if (log != null && log.Count > 0)
                        {
                            using (SqliteCommand insertPurchase = new SqliteCommand(InsertPurchaseSql, connection, transaction))
                            {
                                SqliteParameter pMatch = Param("@id_match", DbType.Int32, matchId);
                                SqliteParameter pUser = Param("@id_user", DbType.Int32, match.UserId);
                                SqliteParameter pHero = Param("@hero_name", DbType.String, string.Empty);
                                SqliteParameter pItem = Param("@id_item", DbType.Int32, 0);
                                SqliteParameter pAction = Param("@action_type", DbType.String, string.Empty);
                                SqliteParameter pGold = Param("@gold_delta", DbType.Int32, 0);
                                SqliteParameter pTime = Param("@battle_time", DbType.Double, 0.0);
                                insertPurchase.Parameters.Add(pMatch);
                                insertPurchase.Parameters.Add(pUser);
                                insertPurchase.Parameters.Add(pHero);
                                insertPurchase.Parameters.Add(pItem);
                                insertPurchase.Parameters.Add(pAction);
                                insertPurchase.Parameters.Add(pGold);
                                insertPurchase.Parameters.Add(pTime);

                                for (int i = 0; i < log.Count; i++)
                                {
                                    ItemTransaction row = log[i];
                                    pHero.Value = row.HeroName ?? string.Empty;
                                    pItem.Value = row.ItemId;
                                    pAction.Value = row.Action.ToString();
                                    pGold.Value = row.GoldDelta;
                                    pTime.Value = (double)row.BattleTime;
                                    insertPurchase.ExecuteNonQuery();
                                }
                            }
                        }

                        transaction.Commit();
                        return true;
                    }
                    catch
                    {
                        transaction.Rollback();
                        throw;
                    }
                }
            }
            catch (Exception ex)
            {
                matchId = -1;
                Debug.LogError($"{LogTag} Пакетная запись матча не удалась, транзакция отменена: {ex.Message}");
                return false;
            }
        }

        private static SqliteParameter Param(string name, DbType type, object value)
        {
            return new SqliteParameter(name, type) { Value = value };
        }
    }
}
