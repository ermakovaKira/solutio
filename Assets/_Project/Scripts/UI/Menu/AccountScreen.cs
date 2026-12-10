using System;
using DG.Tweening;
using Solutio.Auth;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Solutio.UI.Menu
{
    /// <summary>Настройки аккаунта: смена имени, пароля, почты и выход из аккаунта.</summary>
    public sealed class AccountScreen : MenuScreen
    {
        private static readonly Layout L = new Layout(900f, 507f);

        private TMP_InputField _login;
        private TMP_InputField _password;
        private TMP_InputField _confirm;
        private TMP_InputField _email;
        private TextMeshProUGUI _status;

        public event Action OnLogoutRequested;

        protected override void Build()
        {
            MenuUi.Background(Root, "Bg_Account");

            AddLabel("Имя пользователя", 106f);
            _login = AddInput("Login", 121f, 146f, 635f, false, 20);
            AddButton("Сменить имя", "Btn_Teal_S", 262f, 148f, 406f, 175f, ChangeLogin);

            AddLabel("Новый пароль", 180f);
            _password = AddInput("Password", 195f, 218f, 635f, true, 64);

            AddLabel("Подтверждение пароля", 223f);
            _confirm = AddInput("Confirm", 238f, 261f, 635f, true, 64);
            AddButton("Сменить пароль", "Btn_Teal_S", 262f, 266f, 406f, 293f, ChangePassword);

            AddLabel("Привязанная почта", 301f);
            _email = AddInput("Email", 316f, 340f, 518f, false, 100);
            AddButton("Изменить", "Btn_Teal_S2", 527f, 315f, 635f, 341f, ChangeEmail);

            Button logout = MenuUi.MakeButton(Root, "LogoutButton", "Btn_Red", "Выйти из аккаунта", 36f);
            L.Place((RectTransform)logout.transform, 262f, 347f, 635f, 373f);
            logout.onClick.AddListener(() => OnLogoutRequested?.Invoke());

            _status = MenuUi.Text(Root, "Status", string.Empty, 32f, MenuUi.Light, TextAlignmentOptions.Center);
            L.Place(_status.rectTransform, 250f, 376f, 650f, 392f);
            MenuUi.Fit(_status, 14f);

            AttachReset(_login);
            AttachReset(_password);
            AttachReset(_confirm);
            AttachReset(_email);

            AddBack(L, 22f, 414f, 174f, 456f);
        }

        private void AttachReset(TMP_InputField input)
        {
            input.onValueChanged.AddListener(_ =>
            {
                Tint(input, Color.white);
                if (_status.color == MenuUi.Bad)
                {
                    _status.text = string.Empty;
                }
            });
        }

        private static void Tint(TMP_InputField input, Color color)
        {
            Image image = input.targetGraphic as Image;
            if (image != null)
            {
                image.color = color;
            }
        }

        /// <summary>Ошибка: красная подсветка поля, встряска и сообщение (как в форме регистрации).</summary>
        private void Fail(TMP_InputField field, string message)
        {
            Tint(field, new Color(1f, 0.45f, 0.45f, 1f));
            RectTransform rt = (RectTransform)field.transform;
            DOTween.Kill(rt, true);
            rt.DOShakeAnchorPos(0.3f, new Vector2(10f, 0f), 18, 90f, false, true)
                .SetUpdate(true)
                .SetRecyclable(false);
            SetStatus(message, false);
        }

        private void AddLabel(string text, float y)
        {
            TextMeshProUGUI label = MenuUi.Text(Root, "Label", text, 28f, MenuUi.Light, TextAlignmentOptions.MidlineLeft);
            L.Place(label.rectTransform, 264f, y, 635f, y + 14f);
        }

        private TMP_InputField AddInput(string name, float y0, float y1, float x1, bool password, int limit)
        {
            TMP_InputField input = MenuUi.MakeInput(Root, name, string.Empty, password, limit);
            L.Place((RectTransform)input.transform, 262f, y0, x1, y1);
            return input;
        }

        private void AddButton(string label, string sprite, float x0, float y0, float x1, float y1, UnityEngine.Events.UnityAction action)
        {
            Button button = MenuUi.MakeButton(Root, "Btn_" + label, sprite, label, 30f);
            L.Place((RectTransform)button.transform, x0, y0, x1, y1);
            MenuUi.Fit(button.GetComponentInChildren<TextMeshProUGUI>(), 18f);
            button.onClick.AddListener(action);
        }

        protected override void OnBeforeShow()
        {
            _login.text = AuthController.CurrentUserLogin;
            _password.text = string.Empty;
            _confirm.text = string.Empty;
            _email.text = AccountService.TryLoadEmail(AuthController.CurrentUserId, out string email) ? email : string.Empty;
            Tint(_login, Color.white);
            Tint(_password, Color.white);
            Tint(_confirm, Color.white);
            Tint(_email, Color.white);
            SetStatus(string.Empty, true);
        }

        private void ChangeLogin()
        {
            if (AccountService.TryChangeLogin(AuthController.CurrentUserId, _login.text, out string error))
            {
                _login.text = AuthController.CurrentUserLogin;
                SetStatus("Имя изменено.", true);
            }
            else
            {
                Fail(_login, error);
            }
        }

        private void ChangePassword()
        {
            if (AccountService.TryChangePassword(AuthController.CurrentUserId, _password.text, _confirm.text, out string error))
            {
                _password.text = string.Empty;
                _confirm.text = string.Empty;
                SetStatus("Пароль изменён.", true);
            }
            else
            {
                Fail(error.Contains("совпадают") ? _confirm : _password, error);
            }
        }

        private void ChangeEmail()
        {
            if (AccountService.TryChangeEmail(AuthController.CurrentUserId, _email.text, out string email, out string error))
            {
                _email.text = email;
                SetStatus("Почта изменена.", true);
            }
            else
            {
                Fail(_email, error);
            }
        }

        private void SetStatus(string text, bool ok)
        {
            _status.text = text;
            _status.color = ok ? MenuUi.Good : MenuUi.Bad;
        }
    }
}
