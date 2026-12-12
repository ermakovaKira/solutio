using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using Mono.Data.Sqlite;
using Solutio.Database;

namespace Solutio.Settings
{
    /// <summary>Строка списка матчей пользователя.</summary>
    public readonly struct MatchRow
    {
        public readonly int Id;
        public readonly string Date;
        public readonly string Map;
        public readonly string Difficulty;
        public readonly string Result;
        public readonly int Points;

        public MatchRow(int id, string date, string map, string difficulty, string result, int points)
        {
            Id = id;
            Date = date;
            Map = map;
            Difficulty = difficulty;
            Result = result;
            Points = points;
        }

        public bool IsWin => Result == "Win";
    }

    /// <summary>Строка таблицы игроков по эффективности.</summary>
    public readonly struct PlayerRow
    {
        public readonly int UserId;
        public readonly string Login;
        public readonly int Matches;
        public readonly int Wins;
        public readonly int AveragePoints;

        public PlayerRow(int userId, string login, int matches, int wins, int averagePoints)
        {
            UserId = userId;
            Login = login;
            Matches = matches;
            Wins = wins;
            AveragePoints = averagePoints;
        }
    }

    public readonly struct RecordRow
    {
        public readonly int UserId;
        public readonly string Login;
        public readonly string Map;
        public readonly string Difficulty;
        public readonly int Points;

        public RecordRow(int userId, string login, string map, string difficulty, int points)
        {
            UserId = userId;
            Login = login;
            Map = map;
            Difficulty = difficulty;
            Points = points;
        }
    }

    /// <summary>
    /// Чтение статистики матчей из match_history (только SELECT, типизированные параметры).
    /// </summary>
    public static class MatchStatsRepository
    {
        public const int MaxRows = 200;

        private const string UserMatchesQuery =
            "SELECT id_match, match_date, map_name, ai_difficulty, match_result, total_points " +
            "FROM match_history WHERE id_user = @id_user " +
            "ORDER BY match_date DESC, id_match DESC LIMIT @limit;";

        private const string LeaderboardQuery =
            "SELECT u.id_user, u.login, COUNT(m.id_match) AS matches, " +
            "SUM(CASE WHEN m.match_result = 'Win' THEN 1 ELSE 0 END) AS wins, " +
            "AVG(m.total_points) AS avg_points " +
            "FROM users u JOIN match_history m ON m.id_user = u.id_user " +
            "GROUP BY u.id_user, u.login " +
            "ORDER BY avg_points DESC, wins DESC, matches DESC LIMIT @limit;";

        private const string RecordsQuery =
            "SELECT u.id_user, u.login, m.map_name, m.ai_difficulty, m.total_points " +
            "FROM match_history m JOIN users u ON u.id_user = m.id_user " +
            "WHERE m.id_match = (SELECT m2.id_match FROM match_history m2 WHERE m2.id_user = m.id_user " +
            "ORDER BY m2.total_points DESC, m2.id_match ASC LIMIT 1) " +
            "ORDER BY m.total_points DESC, m.id_match ASC LIMIT @limit;";

        public static bool LoadRecords(DatabaseManager database, List<RecordRow> buffer)
        {
            buffer.Clear();
            if (database == null)
            {
                return false;
            }

            DataTable table = database.ExecuteQuery(
                RecordsQuery,
                new SqliteParameter("@limit", DbType.Int32) { Value = MaxRows });

            foreach (DataRow row in table.Rows)
            {
                buffer.Add(new RecordRow(
                    Convert.ToInt32(row["id_user"]),
                    Convert.ToString(row["login"]),
                    MapName(Convert.ToString(row["map_name"])),
                    DifficultyName(Convert.ToString(row["ai_difficulty"])),
                    Convert.ToInt32(row["total_points"])));
            }

            return true;
        }

        public static bool LoadUserMatches(DatabaseManager database, int userId, List<MatchRow> buffer)
        {
            buffer.Clear();
            if (database == null || userId <= 0)
            {
                return false;
            }

            DataTable table = database.ExecuteQuery(
                UserMatchesQuery,
                new SqliteParameter("@id_user", DbType.Int32) { Value = userId },
                new SqliteParameter("@limit", DbType.Int32) { Value = MaxRows });

            foreach (DataRow row in table.Rows)
            {
                buffer.Add(new MatchRow(
                    Convert.ToInt32(row["id_match"]),
                    FormatDate(row["match_date"]),
                    MapName(Convert.ToString(row["map_name"])),
                    DifficultyName(Convert.ToString(row["ai_difficulty"])),
                    Convert.ToString(row["match_result"]),
                    Convert.ToInt32(row["total_points"])));
            }

            return true;
        }

        public static bool LoadLeaderboard(DatabaseManager database, List<PlayerRow> buffer)
        {
            buffer.Clear();
            if (database == null)
            {
                return false;
            }

            DataTable table = database.ExecuteQuery(
                LeaderboardQuery,
                new SqliteParameter("@limit", DbType.Int32) { Value = MaxRows });

            foreach (DataRow row in table.Rows)
            {
                buffer.Add(new PlayerRow(
                    Convert.ToInt32(row["id_user"]),
                    Convert.ToString(row["login"]),
                    Convert.ToInt32(row["matches"]),
                    Convert.ToInt32(row["wins"]),
                    (int)Math.Round(Convert.ToDouble(row["avg_points"], CultureInfo.InvariantCulture))));
            }

            return true;
        }

        private static string FormatDate(object value)
        {
            if (value is DateTime date)
            {
                return date.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);
            }

            string raw = Convert.ToString(value, CultureInfo.InvariantCulture);
            return DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime parsed)
                ? parsed.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture)
                : raw;
        }

        private static string MapName(string key)
        {
            IReadOnlyList<MapDefinition> maps = MatchCatalog.Maps;
            for (int i = 0; i < maps.Count; i++)
            {
                if (maps[i].Key == key)
                {
                    return maps[i].DisplayName;
                }
            }

            return key;
        }

        private static string DifficultyName(string raw)
        {
            return MatchCatalog.TryParseDifficulty(raw, out AiDifficulty difficulty)
                ? MatchCatalog.GetDifficultyDisplayName(difficulty)
                : raw;
        }
    }
}
