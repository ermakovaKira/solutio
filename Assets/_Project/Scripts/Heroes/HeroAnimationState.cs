using System;

namespace Solutio.Heroes
{
    /// <summary>
    /// День 15. Чистая логика состояния анимации героя (без MonoBehaviour, кандидат на NUnit, День 24).
    /// По смещению за кадр вычисляет скорость, решает «идёт / стоит» с гистерезисом
    /// (чтобы Idle и Run не мигали на границе порога) и запоминает сторону взгляда.
    /// </summary>
    public sealed class HeroAnimationState
    {
        private readonly float _startRunSpeed;
        private readonly float _stopRunSpeed;
        private readonly float _turnSpeed;

        /// <summary>Текущая скорость, мировых единиц в секунду.</summary>
        public float Speed { get; private set; }

        /// <summary>Герой в состоянии бега.</summary>
        public bool IsRunning { get; private set; }

        /// <summary>Герой смотрит влево (исходный арт смотрит вправо).</summary>
        public bool FacingLeft { get; private set; }

        /// <param name="startRunSpeed">Скорость, начиная с которой стоящий герой переходит в бег.</param>
        /// <param name="stopRunSpeed">Скорость, ниже которой бегущий герой останавливается. Не больше startRunSpeed.</param>
        /// <param name="turnSpeed">Минимальная горизонтальная скорость, при которой герой разворачивается.</param>
        /// <param name="facingLeft">Начальная сторона взгляда.</param>
        public HeroAnimationState(float startRunSpeed, float stopRunSpeed, float turnSpeed, bool facingLeft)
        {
            if (startRunSpeed <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(startRunSpeed), "Порог начала бега должен быть положительным.");
            }

            if (stopRunSpeed < 0f || stopRunSpeed > startRunSpeed)
            {
                throw new ArgumentOutOfRangeException(nameof(stopRunSpeed), "Порог остановки должен лежать в диапазоне [0; startRunSpeed].");
            }

            if (turnSpeed < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(turnSpeed), "Порог разворота не может быть отрицательным.");
            }

            _startRunSpeed = startRunSpeed;
            _stopRunSpeed = stopRunSpeed;
            _turnSpeed = turnSpeed;
            FacingLeft = facingLeft;
        }

        /// <summary>
        /// Обновляет состояние по смещению за кадр. При deltaTime ≤ 0 (пауза) состояние не меняется.
        /// </summary>
        public void Step(float deltaX, float deltaY, float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            float distance = (float)Math.Sqrt(deltaX * deltaX + deltaY * deltaY);
            ApplySpeed(distance / deltaTime);

            float horizontalSpeed = deltaX / deltaTime;
            if (horizontalSpeed <= -_turnSpeed && _turnSpeed > 0f)
            {
                FacingLeft = true;
            }
            else if (horizontalSpeed >= _turnSpeed && _turnSpeed > 0f)
            {
                FacingLeft = false;
            }
        }

        /// <summary>Задаёт скорость напрямую (ручной режим и проверка в инспекторе). Сторона взгляда не меняется.</summary>
        public void ApplySpeed(float speed)
        {
            Speed = speed < 0f ? 0f : speed;
            IsRunning = IsRunning ? Speed > _stopRunSpeed : Speed >= _startRunSpeed;
        }

        /// <summary>Явно разворачивает героя (например, лицом к цели атаки).</summary>
        public void Face(bool left)
        {
            FacingLeft = left;
        }
    }
}
