using UnityEngine;

namespace Solutio.Battle
{
    /// <summary>
    /// День 17. Визуал крипа (View): спрайт, разворот по направлению движения, сортировка по глубине
    /// и лёгкое покачивание при ходьбе. Состояния модели не меняет.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CreepView : MonoBehaviour
    {
        private const float MoveThreshold = 0.0002f;
        private const float BobAmplitude = 0.012f;
        private const float BobFrequency = 11f;
        private const float StepInterval = 0.16f;

        private SpriteRenderer _body;
        private Transform _bodyTransform;
        private Vector3 _lastPosition;
        private int _lastSortingOrder = int.MinValue;
        private float _bobPhase;
        private Sprite _frameA;
        private Sprite _frameB;
        private float _stepTimer;
        private bool _showB;

        /// <summary>Создаёт дочерний объект спрайта (однократно) и задаёт внешний вид.</summary>
        public void Setup(Sprite sprite, Color tint, float height, bool faceLeft, Sprite stepSprite = null)
        {
            if (_body == null)
            {
                GameObject bodyObject = new GameObject("Body");
                _bodyTransform = bodyObject.transform;
                _bodyTransform.SetParent(transform, false);
                _body = bodyObject.AddComponent<SpriteRenderer>();
            }

            _frameA = sprite;
            _frameB = stepSprite;
            _stepTimer = 0f;
            _showB = false;
            _body.sprite = sprite;
            _body.color = tint;
            _body.flipX = faceLeft;

            float spriteHeight = sprite != null ? sprite.bounds.size.y : 1f;
            float scale = spriteHeight > 0.0001f ? height / spriteHeight : 1f;
            _bodyTransform.localScale = new Vector3(scale, scale, 1f);
            _bodyTransform.localPosition = Vector3.zero;

            _lastPosition = transform.position;
            _lastSortingOrder = int.MinValue;
        }

        /// <summary>Разворот к цели (true — влево).</summary>
        public void Face(bool left)
        {
            if (_body != null)
            {
                _body.flipX = left;
            }
        }

        private void LateUpdate()
        {
            if (_body == null)
            {
                return;
            }

            Vector3 position = transform.position;
            float dx = position.x - _lastPosition.x;
            float moved = (position - _lastPosition).magnitude;
            _lastPosition = position;

            if (Mathf.Abs(dx) > MoveThreshold)
            {
                _body.flipX = dx < 0f;
            }

            if (moved > MoveThreshold)
            {
                _bobPhase += Time.deltaTime * BobFrequency;
                _bodyTransform.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(_bobPhase)) * BobAmplitude, 0f);

                if (_frameB != null)
                {
                    _stepTimer += Time.deltaTime;
                    if (_stepTimer >= StepInterval)
                    {
                        _stepTimer -= StepInterval;
                        _showB = !_showB;
                        _body.sprite = _showB ? _frameB : _frameA;
                    }
                }
            }
            else
            {
                _bodyTransform.localPosition = Vector3.zero;
                if (_frameB != null && _showB)
                {
                    _showB = false;
                    _body.sprite = _frameA;
                }
            }

            int order = BattleMapMath.GetDepthSortingOrder(position.y);
            if (order != _lastSortingOrder)
            {
                _lastSortingOrder = order;
                _body.sortingOrder = order;
            }
        }
    }
}
