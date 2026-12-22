using UnityEngine;

namespace Solutio.Battle
{
    /// <summary>
    /// День 17. Управление скоростью боя: пауза и ×1 / ×2 / ×4 / ×8 (кнопки справа сверху, клавиши Q и E, P — пауза).
    /// Меняет Time.timeScale, поэтому ускоряется всё: движение, бои, волны, возрождение.
    /// Камера и интерфейс работают по unscaledTime и от скорости не зависят. При выключении скорость возвращается к ×1.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SimulationSpeedController : MonoBehaviour
    {
        private static readonly float[] Speeds = { 0f, 1f, 2f, 4f, 8f };
        private static readonly string[] Labels = { "II", "×1", "×2", "×4", "×8" };

        private const float ReferenceHeight = 1080f;
        private const float ButtonWidth = 64f;
        private const float ButtonHeight = 44f;
        private const float Margin = 16f;
        private const float Gap = 6f;

        [SerializeField] private bool showButtons = true;
        [SerializeField, Range(0, 4)] private int startIndex = 1;

        private int _index;
        private int _resumeIndex = 1;
        private GUIStyle _style;
        private GUIStyle _activeStyle;

        /// <summary>Текущий множитель скорости (0 — пауза).</summary>
        public float CurrentSpeed => Speeds[_index];

        private bool _locked;

        /// <summary>Нажата кнопка «II» или P: просит открыть меню паузы.</summary>
        public event System.Action PauseRequested;

        /// <summary>Замораживает симуляцию и блокирует управление скоростью (на время меню паузы).</summary>
        public void Lock()
        {
            if (_locked)
            {
                return;
            }

            _locked = true;
            if (_index > 0)
            {
                _resumeIndex = _index;
            }

            SetIndex(0);
        }

        /// <summary>Снимает блокировку и возвращает прежнюю скорость.</summary>
        public void Unlock()
        {
            if (!_locked)
            {
                return;
            }

            _locked = false;
            SetIndex(_resumeIndex);
        }

        private void OnEnable()
        {
            SetIndex(startIndex);
        }

        private void OnDisable()
        {
            Time.timeScale = 1f;
        }

        private void Update()
        {
            if (_locked)
            {
                return;
            }

            if (Input.GetKeyDown(KeyCode.E))
            {
                SetIndex(Mathf.Min(_index == 0 ? _resumeIndex : _index + 1, Speeds.Length - 1));
            }
            else if (Input.GetKeyDown(KeyCode.Q))
            {
                SetIndex(Mathf.Max(_index - 1, 1));
            }
            else if (Input.GetKeyDown(KeyCode.P))
            {
                PauseRequested?.Invoke();
            }
        }

        private void SetIndex(int index)
        {
            _index = Mathf.Clamp(index, 0, Speeds.Length - 1);
            if (_index > 0)
            {
                _resumeIndex = _index;
            }

            Time.timeScale = Speeds[_index];
        }

        private void OnGUI()
        {
            if (!showButtons || _locked)
            {
                return;
            }

            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.button) { fontSize = 22, fontStyle = FontStyle.Bold };
                _activeStyle = new GUIStyle(_style);
                _activeStyle.normal.textColor = new Color(1f, 0.85f, 0.35f);
                _activeStyle.hover.textColor = _activeStyle.normal.textColor;
            }

            float scale = Screen.height / ReferenceHeight;
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            float virtualWidth = Screen.width / scale;
            float totalWidth = Speeds.Length * ButtonWidth + (Speeds.Length - 1) * Gap;
            float x = virtualWidth - Margin - totalWidth;
            for (int i = 0; i < Speeds.Length; i++)
            {
                Rect rect = new Rect(x + i * (ButtonWidth + Gap), Margin, ButtonWidth, ButtonHeight);
                if (GUI.Button(rect, Labels[i], i == _index ? _activeStyle : _style))
                {
                    if (i == 0)
                    {
                        PauseRequested?.Invoke();
                    }
                    else
                    {
                        SetIndex(i);
                    }
                }
            }

            GUI.matrix = previous;
        }
    }
}
