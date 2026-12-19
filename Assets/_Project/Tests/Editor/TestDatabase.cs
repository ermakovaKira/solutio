using System;
using System.IO;
using System.Reflection;
using Mono.Data.Sqlite;
using Solutio.Database;
using UnityEngine;

namespace Solutio.Tests
{
    /// <summary>
    /// Временная копия solutio_game.db для интеграционных тестов. Оригинал не открывается на запись:
    /// файл копируется в temp, строка подключения DatabaseManager подменяется рефлексией.
    /// Создаётся в SetUp, удаляется в TearDown через Dispose.
    /// </summary>
    public sealed class TestDatabase : IDisposable
    {
        private const string SourceRelativePath = "StreamingAssets/solutio_game.db";

        private static readonly FieldInfo ConnectionStringField =
            typeof(DatabaseManager).GetField("_connectionString", BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly PropertyInfo InstanceProperty =
            typeof(DatabaseManager).GetProperty("Instance", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);

        private readonly GameObject _host;

        public string FilePath { get; }

        public DatabaseManager Db { get; }

        public TestDatabase()
        {
            string source = Path.Combine(Application.dataPath, SourceRelativePath);
            FilePath = Path.Combine(Path.GetTempPath(), "solutio_test_" + Guid.NewGuid().ToString("N") + ".db");
            File.Copy(source, FilePath, true);

            // Сбрасываем синглтон, чтобы Awake не уничтожил новый экземпляр как дубликат.
            InstanceProperty.SetValue(null, null);

            _host = new GameObject("TestDatabaseHost");
            Db = _host.AddComponent<DatabaseManager>();
            ConnectionStringField.SetValue(Db, "URI=file:" + FilePath);
            InstanceProperty.SetValue(null, Db);
        }

        public void Dispose()
        {
            InstanceProperty.SetValue(null, null);

            if (_host != null)
            {
                UnityEngine.Object.DestroyImmediate(_host);
            }

            try
            {
                if (File.Exists(FilePath))
                {
                    File.Delete(FilePath);
                }
            }
            catch (IOException)
            {
                // Файл может ещё держать соединение пула; временная папка очистится системой.
            }
        }

        public static SqliteParameter Int(string name, int value)
        {
            return new SqliteParameter(name, System.Data.DbType.Int32) { Value = value };
        }

        public static SqliteParameter Text(string name, string value)
        {
            return new SqliteParameter(name, System.Data.DbType.String) { Value = value };
        }

        public int SeedUser(string login)
        {
            Db.ExecuteNonQuery(
                "INSERT INTO users (login, password_hash, email) VALUES (@login, 'hash', @email);",
                Text("@login", login),
                Text("@email", login + "@test.local"));
            return UserIdOf(login);
        }

        public int UserIdOf(string login)
        {
            return Convert.ToInt32(Db.ExecuteScalar("SELECT id_user FROM users WHERE login = @login;", Text("@login", login)));
        }

        public int SeedMatch(int userId, string result = "Win", int points = 100, string map = "CathedralRuins")
        {
            Db.ExecuteNonQuery(
                "INSERT INTO match_history (id_user, map_name, ai_difficulty, match_result, total_points, kills, deaths, assists) " +
                "VALUES (@user, @map, 'Normal', @result, @points, 1, 0, 0);",
                Int("@user", userId),
                Text("@map", map),
                Text("@result", result),
                Int("@points", points));

            return Convert.ToInt32(Db.ExecuteScalar(
                "SELECT MAX(id_match) FROM match_history WHERE id_user = @user;",
                Int("@user", userId)));
        }

        public void SeedPurchase(int matchId, int userId, int itemId)
        {
            Db.ExecuteNonQuery(
                "INSERT INTO match_purchases (id_match, id_user, hero_name, id_item, action_type, gold_delta, battle_time) " +
                "VALUES (@match, @user, 'Тестовый герой', @item, 'Buy', -50, 1.0);",
                Int("@match", matchId),
                Int("@user", userId),
                Int("@item", itemId));
        }

        public void SeedSettings(int userId)
        {
            Db.ExecuteNonQuery("INSERT INTO user_settings (id_user) VALUES (@user);", Int("@user", userId));
        }

        public int FirstItemId()
        {
            return Convert.ToInt32(Db.ExecuteScalar("SELECT MIN(id_item) FROM items;"));
        }

        public int CountUser(int userId)
        {
            return CountScalar("SELECT COUNT(*) FROM users WHERE id_user = @id;", Int("@id", userId));
        }

        /// <summary>Строки таблицы с колонкой id_user (match_history, match_purchases, user_settings). Имя таблицы — только константы.</summary>
        public int CountRows(string table, int userId)
        {
            return CountScalar("SELECT COUNT(*) FROM " + table + " WHERE id_user = @id;", Int("@id", userId));
        }

        public int CountMatch(int matchId)
        {
            return CountScalar("SELECT COUNT(*) FROM match_history WHERE id_match = @id;", Int("@id", matchId));
        }

        public int CountPurchases(int matchId)
        {
            return CountScalar("SELECT COUNT(*) FROM match_purchases WHERE id_match = @id;", Int("@id", matchId));
        }

        private int CountScalar(string sql, params SqliteParameter[] parameters)
        {
            return Convert.ToInt32(Db.ExecuteScalar(sql, parameters));
        }
    }
}
