using Solutio.Battle;
using UnityEngine;

namespace Solutio.Heroes
{
    /// <summary>
    /// День 15. Представление анимации героя на поле боя.
    /// Каждый кадр измеряет смещение объекта, передаёт его в <see cref="HeroAnimationState"/>,
    /// пишет параметр Speed в Animator (Idle ↔ Run), отражает спрайт при движении влево
    /// и обновляет порядок отрисовки по глубине. Само перемещение — модули Дня 16.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteRenderer), typeof(Animator))]
    public sealed class HeroAnimatorView : MonoBehaviour
    {
        /// <summary>Имя float-параметра скорости в Animator Controller героя.</summary>
        public const string SpeedParameter = "Speed";

        /// <summary>Порог Idle → Run, совпадает с условием перехода в контроллере.</summary>
        public const float RunThreshold = 0.05f;

        private static readonly int SpeedHash = Animator.StringToHash(SpeedParameter);

        [SerializeField] private SpriteRenderer body;
        [SerializeField] private Animator animator;

        [Header("Пороги (мировых единиц в секунду)")]
        [Tooltip("Скорость, начиная с которой герой переходит в бег.")]
        [SerializeField, Min(0.01f)] private float startRunSpeed = 0.08f;
        [Tooltip("Скорость, ниже которой бегущий герой останавливается.")]
        [SerializeField, Min(0f)] private float stopRunSpeed = 0.03f;
        [Tooltip("Горизонтальная скорость, при которой герой разворачивается.")]
        [SerializeField, Min(0f)] private float turnSpeed = 0.05f;

        [Header("Сторона")]
        [Tooltip("Начальный взгляд влево (для героев ИИ, идущих справа налево).")]
        [SerializeField] private bool faceLeftOnStart = false;

        [Header("Проверка в редакторе")]
        [Tooltip("Отрицательное значение — скорость считается по движению. 0 и больше — скорость задаётся вручную (0 = Idle, 1 = Run).")]
        [SerializeField] private float overrideSpeed = -1f;

        private HeroAnimationState _state;
        private Vector3 _lastPosition;
        private int _lastSortingOrder = int.MinValue;
        private bool _lastRunning;
        private bool _lastFacingLeft;

        public HeroAnimationState State => _state;
        public SpriteRenderer Body => body;

        /// <summary>Ручной режим скорости: отрицательное значение возвращает автоматический расчёт по движению.</summary>
        public float OverrideSpeed
        {
            get => overrideSpeed;
            set => overrideSpeed = value;
        }

        private void Awake()
        {
            if (body == null)
            {
                body = GetComponent<SpriteRenderer>();
            }

            if (animator == null)
            {
                animator = GetComponent<Animator>();
            }

            float stop = Mathf.Min(stopRunSpeed, startRunSpeed);
            _state = new HeroAnimationState(startRunSpeed, stop, turnSpeed, faceLeftOnStart);
            _lastPosition = transform.position;
            _lastFacingLeft = !faceLeftOnStart;
            _lastRunning = true;
            ApplyVisuals();
        }

        private void OnEnable()
        {
            _lastPosition = transform.position;
            if (_state != null)
            {
                // После выключения Animator сбрасывает параметры — принудительно отправляем состояние заново.
                _lastRunning = !_state.IsRunning;
                ApplyVisuals();
            }
        }

        private void LateUpdate()
        {
            Vector3 position = transform.position;

            if (overrideSpeed >= 0f)
            {
                _state.ApplySpeed(overrideSpeed);
            }
            else
            {
                _state.Step(position.x - _lastPosition.x, position.y - _lastPosition.y, Time.deltaTime);
            }

            _lastPosition = position;
            ApplyVisuals();
        }

        /// <summary>Разворачивает героя лицом влево или вправо (например, к цели атаки).</summary>
        public void Face(bool left)
        {
            _state.Face(left);
            ApplyVisuals();
        }

        private void ApplyVisuals()
        {
            bool running = _state.IsRunning;
            if (running != _lastRunning)
            {
                _lastRunning = running;
                if (animator != null && animator.runtimeAnimatorController != null)
                {
                    animator.SetFloat(SpeedHash, running ? Mathf.Max(_state.Speed, RunThreshold * 2f) : 0f);
                }
            }

            bool facingLeft = _state.FacingLeft;
            if (facingLeft != _lastFacingLeft)
            {
                _lastFacingLeft = facingLeft;
                body.flipX = facingLeft;
            }

            int sortingOrder = BattleMapMath.GetDepthSortingOrder(transform.position.y);
            if (sortingOrder != _lastSortingOrder)
            {
                _lastSortingOrder = sortingOrder;
                body.sortingOrder = sortingOrder;
            }
        }
    }
}
