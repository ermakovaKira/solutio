using System;
using Solutio.Auth;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Solutio.UI.Menu
{
    public enum MenuDestination
    {
        Items,
        Heroes,
        Efficiency,
        Volume,
        Account
    }

    /// <summary>
    /// Меню после входа: «Начать игру» и пять разделов. Слева — карточка игрока с итогами матчей.
    /// </summary>
    public sealed class HomeScreen : MenuScreen
    {
        private static readonly Layout L = new Layout(1672f, 941f);


        public event Action OnStartGameRequested;
        public event Action<MenuDestination> OnDestinationRequested;

        protected override void Build()
        {
            MenuUi.Background(Root, "Bg_Menu");

            // Сетка 2×3 строго по макету: слева «Начать игру», «Громкость», «Аккаунт»; справа «Предметы», «Персонажи», «Эффективность».
            AddButton("Начать игру", "Btn_Teal", 478f, 343f, 826f, 430f, () => OnStartGameRequested?.Invoke());
            AddMenu("Предметы", MenuDestination.Items, 864f, 343f, 1212f, 430f);
            AddMenu("Громкость", MenuDestination.Volume, 478f, 459f, 826f, 545f);
            AddMenu("Персонажи", MenuDestination.Heroes, 864f, 459f, 1212f, 545f);
            AddMenu("Аккаунт", MenuDestination.Account, 478f, 575f, 826f, 661f);
            AddMenu("Эффективность", MenuDestination.Efficiency, 864f, 575f, 1212f, 661f);

            // Выход из игры: только на главном экране меню, в правом верхнем углу. Аккаунт и сессию не трогает.
            Button quit = MenuUi.MakeButton(Root, "Btn_QuitGame", "Btn_Red", "Выйти из игры", 48f);
            L.Place((RectTransform)quit.transform, 1500f, 24f, 1648f, 64f);
            MenuUi.Fit(quit.GetComponentInChildren<TextMeshProUGUI>(), 16f);
            quit.onClick.AddListener(QuitGame);
        }

        private static void QuitGame()
        {
            Debug.Log("[QuitGame] Выход из игры по кнопке.");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void AddMenu(string label, MenuDestination destination, float x0, float y0, float x1, float y1)
        {
            AddButton(label, "Btn_Dark", x0, y0, x1, y1, () => OnDestinationRequested?.Invoke(destination));
        }

        private void AddButton(string label, string sprite, float x0, float y0, float x1, float y1, UnityEngine.Events.UnityAction action)
        {
            Button button = MenuUi.MakeButton(Root, "Btn_" + label, sprite, label, 48f);
            L.Place((RectTransform)button.transform, x0, y0, x1, y1);
            MenuUi.Fit(button.GetComponentInChildren<TextMeshProUGUI>(), 24f);
            button.onClick.AddListener(action);
        }

        protected override void OnBeforeShow()
        {
        }
    }
}
