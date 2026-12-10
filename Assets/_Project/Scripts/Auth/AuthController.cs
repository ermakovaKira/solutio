using System;
using System.Data;
using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Mono.Data.Sqlite;
using Solutio.Database;
using UnityEngine;

namespace Solutio.Auth
{
    /// <summary>
    /// Центральный синглтон управления аутентификацией, SMTP-верификацией
    /// и безопасной регистрацией пользователей в базе данных SQLite.
    /// Потокобезопасная архитектура для Unity 6.
    /// </summary>
    public sealed class AuthController : MonoBehaviour
    {
        public static AuthController Instance { get; private set; }

        // Данные текущей активной сессии авторизованного игрока
        public static int CurrentUserId { get; private set; } = -1;
        public static string CurrentUserLogin { get; private set; } = string.Empty;

        [Header("SMTP Server Configuration")]
        [SerializeField] private string smtpHost = "smtp.mail.ru";
        [SerializeField] private int smtpPort = 2525;
        [SerializeField] private bool enableSsl = true;
        [SerializeField] private string senderEmail = "solutio.auth@mail.ru";
        [SerializeField] private string senderPassword = "";
        [SerializeField] private string senderDisplayName = "Solutio: Dark Fantasy";

        [Header("Security & Timeout Settings")]
        [SerializeField] private float codeLifetimeSeconds = 300f;
        [Tooltip("Сколько секунд после подтверждения кода сброса пользователь может задать новый пароль.")]
        [SerializeField] private float passwordResetWindowSeconds = 600f;
        [SerializeField] private bool mockMode = false;

        /// <summary>Минимальная длина пароля — общая для регистрации, входа и сброса.</summary>
        public const int MinPasswordLength = 6;

        /// <summary>Назначение выданного кода: код сброса не может завершить регистрацию и наоборот.</summary>
        private enum VerificationPurpose
        {
            None,
            Registration,
            PasswordReset
        }

        // Временный буфер верификации
        private string _activeTargetEmail = string.Empty;
        private string _activeGeneratedCode = string.Empty;
        private DateTime _codeExpirationTimestamp;
        private VerificationPurpose _activeCodePurpose = VerificationPurpose.None;
        private bool _isCurrentlySending;

        // Подтвержденный сброс пароля: менять пароль можно только этой почте и только до истечения окна
        private string _verifiedResetEmail = string.Empty;
        private DateTime _verifiedResetExpirationTimestamp;

        // Данные кандидата на регистрацию (пароль хранится ТОЛЬКО в виде хэша SHA-256)
        private string _pendingLogin = string.Empty;
        private string _pendingEmail = string.Empty;
        private string _pendingPasswordHash = string.Empty;
        private bool _isRegistrationPending = false;

        // События жизненного цикла
        public event Action<string> OnCodeSentSuccessfully;
        public event Action<string> OnCodeSendFailed;
        public event Action<string> OnEmailVerified;
        public event Action<int, string> OnUserRegisteredSuccessfully;
        public event Action<int, string> OnUserAuthenticated;
        public event Action<string> OnRegistrationDatabaseError;

        /// <summary>True, если код сброса подтвержден и окно смены пароля еще открыто.</summary>
        public bool HasVerifiedPasswordReset =>
            !string.IsNullOrEmpty(_verifiedResetEmail) && DateTime.UtcNow <= _verifiedResetExpirationTimestamp;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            ServicePointManager.ServerCertificateValidationCallback = (sender, certificate, chain, sslPolicyErrors) => true;
        }

        #region Authentication (Login Flow)

        /// <summary>
        /// Выполняет аутентификацию пользователя в базе данных через проверку хэша SHA-256.
        /// </summary>
        public bool TryAuthenticate(string login, string rawPassword, out int userId, out string errorMessage)
        {
            userId = -1;
            errorMessage = string.Empty;

            if (DatabaseManager.Instance == null)
            {
                errorMessage = "Сервис базы данных недоступен!";
                return false;
            }

            try
            {
                const string query = "SELECT id_user, password_hash FROM users WHERE LOWER(login) = LOWER(@login);";
                DataTable dt = DatabaseManager.Instance.ExecuteQuery(query, new SqliteParameter("@login", login.Trim()));

                if (dt == null || dt.Rows.Count == 0)
                {
                    errorMessage = "Пользователь не найден!";
                    return false;
                }

                string storedHash = dt.Rows[0]["password_hash"].ToString();
                int foundId = Convert.ToInt32(dt.Rows[0]["id_user"]);

                // Криптографическая сверка SHA-256 хэша
                if (!PasswordSecurity.VerifyPassword(rawPassword, storedHash))
                {
                    errorMessage = "Неверный пароль!";
                    return false;
                }

                // Фиксация сессии
                userId = foundId;
                CurrentUserId = foundId;
                CurrentUserLogin = login.Trim();
                SessionStore.Save(foundId);

                Debug.Log($"<color=#00FF66><b>[AUTH SUCCESS]</b> Пользователь <b>{CurrentUserLogin}</b> (ID: {CurrentUserId}) успешно вошел в мир Solutio!</color>");
                OnUserAuthenticated?.Invoke(CurrentUserId, CurrentUserLogin);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[AuthController] Ошибка авторизации: {ex.Message}");
                errorMessage = "Ошибка обращения к базе данных.";
                return false;
            }
        }
        /// <summary>
        /// Завершает сессию активного пользователя.
        /// </summary>
        public void SignOut()
        {
            if (CurrentUserId > 0)
            {
                Debug.Log($"<color=#307082><b>[AUTH]</b></color> Пользователь <b>{CurrentUserLogin}</b> (ID: {CurrentUserId}) завершил сессию.");
            }

            CurrentUserId = -1;
            CurrentUserLogin = string.Empty;
            SessionStore.Clear();
        }

        /// <summary>Обновляет логин активной сессии после его смены в настройках аккаунта.</summary>
        public static void UpdateCurrentLogin(string login)
        {
            if (CurrentUserId > 0 && !string.IsNullOrWhiteSpace(login))
            {
                CurrentUserLogin = login.Trim();
            }
        }

        /// <summary>
        /// Восстанавливает сессию пользователя, сохранённую на устройстве (если он ещё есть в базе).
        /// </summary>
        public bool TryRestoreSession(out int userId, out string userLogin)
        {
            userId = -1;
            userLogin = string.Empty;

            if (DatabaseManager.Instance == null || !SessionStore.TryLoad(out int savedId))
            {
                return false;
            }

            try
            {
                const string query = "SELECT login FROM users WHERE id_user = @id;";
                object result = DatabaseManager.Instance.ExecuteScalar(query, new SqliteParameter("@id", savedId));

                if (result == null || result == DBNull.Value)
                {
                    SessionStore.Clear();
                    return false;
                }

                userId = savedId;
                userLogin = result.ToString();
                CurrentUserId = userId;
                CurrentUserLogin = userLogin;
                OnUserAuthenticated?.Invoke(userId, userLogin);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[AuthController] Ошибка восстановления сессии: {ex.Message}");
                return false;
            }
        }
        #endregion

        #region Security & Code Generation

        /// <summary>
        /// Криптостойкая генерация 6-значного числового кода.
        /// </summary>
        public string GenerateSecureCode()
        {
            byte[] randomNumber = new byte[4];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(randomNumber);
            }

            int value = Math.Abs(BitConverter.ToInt32(randomNumber, 0));
            int code = 100000 + (value % 900000);
            return code.ToString("D6");
        }

        #endregion

        #region Pre-Validation Database Checks

        /// <summary>
        /// Проверяет доступность логина и email в базе данных SQLite через параметризированные запросы.
        /// </summary>
        public bool ValidateCredentialsAvailability(string login, string email, out string conflictError)
        {
            conflictError = string.Empty;

            if (DatabaseManager.Instance == null)
            {
                conflictError = "База данных недоступна!";
                return false;
            }

            try
            {
                string checkLoginQuery = "SELECT COUNT(*) FROM users WHERE LOWER(login) = LOWER(@login);";
                object loginCount = DatabaseManager.Instance.ExecuteScalar(
                    checkLoginQuery,
                    new SqliteParameter("@login", login.Trim())
                );

                if (loginCount != null && Convert.ToInt32(loginCount) > 0)
                {
                    conflictError = "Имя уже занято!";
                    return false;
                }

                string checkEmailQuery = "SELECT COUNT(*) FROM users WHERE LOWER(email) = LOWER(@email);";
                object emailCount = DatabaseManager.Instance.ExecuteScalar(
                    checkEmailQuery,
                    new SqliteParameter("@email", email.Trim().ToLowerInvariant())
                );

                if (emailCount != null && Convert.ToInt32(emailCount) > 0)
                {
                    conflictError = "Этот Email уже используется!";
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[AuthController] Ошибка проверки уникальности в БД: {ex.Message}");
                conflictError = "Ошибка обращения к базе данных.";
                return false;
            }
        }

        #endregion

        #region Registration & Verification Flow

        public async Task<bool> StartRegistrationAsync(string login, string email, string rawPassword)
        {
            if (_isCurrentlySending)
            {
                OnCodeSendFailed?.Invoke("Отправка уже выполняется, подождите...");
                return false;
            }

            if (!EmailValidator.ValidateEmail(email, out string sanitizedEmail, out string validationError))
            {
                OnCodeSendFailed?.Invoke(validationError);
                return false;
            }

            if (!ValidateCredentialsAvailability(login, sanitizedEmail, out string conflictError))
            {
                OnCodeSendFailed?.Invoke(conflictError);
                return false;
            }

            _pendingLogin = login.Trim();
            _pendingEmail = sanitizedEmail;
            _pendingPasswordHash = PasswordSecurity.HashPassword(rawPassword);
            _isRegistrationPending = true;

            return await SendVerificationCodeAsync(sanitizedEmail, isPasswordReset: false);
        }

        /// <summary>
        /// Отправляет 6-значный код на почту. События OnCodeSentSuccessfully / OnCodeSendFailed
        /// вызываются только для регистрации (на них подписана форма регистрации);
        /// сброс пароля работает по возвращаемому значению, чтобы не открывать панель кода регистрации.
        /// </summary>
        public async Task<bool> SendVerificationCodeAsync(string targetEmail, bool isPasswordReset = false)
        {
            if (_isCurrentlySending)
            {
                if (!isPasswordReset) OnCodeSendFailed?.Invoke("Отправка уже выполняется, подождите...");
                return false;
            }

            if (!EmailValidator.ValidateEmail(targetEmail, out string sanitizedEmail, out string validationError))
            {
                Debug.LogWarning($"[AuthController] Ошибка валидации email: {validationError}");
                if (!isPasswordReset) OnCodeSendFailed?.Invoke(validationError);
                return false;
            }

            _isCurrentlySending = true;
            _activeTargetEmail = sanitizedEmail;
            _activeGeneratedCode = GenerateSecureCode();
            _codeExpirationTimestamp = DateTime.UtcNow.AddSeconds(codeLifetimeSeconds);
            _activeCodePurpose = isPasswordReset ? VerificationPurpose.PasswordReset : VerificationPurpose.Registration;
            ClearVerifiedPasswordReset();

            if (mockMode)
            {
                await Task.Delay(800);
                string modeLabel = isPasswordReset ? "СБРОС ПАРОЛЯ" : "РЕГИСТРАЦИЯ";
                Debug.Log($"<color=#00F0FF><b>[AuthController SMTP MOCK - {modeLabel}]</b></color> Письмо 'отправлено' на: <b>{_activeTargetEmail}</b>\n" +
                          $"<color=#00FF66><b>СЕКРЕТНЫЙ КОД:</b></color> <size=16><b>{_activeGeneratedCode}</b></size> (Действует 5 мин)");

                _isCurrentlySending = false;
                if (!isPasswordReset) OnCodeSentSuccessfully?.Invoke(_activeTargetEmail);
                return true;
            }

            string cleanHost = smtpHost.Trim();
            int port = smtpPort;
            bool ssl = enableSsl;
            string cleanSender = senderEmail.Trim();
            string cleanPass = senderPassword.Replace(" ", "").Trim();
            string displayName = senderDisplayName;
            string recipient = _activeTargetEmail;
            string subject = isPasswordReset
                ? "SOLUTIO — Восстановление доступа к аккаунту"
                : "SOLUTIO — Код подтверждения профиля";
            string body = BuildHtmlEmailBody(_activeGeneratedCode, (int)(codeLifetimeSeconds / 60), isPasswordReset);

            bool sendSuccess = false;
            string failureReason = string.Empty;

            await Task.Run(() =>
            {
                try
                {
                    ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                    ServicePointManager.ServerCertificateValidationCallback = (sender, certificate, chain, sslPolicyErrors) => true;

                    using (MailMessage mail = new MailMessage())
                    {
                        mail.From = new MailAddress(cleanSender, displayName, System.Text.Encoding.UTF8);
                        mail.To.Add(recipient);
                        mail.Subject = subject;
                        mail.SubjectEncoding = System.Text.Encoding.UTF8;
                        mail.Body = body;
                        mail.BodyEncoding = System.Text.Encoding.UTF8;
                        mail.IsBodyHtml = true;

                        using (SmtpClient smtp = new SmtpClient(cleanHost, port))
                        {
                            smtp.DeliveryMethod = SmtpDeliveryMethod.Network;
                            smtp.UseDefaultCredentials = false;
                            smtp.Credentials = new NetworkCredential(cleanSender, cleanPass);
                            smtp.EnableSsl = ssl;
                            smtp.Timeout = 15000;
                            smtp.Send(mail);
                        }
                    }

                    sendSuccess = true;
                }
                catch (Exception ex)
                {
                    failureReason = ex.Message;
                    sendSuccess = false;
                }
            });

            _isCurrentlySending = false;

            if (sendSuccess)
            {
                Debug.Log($"<color=#00FF66>[AuthController] Письмо УСПЕШНО отправлено на {_activeTargetEmail} через SMTP!</color>");
                if (!isPasswordReset) OnCodeSentSuccessfully?.Invoke(_activeTargetEmail);
                return true;
            }
            else
            {
                Debug.LogError($"<color=red>[AuthController SMTP Error]</color> Не удалось отправить письмо: {failureReason}");
                _activeGeneratedCode = string.Empty;
                _activeCodePurpose = VerificationPurpose.None;
                if (!isPasswordReset) OnCodeSendFailed?.Invoke("Ошибка почтового сервера при отправке кода.");
                return false;
            }
        }

        /// <summary>
        /// Проверяет код регистрации и при успехе записывает нового пользователя в users.
        /// Код, выданный для сброса пароля, здесь не принимается.
        /// </summary>
        public bool VerifyCode(string enteredCode, out string errorMessage)
        {
            if (!VerifyCodeCore(enteredCode, VerificationPurpose.Registration, out errorMessage))
            {
                return false;
            }

            if (_isRegistrationPending)
            {
                return CommitRegistrationToDatabase(out errorMessage);
            }

            return true;
        }

        /// <summary>
        /// Проверяет код сброса пароля. При успехе открывает окно смены пароля
        /// (passwordResetWindowSeconds) строго для почты, на которую был выслан код.
        /// Регистрацию не завершает ни при каких условиях.
        /// </summary>
        public bool VerifyPasswordResetCode(string enteredCode, out string errorMessage)
        {
            string verifiedEmail = _activeTargetEmail;

            if (!VerifyCodeCore(enteredCode, VerificationPurpose.PasswordReset, out errorMessage))
            {
                return false;
            }

            _verifiedResetEmail = verifiedEmail;
            _verifiedResetExpirationTimestamp = DateTime.UtcNow.AddSeconds(passwordResetWindowSeconds);
            Debug.Log($"<color=#307082><b>[AuthController]</b></color> Сброс пароля для {_verifiedResetEmail} подтвержден, окно смены пароля — {passwordResetWindowSeconds:0} с.");
            return true;
        }

        private bool VerifyCodeCore(string enteredCode, VerificationPurpose expectedPurpose, out string errorMessage)
        {
            errorMessage = string.Empty;

            if (string.IsNullOrWhiteSpace(_activeGeneratedCode))
            {
                errorMessage = "Код не запрашивался или сессия сброшена!";
                return false;
            }

            if (_activeCodePurpose != expectedPurpose)
            {
                errorMessage = "Этот код выдан для другого действия. Запросите новый код.";
                return false;
            }

            if (DateTime.UtcNow > _codeExpirationTimestamp)
            {
                errorMessage = "Срок действия кода истек! Запросите новый код.";
                return false;
            }

            string cleanEnteredCode = enteredCode?.Trim() ?? string.Empty;

            if (!string.Equals(_activeGeneratedCode, cleanEnteredCode, StringComparison.Ordinal))
            {
                errorMessage = "Неверный код подтверждения!";
                return false;
            }

            Debug.Log($"<color=#00FF66><b>[AuthController]</b> Email {_activeTargetEmail} успешно верифицирован!</color>");
            _activeGeneratedCode = string.Empty;
            _activeCodePurpose = VerificationPurpose.None;
            OnEmailVerified?.Invoke(_activeTargetEmail);
            return true;
        }

        #endregion

        #region Password Reset

        /// <summary>
        /// Проверяет, зарегистрирована ли почта в таблице users (без учета регистра).
        /// </summary>
        public bool IsEmailRegistered(string email, out string errorMessage)
        {
            errorMessage = string.Empty;

            if (DatabaseManager.Instance == null)
            {
                errorMessage = "Сервис базы данных недоступен!";
                return false;
            }

            const string query = "SELECT COUNT(*) FROM users WHERE LOWER(email) = LOWER(@email);";
            object countResult = DatabaseManager.Instance.ExecuteScalar(
                query,
                CreateParameter("@email", DbType.String, (email ?? string.Empty).Trim()));

            if (countResult == null || countResult == DBNull.Value)
            {
                errorMessage = "Ошибка обращения к базе данных.";
                return false;
            }

            if (Convert.ToInt32(countResult) == 0)
            {
                errorMessage = "Аккаунт с таким Email не зарегистрирован!";
                return false;
            }

            return true;
        }

        /// <summary>
        /// Задает новый пароль пользователю, чью почту подтвердил VerifyPasswordResetCode.
        /// Почта берется из внутреннего состояния, а не из UI, — сменить пароль чужому аккаунту нельзя.
        /// Возвращает логин пользователя для автоподстановки на экране входа.
        /// </summary>
        public bool TryResetPassword(string newPassword, out string userLogin, out string errorMessage)
        {
            userLogin = string.Empty;
            errorMessage = string.Empty;

            if (string.IsNullOrEmpty(_verifiedResetEmail))
            {
                errorMessage = "Сначала подтвердите код из письма!";
                return false;
            }

            if (DateTime.UtcNow > _verifiedResetExpirationTimestamp)
            {
                ClearVerifiedPasswordReset();
                errorMessage = "Время на смену пароля истекло. Запросите новый код.";
                return false;
            }

            if (string.IsNullOrEmpty(newPassword) || newPassword.Length < MinPasswordLength)
            {
                errorMessage = $"Пароль должен содержать не менее {MinPasswordLength} символов!";
                return false;
            }

            if (DatabaseManager.Instance == null)
            {
                errorMessage = "Сервис базы данных недоступен!";
                return false;
            }

            const string selectQuery = "SELECT login FROM users WHERE LOWER(email) = LOWER(@email);";
            object loginResult = DatabaseManager.Instance.ExecuteScalar(
                selectQuery,
                CreateParameter("@email", DbType.String, _verifiedResetEmail));

            if (loginResult == null || loginResult == DBNull.Value)
            {
                ClearVerifiedPasswordReset();
                errorMessage = "Аккаунт с этим Email не найден!";
                return false;
            }

            const string updateQuery = "UPDATE users SET password_hash = @password_hash WHERE LOWER(email) = LOWER(@email);";
            int rowsAffected = DatabaseManager.Instance.ExecuteNonQuery(
                updateQuery,
                CreateParameter("@password_hash", DbType.String, PasswordSecurity.HashPassword(newPassword)),
                CreateParameter("@email", DbType.String, _verifiedResetEmail));

            if (rowsAffected != 1)
            {
                Debug.LogError($"[AuthController] Сброс пароля для {_verifiedResetEmail}: изменено строк — {rowsAffected}, ожидалась 1.");
                errorMessage = "Не удалось сохранить новый пароль в базе данных!";
                return false;
            }

            userLogin = loginResult.ToString();
            Debug.Log($"<color=#00FF66><b>[PASSWORD RESET]</b> Пароль пользователя <b>{userLogin}</b> ({_verifiedResetEmail}) обновлен.</color>");
            ClearVerifiedPasswordReset();
            return true;
        }

        /// <summary>
        /// Отменяет незавершенный сброс пароля (закрытие панели): гасит код сброса и окно смены пароля.
        /// Код регистрации, если он активен, не трогает.
        /// </summary>
        public void CancelPasswordReset()
        {
            if (_activeCodePurpose == VerificationPurpose.PasswordReset)
            {
                _activeGeneratedCode = string.Empty;
                _activeCodePurpose = VerificationPurpose.None;
            }

            ClearVerifiedPasswordReset();
        }

        private void ClearVerifiedPasswordReset()
        {
            _verifiedResetEmail = string.Empty;
            _verifiedResetExpirationTimestamp = DateTime.MinValue;
        }

        private static SqliteParameter CreateParameter(string name, DbType type, object value)
        {
            return new SqliteParameter(name, type) { Value = value ?? DBNull.Value };
        }

        #endregion

        #region Registration Commit

        private bool CommitRegistrationToDatabase(out string errorMessage)
        {
            errorMessage = string.Empty;

            if (DatabaseManager.Instance == null)
            {
                errorMessage = "Ошибка: Сервис базы данных недоступен!";
                OnRegistrationDatabaseError?.Invoke(errorMessage);
                return false;
            }

            const string insertQuery = @"
                INSERT INTO users (login, password_hash, email) 
                VALUES (@login, @password_hash, @email);";

            SqliteParameter[] parameters = new SqliteParameter[]
            {
                new SqliteParameter("@login", _pendingLogin),
                new SqliteParameter("@password_hash", _pendingPasswordHash),
                new SqliteParameter("@email", _pendingEmail)
            };

            int rowsAffected = DatabaseManager.Instance.ExecuteNonQuery(insertQuery, parameters);

            if (rowsAffected > 0)
            {
                object lastIdObj = DatabaseManager.Instance.ExecuteScalar("SELECT last_insert_rowid();");
                int newUserId = (lastIdObj != null) ? Convert.ToInt32(lastIdObj) : -1;

                Debug.Log($"<color=#00FF66><b>[DATABASE] ПОЛЬЗОВАТЕЛЬ УСПЕШНО ЗАРЕГИСТРИРОВАН!</b></color>\n" +
                          $"ID: <b>{newUserId}</b> | Логин: <b>{_pendingLogin}</b> | Email: <b>{_pendingEmail}</b>\n" +
                          $"SHA-256 Хэш: <color=#307082>{_pendingPasswordHash}</color>");

                string registeredLogin = _pendingLogin;

                _pendingLogin = string.Empty;
                _pendingEmail = string.Empty;
                _pendingPasswordHash = string.Empty;
                _isRegistrationPending = false;

                OnUserRegisteredSuccessfully?.Invoke(newUserId, registeredLogin);
                return true;
            }
            else
            {
                errorMessage = "Не удалось сохранить учетную запись в базе данных!";
                Debug.LogError($"[AuthController] {errorMessage}");
                OnRegistrationDatabaseError?.Invoke(errorMessage);
                return false;
            }
        }

        #endregion

        #region Dark Fantasy HTML Template

        private string BuildHtmlEmailBody(string code, int lifetimeMinutes, bool isPasswordReset)
        {
            string title = isPasswordReset ? "ВОССТАНОВЛЕНИЕ ДОСТУПА" : "ВЕРИФИКАЦИЯ ПРОФИЛЯ ГЕРОЯ";
            string desc = isPasswordReset
                ? "Древние печати зафиксировали запрос на сброс пароля от вашей учетной записи в <b>Solutio</b>. Введите этот тайный ключ для подтверждения вашей личности:"
                : "Приветствуем в мрачном мире <b>Solutio</b>, путник. Для привязки вашей души к защищенному реестру базы данных введите этот рунический код:";

            return $@"
            <div style='background-color: #05070B; padding: 40px 15px; font-family: Georgia, ""Times New Roman"", serif;'>
                <div style='background-color: #0A0D14; max-width: 520px; margin: 0 auto; border: 2px solid #162530; border-radius: 4px; padding: 35px 25px; box-shadow: 0 0 30px rgba(0, 0, 0, 0.9); text-align: center;'>
                    <div style='color: #307082; font-size: 18px; margin-bottom: 5px; letter-spacing: 6px;'>❖ ❖ ❖</div>
                    <h1 style='color: #E6F4F8; font-size: 32px; font-weight: bold; letter-spacing: 8px; margin: 5px 0 0 0; text-transform: uppercase;'>SOLUTIO</h1>
                    <p style='color: #4A6E7D; font-size: 11px; letter-spacing: 3px; margin: 5px 0 15px 0; text-transform: uppercase;'>ТАКТИЧЕСКИЙ СИМУЛЯТОР // ВРАТА ТЬМЫ</p>
                    <div style='color: #307082; font-size: 14px; margin: 15px 0 25px 0;'>─── ✦ {title} ✦ ───</div>
                    <p style='color: #A0B2C6; font-size: 14px; line-height: 1.6; text-align: left; margin: 0 10px 25px 10px;'>
                        {desc}
                    </p>
                    <div style='background-color: #06080E; border: 1px solid #307082; border-radius: 4px; padding: 20px 10px; margin: 0 10px 25px 10px; box-shadow: inset 0 0 15px rgba(0,0,0,0.8);'>
                        <span style='font-family: ""Courier New"", monospace; font-size: 36px; font-weight: bold; letter-spacing: 12px; color: #4DA3B8; text-shadow: 0 0 10px rgba(48, 112, 130, 0.8); display: inline-block; padding-left: 12px;'>
                            {code}
                        </span>
                    </div>
                    <p style='color: #556677; font-size: 12px; margin: 0 10px 20px 10px; line-height: 1.4;'>
                        Печать рассеется через <span style='color: #307082; font-weight: bold;'>{lifetimeMinutes} минут</span>. Если этот зов потревожил вас по ошибке — просто проигнорируйте его, ваши тайны останутся нетронутыми.
                    </p>
                    <div style='border-top: 1px solid #14202B; margin: 25px 20px 15px 20px;'></div>
                    <p style='color: #384552; font-size: 10px; letter-spacing: 2px; margin: 0;'>© 2026 SOLUTIO GAME ENGINE. ВСЕ ПРАВА ЗАЩИЩЕНЫ.</p>
                </div>
            </div>";
        }

        #endregion
    }
}