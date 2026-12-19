using System;
using DG.Tweening;
using Solutio.Auth;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Solutio.UI.Menu
{
    /// <summary>Настройки аккаунта: смена имени, пароля, почты, выход из аккаунта и удаление аккаунта.</summary>
    public sealed class AccountScreen : MenuScreen
    {
        private static readonly Layout L = new Layout(900f, 507f);

        private TMP_InputField _login;
        private TMP_InputField _password;
        private TMP_InputField _confirm;
        private TMP_InputField _email;
        private TextMeshProUGUI _status;

        private CanvasGroup _confirmGroup;
        private Tween _confirmTween;

        public event Action OnLogoutRequested;
        public event Action OnAccountDeleted;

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

            AddLabel("Привязанная почта", 295f);
            _email = AddInput("Email", 309f, 333f, 518f, false, 100);
            AddButton("Изменить", "Btn_Teal_S2", 527f, 308f, 635f, 334f, ChangeEmail);

            Button logout = MenuUi.MakeButton(Root, "LogoutButton", "Btn_Purple", "Выйти из аккаунта", 36f);
            L.Place((RectTransform)logout.transform, 262f, 339f, 635f, 361f);
            logout.onClick.AddListener(() => OnLogoutRequested?.Invoke());

            Button delete = MenuUi.MakeButton(Root, "DeleteButton", "Btn_Red", "Удалить аккаунт", 36f);
            L.Place((RectTransform)delete.transform, 262f, 365f, 635f, 387f);
            delete.onClick.AddListener(() => SetConfirmVisible(true));

            _status = MenuUi.Text(Root, "Status", string.Empty, 32f, MenuUi.Light, TextAlignmentOptions.Center);
            L.Place(_status.rectTransform, 250f, 389f, 650f, 404f);
            MenuUi.Fit(_status, 14f);

            AttachReset(_login);
            AttachReset(_password);
            AttachReset(_confirm);
            AttachReset(_email);

            AddBack(L, 22f, 414f, 174f, 456f);
            BuildConfirmDialog();
        }

        /// <summary>
        /// Окно подтверждения удаления: готовый арт Dialog_Delete (заголовок, текст и подписи кнопок нарисованы),
        /// поверх арта лежат невидимые кнопки «Подтвердить» и «Отменить». Показ и скрытие — CanvasGroup + DOTween.
        /// </summary>
        private void BuildConfirmDialog()
        {
            RectTransform overlay = MenuUi.NewRect(Root, "DeleteConfirm");
            MenuUi.Stretch(overlay);
            _confirmGroup = overlay.gameObject.AddComponent<CanvasGroup>();
            _confirmGroup.alpha = 0f;
            _confirmGroup.interactable = false;
            _confirmGroup.blocksRaycasts = false;

            RectTransform dim = MenuUi.NewRect(overlay, "Dim");
            MenuUi.Stretch(dim);
            Image dimImage = dim.gameObject.AddComponent<Image>();
            dimImage.color = new Color(0f, 0f, 0f, 0.75f);
            dimImage.raycastTarget = true;

            // Арт 1754×896: окно по центру экрана, пропорции сохранены (440 × 224.8 в координатах макета).
            const float dialogW = 440f;
            const float dialogH = dialogW * 896f / 1754f;
            float cx = 450f;
            float cy = 253.5f;
            RectTransform dialog = L.Add(overlay, "Dialog", cx - dialogW * 0.5f, cy - dialogH * 0.5f, cx + dialogW * 0.5f, cy + dialogH * 0.5f);
            MenuUi.AddImage(dialog, "Dialog_Delete", Color.white, true);

            AddDialogButton(dialog, "Confirm", 440f, 598f, 872f, 692f, ConfirmDelete);
            AddDialogButton(dialog, "Cancel", 930f, 598f, 1318f, 692f, () => SetConfirmVisible(false));
        }

        private static void AddDialogButton(RectTransform dialog, string name, float x0, float y0, float x1, float y1, UnityEngine.Events.UnityAction action)
        {
            RectTransform rt = MenuUi.NewRect(dialog, name);
            MenuUi.Frac(rt, x0 / 1754f, y0 / 896f, x1 / 1754f, y1 / 896f);
            Image image = rt.gameObject.AddComponent<Image>();
            image.color = new Color(1f, 1f, 1f, 0.001f);
            image.raycastTarget = true;
            Button button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = new Color(1f, 1f, 1f, 0.001f);
            colors.highlightedColor = new Color(1f, 1f, 1f, 0.12f);
            colors.pressedColor = new Color(0f, 0f, 0f, 0.25f);
            colors.selectedColor = new Color(1f, 1f, 1f, 0.001f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            button.onClick.AddListener(action);
        }

        private void SetConfirmVisible(bool visible)
        {
            _confirmTween?.Kill();
            _confirmGroup.interactable = visible;
            _confirmGroup.blocksRaycasts = visible;
            _confirmTween = _confirmGroup.DOFade(visible ? 1f : 0f, 0.2f)
                .SetUpdate(true)
                .SetRecyclable(false);
        }

        private void ConfirmDelete()
        {
            SetConfirmVisible(false);

            if (AccountService.TryDeleteAccount(AuthController.CurrentUserId, out string error))
            {
                OnAccountDeleted?.Invoke();
            }
            else
            {
                SetStatus(error, false);
            }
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
            _confirmTween?.Kill();
            _confirmGroup.alpha = 0f;
            _confirmGroup.interactable = false;
            _confirmGroup.blocksRaycasts = false;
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
