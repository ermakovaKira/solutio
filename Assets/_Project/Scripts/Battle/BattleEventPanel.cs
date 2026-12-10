using System.Collections.Generic;
using System.Text;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Solutio.Battle
{
    /// <summary>
    /// День 18. Боковая плашка «События и золото» (View): золото обеих команд, журнал «кто кого убил и сколько золота дали»
    /// и вкладка со сводкой доходов. Сворачивается и разворачивается кнопкой-язычком или клавишей Tab
    /// (DOTween + CanvasGroup, без SetActive). Шрифт — Underdog SDF из TMP Settings. Добавляется GoldManager'ом автоматически.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BattleEventPanel : MonoBehaviour
    {
        private const float PanelWidth = 520f;
        private const float DesignWidth = 1024f;
        private const float DesignHeight = 1536f;
        private const float K = PanelWidth / DesignWidth;
        private const float PanelHeight = DesignHeight * K;
        private const float TopOffset = 50f;
        private const float RightOffset = 12f;
        private const float RowHeight = 128f;
        private const float ListTop = 497f;
        private const float ListBottomMargin = 40f;
        private const int MaxEvents = 200;
        private const float IncomeWindow = 60f;
        private const float RefreshInterval = 0.12f;
        private const float SlideTime = 0.35f;
        private const string ResourcesPath = "BattlePanel/";

        private static readonly Color TabEdge = new Color(0.42f, 0.24f, 0.66f, 1f);
        private static readonly Color TabFill = new Color(0.1f, 0.06f, 0.17f, 1f);
        private static readonly Color Separator = new Color(0.45f, 0.3f, 0.65f, 0.3f);
        private static readonly Color TextMain = new Color(0.91f, 0.89f, 0.95f, 1f);
        private static readonly Color TextDim = new Color(0.6f, 0.5f, 0.78f, 1f);
        private static readonly Color TabTextActive = new Color(0.9f, 0.85f, 1f, 1f);
        private static readonly Color TabTextIdle = new Color(0.58f, 0.5f, 0.74f, 1f);
        private const string UserHex = "4FD8F5";
        private const string AiHex = "FF5A55";
        private const string GoldHex = "FFD23F";
        private const string GreenHex = "5CE06E";

        [SerializeField] private GoldManager gold;
        [Tooltip("Скрыть заглушки сверху экрана (название карты, «Особенность карты», затемнение).")]
        [SerializeField] private bool hideMapHeader = true;
        [SerializeField] private bool startExpanded = true;

        private struct EventRecord
        {
            public float Time;
            public string Line;
            public string Sub;
            public BattleSide IconSide;
            public int IconKind;
            public bool HasGold;
            public bool IsWave;
            public int WaveNo;
            public int UserKills;
            public int AiKills;
            public int UserGold;
            public int AiGold;
        }

        private struct IncomeRecord
        {
            public float Time;
            public BattleSide Side;
            public int Amount;
        }

        private readonly List<EventRecord> _events = new List<EventRecord>(MaxEvents);
        private readonly List<IncomeRecord> _income = new List<IncomeRecord>(256);
        private readonly int[] _creepKills = new int[2];
        private readonly int[] _heroKills = new int[2];
        private readonly int[] _creepGold = new int[2];
        private readonly int[] _heroGold = new int[2];
        private readonly int[] _structureKills = new int[2];
        private readonly StringBuilder _builder = new StringBuilder(512);

        private RectTransform _panel;
        private CanvasGroup _contentGroup;
        private Image _arrow;
        private Sprite _arrowLeft;
        private Sprite _arrowRight;
        private TMP_Text _userGold;
        private TMP_Text _aiGold;
        private TMP_Text _userIncome;
        private TMP_Text _aiIncome;
        private Image _tabEvents;
        private Image _tabGold;
        private TMP_Text _tabEventsLabel;
        private TMP_Text _tabGoldLabel;
        private Sprite _tabActiveSprite;
        private Sprite _tabIdleSprite;
        private Sprite _coinSprite;
        private Sprite _swordsSprite;
        private Sprite _heroUserSprite;
        private Sprite _heroAiSprite;
        private Sprite _towerUserSprite;
        private Sprite _towerAiSprite;
        private readonly List<Image> _rowIcon = new List<Image>(16);
        private readonly List<Image> _rowSwords = new List<Image>(16);
        private readonly List<Image> _rowCoin = new List<Image>(16);
        private readonly List<TMP_Text> _rowSub = new List<TMP_Text>(16);
        private readonly List<TMP_Text> _rowTime = new List<TMP_Text>(16);
        private readonly List<TMP_Text> _rowText = new List<TMP_Text>(16);
        private readonly List<Image> _rowLine = new List<Image>(16);
        private Solutio.UI.PanelScrollView _eventsScroll;
        private Solutio.UI.PanelScrollView _goldScroll;
        private GameObject _eventsRoot;
        private GameObject _goldRoot;
        private TMP_Text _goldSummary;
        private TMP_Text _emptyText;
        private bool _expanded;
        private bool _showEvents = true;
        private bool _dirty = true;
        private float _nextRefresh;
        private Tweener _slide;
        private Tweener _fade;
        private float _lastTime;

        private void Awake()
        {
            if (gold == null)
            {
                gold = GetComponent<GoldManager>();
            }

            Build();
        }

        private void OnEnable()
        {
            if (gold == null)
            {
                return;
            }

            gold.OnDeathRecorded += HandleDeath;
            gold.OnReset += HandleReset;
            if (hideMapHeader)
            {
                HideMapHeader();
            }
        }

        private void OnDisable()
        {
            if (gold != null)
            {
                gold.OnDeathRecorded -= HandleDeath;
                gold.OnReset -= HandleReset;
            }
        }

        private void OnDestroy()
        {
            _slide?.Kill();
            _fade?.Kill();
            _eventsScroll?.Dispose();
            _goldScroll?.Dispose();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Tab))
            {
                SetExpanded(!_expanded, true);
            }

            if (_dirty && Time.unscaledTime >= _nextRefresh)
            {
                _nextRefresh = Time.unscaledTime + RefreshInterval;
                _dirty = false;
                Refresh();
            }
            else if (Time.unscaledTime >= _nextRefresh + 1f)
            {
                _nextRefresh = Time.unscaledTime;
                _dirty = true;
            }
        }

        // ---------- события модели ----------

        private void HandleReset()
        {
            _events.Clear();
            _income.Clear();
            for (int i = 0; i < 2; i++)
            {
                _creepKills[i] = 0;
                _heroKills[i] = 0;
                _creepGold[i] = 0;
                _heroGold[i] = 0;
                _structureKills[i] = 0;
            }

            _lastTime = 0f;
            _dirty = true;
        }

        private void HandleDeath(BattleUnit victim, BattleUnit killer, int reward, float time)
        {
            _lastTime = time;
            bool hostile = killer != null && killer.Side != victim.Side;

            if (victim.Kind == BattleUnitKind.Creep)
            {
                if (hostile)
                {
                    RecordCreepKill(killer, reward, time);
                }

                return;
            }

            if (hostile)
            {
                int side = (int)killer.Side;
                if (victim.Kind == BattleUnitKind.Hero)
                {
                    _heroKills[side]++;
                    _heroGold[side] += reward;
                }
                else
                {
                    _structureKills[side]++;
                }

                if (reward > 0)
                {
                    _income.Add(new IncomeRecord { Time = time, Side = killer.Side, Amount = reward });
                }
            }

            string verb = victim.IsStructure ? "разрушил" : "убил";
            string line = killer != null
                ? $"{Colored(killer)} {verb} {Colored(victim)}"
                : $"{Colored(victim)} погиб";

            string sub;
            if (reward > 0)
            {
                string reason = victim.Kind == BattleUnitKind.Hero ? "за героя" : "за башню";
                string who = killer.Side == BattleSide.User ? "вашей команде" : "команде ИИ";
                sub = $"<color=#{GoldHex}>+{FormatGold(reward)}</color>  <size=75%>{reason}, {who}</size>";
            }
            else
            {
                sub = victim.IsStructure ? "<size=75%>постройка: золото не начисляется</size>" : "<size=75%>золото не начислено</size>";
            }

            BattleSide iconSide = killer != null ? killer.Side : (victim.Side == BattleSide.User ? BattleSide.Ai : BattleSide.User);
            int iconKind = victim.IsStructure ? 1 : 0;

            AddEvent(new EventRecord
            {
                Time = time,
                Line = line,
                Sub = sub,
                IconSide = iconSide,
                IconKind = iconKind,
                HasGold = reward > 0
            });
        }

        /// <summary>Крипы не пишутся по одному: все убийства крипов одной волны складываются в одну сводку.</summary>
        private void RecordCreepKill(BattleUnit killer, int reward, float time)
        {
            int side = (int)killer.Side;
            _creepKills[side]++;
            _creepGold[side] += reward;
            if (reward > 0)
            {
                _income.Add(new IncomeRecord { Time = time, Side = killer.Side, Amount = reward });
            }

            int wave = GetWaveNumber(time);
            int index = FindWaveRecord(wave);
            if (index < 0)
            {
                AddEvent(new EventRecord
                {
                    IsWave = true,
                    WaveNo = wave,
                    Time = WaveRules.GetWaveTime(wave - 1),
                    IconKind = 2,
                    IconSide = killer.Side
                });
                index = _events.Count - 1;
            }

            EventRecord record = _events[index];
            if (side == (int)BattleSide.User)
            {
                record.UserKills++;
                record.UserGold += reward;
            }
            else
            {
                record.AiKills++;
                record.AiGold += reward;
            }

            record.Line = $"Волна {wave}: крипы";
            record.Sub = BuildWaveSub(record);
            record.HasGold = record.UserGold + record.AiGold > 0;
            _events[index] = record;
            _dirty = true;
        }

        private static string BuildWaveSub(EventRecord record)
        {
            return $"<color=#{UserHex}>{record.UserKills}</color> <size=75%>крипов</size> <color=#{GoldHex}>+{FormatGold(record.UserGold)}</color>" +
                   $"   ·   <color=#{AiHex}>{record.AiKills}</color> <size=75%>крипов</size> <color=#{GoldHex}>+{FormatGold(record.AiGold)}</color>";
        }

        private int FindWaveRecord(int wave)
        {
            for (int i = _events.Count - 1; i >= 0; i--)
            {
                if (_events[i].IsWave && _events[i].WaveNo == wave)
                {
                    return i;
                }
            }

            return -1;
        }

        private void AddEvent(EventRecord record)
        {
            if (_events.Count >= MaxEvents)
            {
                _events.RemoveAt(0);
            }

            _events.Add(record);
            _dirty = true;
        }

        /// <summary>Номер волны (с 1) по времени боя: волна k стартует в WaveRules.GetWaveTime(k-1).</summary>
        private static int GetWaveNumber(float time)
        {
            int index = 0;
            while (WaveRules.GetWaveTime(index + 1) <= time)
            {
                index++;
            }

            return index + 1;
        }

        private static string Colored(BattleUnit unit)
        {
            string hex = unit.Side == BattleSide.User ? UserHex : AiHex;
            return $"<color=#{hex}>{DisplayName(unit)}</color>";
        }

        private static string DisplayName(BattleUnit unit)
        {
            if (unit.Kind == BattleUnitKind.Base)
            {
                return unit.Side == BattleSide.User ? "ваша база" : "база ИИ";
            }

            if (unit.Kind == BattleUnitKind.Tower)
            {
                string lane;
                switch (unit.Lane)
                {
                    case LaneId.Top: lane = "верхняя"; break;
                    case LaneId.Bot: lane = "нижняя"; break;
                    default: lane = "средняя"; break;
                }

                return $"башня ({lane}, {unit.Tier} яр.)";
            }

            return unit.Name;
        }

        // ---------- обновление картинки ----------

        private void Refresh()
        {
            if (gold == null)
            {
                return;
            }

            _userGold.SetText(FormatGold(gold.Ledger.Get(BattleSide.User)));
            _aiGold.SetText(FormatGold(gold.Ledger.Get(BattleSide.Ai)));

            float now = gold.Runner != null && gold.Runner.Engine != null ? gold.Runner.Engine.ElapsedTime : _lastTime;
            int userRecent = 0;
            int aiRecent = 0;
            for (int i = _income.Count - 1; i >= 0; i--)
            {
                IncomeRecord record = _income[i];
                if (now - record.Time > IncomeWindow)
                {
                    _income.RemoveRange(0, i + 1);
                    break;
                }
            }

            for (int i = 0; i < _income.Count; i++)
            {
                if (_income[i].Side == BattleSide.User)
                {
                    userRecent += _income[i].Amount;
                }
                else
                {
                    aiRecent += _income[i].Amount;
                }
            }

            _userIncome.SetText($"(+{FormatGold(userRecent)} за мин)");
            _aiIncome.SetText($"(+{FormatGold(aiRecent)} за мин)");

            _tabEvents.sprite = _showEvents ? _tabActiveSprite : _tabIdleSprite;
            _tabGold.sprite = _showEvents ? _tabIdleSprite : _tabActiveSprite;
            _tabEventsLabel.color = _showEvents ? TabTextActive : TabTextIdle;
            _tabGoldLabel.color = _showEvents ? TabTextIdle : TabTextActive;
            _eventsScroll.Root.SetActive(_showEvents);
            _goldScroll.Root.SetActive(!_showEvents);

            if (_showEvents)
            {
                RefreshRows();
            }
            else
            {
                RefreshGoldSummary();
            }
        }

        private void RefreshRows()
        {
            int total = _events.Count;
            EnsureRows(total);
            for (int i = 0; i < _rowTime.Count; i++)
            {
                bool active = i < total;
                _rowTime[i].gameObject.SetActive(active);
                _rowText[i].gameObject.SetActive(active);
                _rowSub[i].gameObject.SetActive(active);
                _rowCoin[i].gameObject.SetActive(active && _events[total - 1 - i].HasGold);
                _rowSwords[i].gameObject.SetActive(active);
                _rowIcon[i].gameObject.SetActive(active);
                _rowLine[i].gameObject.SetActive(active);
                if (!active)
                {
                    continue;
                }

                EventRecord record = _events[total - 1 - i];
                int minutes = (int)(record.Time / 60f);
                int seconds = (int)(record.Time % 60f);
                _rowTime[i].SetText("{0:00}:{1:00}", minutes, seconds);
                _rowText[i].SetText(record.Line);
                _rowSub[i].SetText(record.Sub);
                SetRowIcon(i, record);
            }

            _eventsScroll.SetContentHeight(Mathf.Max(total * RowHeight, RowHeight) * K);
            _emptyText.gameObject.SetActive(total == 0);
        }

        /// <summary>Создаёт недостающие строки журнала (в ScrollRect). Строки не удаляются — переиспользуются.</summary>
        private void EnsureRows(int needed)
        {
            while (_rowTime.Count < needed)
            {
                BuildRow(_rowTime.Count);
            }
        }

        private void BuildRow(int index)
        {
            TMP_FontAsset font = TMP_Settings.defaultFontAsset;
            Transform root = _eventsScroll.Content.transform;
            float y = index * RowHeight;
            _rowSwords.Add(NewImage($"Swords{index}", root, _swordsSprite, D(112f, y + 42f), S(44f, 44f)));
            _rowTime.Add(NewText($"Time{index}", root, font, 15f, TextDim, TextAlignmentOptions.Left, D(168f, y + 40f), S(100f, 48f)));
            _rowIcon.Add(NewImage($"Icon{index}", root, null, D(276f, y + 10f), S(124f, 108f)));
            _rowText.Add(NewText($"Text{index}", root, font, 17f, TextMain, TextAlignmentOptions.Left, D(425f, y + 10f), S(500f, 56f)));
            _rowText[index].textWrappingMode = TextWrappingModes.NoWrap;
            _rowText[index].overflowMode = TextOverflowModes.Ellipsis;
            _rowCoin.Add(NewImage($"Coin{index}", root, _coinSprite, D(430f, y + 68f), S(54f, 44f)));
            _rowSub.Add(NewText($"Sub{index}", root, font, 17f, TextMain, TextAlignmentOptions.Left, D(494f, y + 62f), S(440f, 56f)));
            _rowSub[index].textWrappingMode = TextWrappingModes.NoWrap;
            _rowSub[index].overflowMode = TextOverflowModes.Ellipsis;
            Image line = NewImage($"Line{index}", root, null, D(90f, y + RowHeight - 3f), S(850f, 3f));
            line.color = Separator;
            line.raycastTarget = false;
            _rowLine.Add(line);
        }

        private static string FormatGold(int value)
        {
            return value.ToString("N0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', ' ');
        }

        private void SetRowIcon(int row, EventRecord record)
        {
            Image image = _rowIcon[row];
            Sprite sprite;
            if (record.IconKind == 1)
            {
                sprite = record.IconSide == BattleSide.User ? _towerUserSprite : _towerAiSprite;
            }
            else if (record.IconKind == 0)
            {
                sprite = record.IconSide == BattleSide.User ? _heroUserSprite : _heroAiSprite;
            }
            else
            {
                sprite = _swordsSprite;
            }

            image.sprite = sprite;
            image.preserveAspect = true;
            image.color = record.IconKind == 2 ? new Color(1f, 1f, 1f, 0.75f) : Color.white;
        }

        private void RefreshGoldSummary()
        {
            _builder.Clear();
            AppendSide(BattleSide.User, "ВАША КОМАНДА", UserHex);
            _builder.Append("\n\n");
            AppendSide(BattleSide.Ai, "КОМАНДА ИИ", AiHex);
            _goldSummary.SetText(_builder.ToString());
        }

        private void AppendSide(BattleSide side, string title, string hex)
        {
            int s = (int)side;
            _builder.Append("<size=110%><color=#").Append(hex).Append('>').Append(title).Append("</color></size>\n");
            _builder.Append("Всего: <color=#").Append(GoldHex).Append('>').Append(gold.Ledger.Get(side)).Append("</color>\n");
            _builder.Append("За героев: ").Append(_heroKills[s]).Append(" уб. → <color=#").Append(GoldHex).Append('>').Append(_heroGold[s]).Append("</color>\n");
            _builder.Append("За крипов: ").Append(_creepKills[s]).Append(" уб. → <color=#").Append(GoldHex).Append('>').Append(_creepGold[s]).Append("</color>\n");
            _builder.Append("Разрушено построек: ").Append(_structureKills[s]);
        }

        // ---------- сворачивание ----------

        private void SetExpanded(bool expanded, bool animate)
        {
            _expanded = expanded;
            _slide?.Kill();
            _fade?.Kill();

            float target = expanded ? -RightOffset : PanelWidth;
            if (animate)
            {
                _slide = _panel.DOAnchorPosX(target, SlideTime).SetEase(Ease.OutCubic).SetUpdate(true).SetRecyclable(false);
                _fade = _contentGroup.DOFade(expanded ? 1f : 0f, SlideTime).SetUpdate(true).SetRecyclable(false);
            }
            else
            {
                _panel.anchoredPosition = new Vector2(target, _panel.anchoredPosition.y);
                _contentGroup.alpha = expanded ? 1f : 0f;
            }

            _contentGroup.interactable = expanded;
            _contentGroup.blocksRaycasts = expanded;
            if (_arrow != null)
            {
                _arrow.sprite = expanded ? _arrowRight : _arrowLeft;
            }
        }

        private static void HideMapHeader()
        {
            string[] names = { "TopShade", "Txt_MapTitle", "Txt_Feature" };
            for (int i = 0; i < names.Length; i++)
            {
                GameObject target = GameObject.Find(names[i]);
                if (target != null)
                {
                    target.SetActive(false);
                }
            }
        }

        // ---------- сборка интерфейса ----------

        private static Sprite LoadSprite(string spriteName)
        {
            Texture2D texture = Resources.Load<Texture2D>(ResourcesPath + spriteName);
            if (texture == null)
            {
                Debug.LogWarning($"[EventPanel] Нет картинки Resources/{ResourcesPath}{spriteName}.png — элемент будет без рисунка.");
                return null;
            }

            return Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
        }

        private void Build()
        {
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                eventSystem.transform.SetParent(transform, false);
            }

            Sprite background = LoadSprite("Panel_Bg");
            _tabActiveSprite = LoadSprite("Tab_Active");
            _tabIdleSprite = LoadSprite("Tab_Idle");
            _coinSprite = LoadSprite("Icon_Coin");
            _swordsSprite = LoadSprite("Icon_Swords");
            _heroUserSprite = LoadSprite("Icon_HeroUser");
            _heroAiSprite = LoadSprite("Icon_HeroAi");
            _towerUserSprite = LoadSprite("Icon_TowerUser");
            _towerAiSprite = LoadSprite("Icon_TowerAi");
            _arrowLeft = LoadSprite("Icon_ArrowLeft");
            _arrowRight = LoadSprite("Icon_ArrowRight");
            Sprite toggleSprite = LoadSprite("Tab_Toggle");

            GameObject canvasObject = new GameObject("BattleEventCanvas", typeof(RectTransform));
            canvasObject.transform.SetParent(transform, false);
            Canvas canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 60;
            CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasObject.AddComponent<GraphicRaycaster>();

            TMP_FontAsset font = TMP_Settings.defaultFontAsset;

            _panel = NewRect("Panel", canvasObject.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-RightOffset, -TopOffset), new Vector2(PanelWidth, PanelHeight));
            Image bg = _panel.gameObject.AddComponent<Image>();
            bg.sprite = background;
            bg.color = background != null ? Color.white : new Color(0.07f, 0.04f, 0.12f, 0.95f);

            // Язычок остаётся на экране при сворачивании.
            RectTransform tab = NewRect("ToggleTab", _panel, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(6f, 0f), new Vector2(52f, 182f));
            Image tabImage = tab.gameObject.AddComponent<Image>();
            tabImage.sprite = toggleSprite;
            tabImage.color = toggleSprite != null ? Color.white : TabEdge;
            Button tabButton = tab.gameObject.AddComponent<Button>();
            tabButton.targetGraphic = tabImage;
            tabButton.onClick.AddListener(() => SetExpanded(!_expanded, true));
            _arrow = NewImage("Arrow", tab, _arrowRight, new Vector2(10f, -71f), new Vector2(32f, 40f));

            RectTransform content = NewRect("Content", _panel, new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, Vector2.zero);
            content.anchorMin = Vector2.zero;
            content.anchorMax = Vector2.one;
            content.offsetMin = Vector2.zero;
            content.offsetMax = Vector2.zero;
            _contentGroup = content.gameObject.AddComponent<CanvasGroup>();

            // Золото команд (координаты — по макету 1024×1536).
            NewText("UserLabel", content, font, 22f, ParseHex(UserHex), TextAlignmentOptions.Center, D(150f, 196f), S(270f, 36f)).SetText("ВАША КОМАНДА");
            NewImage("UserCoin", content, _coinSprite, D(165f, 258f), S(66f, 56f));
            _userGold = NewText("UserGold", content, font, 28f, TextMain, TextAlignmentOptions.Left, D(245f, 248f), S(190f, 66f));
            _userIncome = NewText("UserIncome", content, font, 15f, ParseHex(GreenHex), TextAlignmentOptions.Left, D(250f, 298f), S(190f, 40f));

            NewText("AiLabel", content, font, 22f, ParseHex(AiHex), TextAlignmentOptions.Center, D(615f, 196f), S(270f, 36f)).SetText("КОМАНДА ИИ");
            NewImage("AiCoin", content, _coinSprite, D(636f, 258f), S(66f, 56f));
            _aiGold = NewText("AiGold", content, font, 28f, TextMain, TextAlignmentOptions.Left, D(715f, 248f), S(190f, 66f));
            _aiIncome = NewText("AiIncome", content, font, 15f, ParseHex(GreenHex), TextAlignmentOptions.Left, D(720f, 298f), S(190f, 40f));

            // Вкладки.
            _tabEvents = NewTab("TabEvents", content, font, "СОБЫТИЯ", _swordsSprite, D(100f, 388f), S(415f, 80f), out _tabEventsLabel, () => { _showEvents = true; _dirty = true; });
            _tabGold = NewTab("TabGold", content, font, "ЗОЛОТО", _coinSprite, D(520f, 388f), S(422f, 80f), out _tabGoldLabel, () => { _showEvents = false; _dirty = true; });

            // Журнал: прокручиваемый список (строки создаются по мере событий).
            _eventsScroll = Solutio.UI.PanelScrollView.Create(content, _panel, ListTop * K, ListBottomMargin * K, RowHeight * K);
            _eventsRoot = _eventsScroll.Content.gameObject;
            _emptyText = NewText("Empty", _eventsScroll.Viewport, font, 17f, TextDim, TextAlignmentOptions.Center, D(90f, 120f), S(850f, 80f));
            _emptyText.SetText("Пока ничего не произошло");

            // Сводка золота.
            _goldScroll = Solutio.UI.PanelScrollView.Create(content, _panel, ListTop * K, ListBottomMargin * K, 640f * K);
            _goldRoot = _goldScroll.Content.gameObject;
            _goldSummary = NewText("Summary", _goldRoot.transform, font, 17f, TextMain, TextAlignmentOptions.TopLeft, D(130f, 20f), S(780f, 600f));
            _goldSummary.lineSpacing = 8f;

            SetExpanded(startExpanded, false);
        }

        private static Vector2 D(float x, float y)
        {
            return new Vector2(x * K, -y * K);
        }

        private static Vector2 S(float w, float h)
        {
            return new Vector2(w * K, h * K);
        }

        private static RectTransform NewRect(string objectName, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            GameObject go = new GameObject(objectName, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static Image NewImage(string objectName, Transform parent, Sprite sprite, Vector2 position, Vector2 size)
        {
            RectTransform rect = NewRect(objectName, parent, new Vector2(0f, 1f), new Vector2(0f, 1f), position, size);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.enabled = true;
            return image;
        }

        private static TMP_Text NewText(string objectName, Transform parent, TMP_FontAsset font, float size, Color color, TextAlignmentOptions alignment, Vector2 position, Vector2 dimensions)
        {
            RectTransform rect = NewRect(objectName, parent, new Vector2(0f, 1f), new Vector2(0f, 1f), position, dimensions);
            TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null)
            {
                text.font = font;
            }

            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Truncate;
            text.raycastTarget = false;
            text.richText = true;
            return text;
        }

        private Image NewTab(string objectName, Transform parent, TMP_FontAsset font, string label, Sprite icon, Vector2 position, Vector2 size, out TMP_Text labelText, UnityEngine.Events.UnityAction onClick)
        {
            RectTransform rect = NewRect(objectName, parent, new Vector2(0f, 1f), new Vector2(0f, 1f), position, size);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = _tabIdleSprite;
            image.color = _tabIdleSprite != null ? Color.white : TabFill;
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(onClick);
            NewImage("Icon", rect, icon, new Vector2(size.x * 0.17f, -size.y * 0.5f + 18f * K * 2f), new Vector2(60f * K, 60f * K));
            labelText = NewText("Label", rect, font, 17f, TabTextIdle, TextAlignmentOptions.Center, new Vector2(size.x * 0.1f, 0f), new Vector2(size.x * 0.9f, size.y));
            labelText.SetText(label);
            return image;
        }

        private static Color ParseHex(string hex)
        {
            return ColorUtility.TryParseHtmlString("#" + hex, out Color color) ? color : Color.white;
        }
    }
}
