using System;
using System.Data;
using System.Text.RegularExpressions;
using Mono.Data.Sqlite;
using Solutio.Database;
using UnityEngine;

namespace Solutio.Auth
{
    /// <summary>
    /// Смена имени, пароля и почты пользователя в таблице users.
    /// Только типизированные SqliteParameter, пароль хранится в виде хэша SHA-256.
    /// </summary>
    public static class AccountService
    {
        private static readonly Regex LoginRegex = new Regex(@"^[a-zA-Z0-9_]{3,20}$", RegexOptions.Compiled);

        private static SqliteParameter P(string name, DbType type, object value)
        {
            return new SqliteParameter(name, type) { Value = value };
        }

        public static bool TryLoadEmail(int userId, out string email)
        {
            email = string.Empty;
            if (DatabaseManager.Instance == null || userId <= 0)
            {
                return false;
            }

            object result = DatabaseManager.Instance.ExecuteScalar(
                "SELECT email FROM users WHERE id_user = @id;",
                P("@id", DbType.Int32, userId));

            if (result == null || result == DBNull.Value)
            {
                return false;
            }

            email = result.ToString();
            return true;
        }

        public static bool TryChangeLogin(int userId, string rawLogin, out string error)
        {
            error = string.Empty;
            string login = rawLogin == null ? string.Empty : rawLogin.Trim();

            if (login.Length == 0)
            {
                error = "Введите новое имя!";
                return false;
            }

            if (!LoginRegex.IsMatch(login))
            {
                error = "Имя: 3-20 символов (латиница, цифры и _).";
                return false;
            }

            if (DatabaseManager.Instance == null)
            {
                error = "База данных недоступна!";
                return false;
            }

            object busy = DatabaseManager.Instance.ExecuteScalar(
                "SELECT COUNT(*) FROM users WHERE LOWER(login) = LOWER(@login) AND id_user <> @id;",
                P("@login", DbType.String, login),
                P("@id", DbType.Int32, userId));

            if (busy != null && Convert.ToInt32(busy) > 0)
            {
                error = "Имя уже занято!";
                return false;
            }

            int rows = DatabaseManager.Instance.ExecuteNonQuery(
                "UPDATE users SET login = @login WHERE id_user = @id;",
                P("@login", DbType.String, login),
                P("@id", DbType.Int32, userId));

            if (rows != 1)
            {
                error = "Не удалось сохранить имя.";
                return false;
            }

            AuthController.UpdateCurrentLogin(login);
            return true;
        }

        public static bool TryChangePassword(int userId, string password, string confirm, out string error)
        {
            error = string.Empty;

            if (string.IsNullOrEmpty(password))
            {
                error = "Введите новый пароль!";
                return false;
            }

            if (password.Length < AuthController.MinPasswordLength)
            {
                error = $"Пароль: не менее {AuthController.MinPasswordLength} символов!";
                return false;
            }

            if (!string.Equals(password, confirm, StringComparison.Ordinal))
            {
                error = "Пароли не совпадают!";
                return false;
            }

            if (DatabaseManager.Instance == null)
            {
                error = "База данных недоступна!";
                return false;
            }

            int rows = DatabaseManager.Instance.ExecuteNonQuery(
                "UPDATE users SET password_hash = @hash WHERE id_user = @id;",
                P("@hash", DbType.String, PasswordSecurity.HashPassword(password)),
                P("@id", DbType.Int32, userId));

            if (rows != 1)
            {
                error = "Не удалось сохранить пароль.";
                return false;
            }

            return true;
        }

        public static bool TryChangeEmail(int userId, string rawEmail, out string newEmail, out string error)
        {
            newEmail = string.Empty;

            if (!EmailValidator.ValidateEmail(rawEmail, out string email, out error))
            {
                return false;
            }

            if (DatabaseManager.Instance == null)
            {
                error = "База данных недоступна!";
                return false;
            }

            object busy = DatabaseManager.Instance.ExecuteScalar(
                "SELECT COUNT(*) FROM users WHERE LOWER(email) = LOWER(@email) AND id_user <> @id;",
                P("@email", DbType.String, email),
                P("@id", DbType.Int32, userId));

            if (busy != null && Convert.ToInt32(busy) > 0)
            {
                error = "Этот Email уже используется!";
                return false;
            }

            int rows = DatabaseManager.Instance.ExecuteNonQuery(
                "UPDATE users SET email = @email WHERE id_user = @id;",
                P("@email", DbType.String, email),
                P("@id", DbType.Int32, userId));

            if (rows != 1)
            {
                error = "Не удалось сохранить почту.";
                return false;
            }

            newEmail = email;
            error = string.Empty;
            return true;
        }

        /// <summary>Безвозвратно удаляет аккаунт и все его данные во всех таблицах.</summary>
        public static bool TryDeleteAccount(int userId, out string error)
        {
            error = string.Empty;

            if (userId <= 0)
            {
                error = "Пользователь не определён.";
                return false;
            }

            if (DatabaseManager.Instance == null)
            {
                error = "База данных недоступна!";
                return false;
            }

            if (!DatabaseManager.Instance.DeleteUserCascade(userId))
            {
                error = "Не удалось удалить аккаунт.";
                return false;
            }

            Debug.Log($"<color=#307082><b>[AUTH]</b></color> Аккаунт ID {userId} удалён вместе с историей матчей, покупками и настройками.");
            return true;
        }
    }
}
