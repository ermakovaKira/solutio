using UnityEngine;

namespace Solutio.Auth
{
    /// <summary>
    /// Хранит на устройстве идентификатор вошедшего пользователя (PlayerPrefs).
    /// Запись остаётся, пока пользователь не нажмёт «Выйти из аккаунта».
    /// Пароль на устройстве не хранится.
    /// </summary>
    public static class SessionStore
    {
        private const string UserIdKey = "solutio.session.user_id";

        public static void Save(int userId)
        {
            if (userId <= 0)
            {
                return;
            }

            PlayerPrefs.SetInt(UserIdKey, userId);
            PlayerPrefs.Save();
        }

        public static bool TryLoad(out int userId)
        {
            userId = PlayerPrefs.GetInt(UserIdKey, -1);
            return userId > 0;
        }

        public static void Clear()
        {
            PlayerPrefs.DeleteKey(UserIdKey);
            PlayerPrefs.Save();
        }
    }
}
