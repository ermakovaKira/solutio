using System;
using UnityEngine;
using UnityEngine.UI;

namespace Solutio.UI.Menu
{
    /// <summary>
    /// Меню после входа: собирает свой Canvas и все экраны кодом, управляет переходами
    /// Главная ↔ Предметы / Персонажи / Эффективность / Громкость / Аккаунт и историей матча.
    /// </summary>
    public sealed class MenuHub : MonoBehaviour
    {
        [SerializeField] private int sortingOrder = 20;

        private HomeScreen _home;
        private ItemsScreen _items;
        private HeroesScreen _heroes;
        private EfficiencyScreen _efficiency;
        private PurchaseHistoryScreen _history;
        private VolumeScreen _volume;
        private AccountScreen _account;
        private MenuScreen _current;
        private bool _built;

        public event Action OnStartGameRequested;
        public event Action OnLogoutRequested;
        public event Action OnAccountDeleted;

        private void Awake()
        {
            Build();
        }

        private void Build()
        {
            if (_built)
            {
                return;
            }

            _built = true;
            Canvas canvas = gameObject.GetComponent<Canvas>();
            if (canvas == null)
            {
                canvas = gameObject.AddComponent<Canvas>();
            }

            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            CanvasScaler scaler = gameObject.GetComponent<CanvasScaler>();
            if (scaler == null)
            {
                scaler = gameObject.AddComponent<CanvasScaler>();
            }

            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(MenuUi.RefWidth, MenuUi.RefHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            if (gameObject.GetComponent<GraphicRaycaster>() == null)
            {
                gameObject.AddComponent<GraphicRaycaster>();
            }

            _home = CreateScreen<HomeScreen>("Screen_Home");
            _items = CreateScreen<ItemsScreen>("Screen_Items");
            _heroes = CreateScreen<HeroesScreen>("Screen_Heroes");
            _efficiency = CreateScreen<EfficiencyScreen>("Screen_Efficiency");
            _volume = CreateScreen<VolumeScreen>("Screen_Volume");
            _account = CreateScreen<AccountScreen>("Screen_Account");
            _history = CreateScreen<PurchaseHistoryScreen>("Screen_History");

            _home.OnStartGameRequested += () => OnStartGameRequested?.Invoke();
            _home.OnDestinationRequested += OpenDestination;

            _items.OnBack += ShowHome;
            _heroes.OnBack += ShowHome;
            _efficiency.OnBack += ShowHome;
            _volume.OnBack += ShowHome;
            _account.OnBack += ShowHome;
            _account.OnLogoutRequested += () => OnLogoutRequested?.Invoke();
            _account.OnAccountDeleted += () => OnAccountDeleted?.Invoke();

            _efficiency.OnMatchSelected += matchId =>
            {
                _history.MatchId = matchId;
                _history.Show();
            };
            _history.OnBack += () => _history.Hide();
        }

        private T CreateScreen<T>(string name) where T : MenuScreen
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(transform, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            T screen = go.AddComponent<T>();
            screen.Initialize();
            return screen;
        }

        /// <summary>Показывает главное меню пользователя.</summary>
        public void ShowHome()
        {
            Build();
            _history.Hide(null, true);
            SwitchTo(_home);
        }

        public void HideAll(Action onComplete = null)
        {
            if (!_built)
            {
                onComplete?.Invoke();
                return;
            }

            _history.Hide(null, true);
            if (_current != null)
            {
                _current.Hide(onComplete);
                _current = null;
            }
            else
            {
                onComplete?.Invoke();
            }
        }

        private void OpenDestination(MenuDestination destination)
        {
            switch (destination)
            {
                case MenuDestination.Items: SwitchTo(_items); break;
                case MenuDestination.Heroes: SwitchTo(_heroes); break;
                case MenuDestination.Efficiency: SwitchTo(_efficiency); break;
                case MenuDestination.Volume: SwitchTo(_volume); break;
                case MenuDestination.Account: SwitchTo(_account); break;
            }
        }

        private void SwitchTo(MenuScreen next)
        {
            if (_current == next && next.IsVisible)
            {
                return;
            }

            MenuScreen previous = _current;
            _current = next;
            next.Show();

            if (previous != null && previous != next)
            {
                previous.Hide();
            }
        }
    }
}
