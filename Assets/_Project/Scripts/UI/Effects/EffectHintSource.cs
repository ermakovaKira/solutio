using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Solutio.UI.Effects
{
    /// <summary>
    /// Подсказка эффекта для карточки, строки или ячейки: при наведении показывает
    /// EffectHintPlate рядом с курсором. При отключении объекта плашка прячется.
    /// Не реализует IBeginDragHandler, чтобы не перехватывать перетаскивание у ScrollRect.
    /// Компонент добавляется в коде через Attach, правки префабов и сцен не нужны.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EffectHintSource : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler
    {
        private string _effectName;
        private string _effectDescription;
        private bool _hasData;
        private bool _isHovered;

        /// <summary>Возвращает компонент на объекте, добавляя его при необходимости, и делает объект целью наведения.</summary>
        public static EffectHintSource Attach(GameObject target)
        {
            EffectHintSource source = target.GetComponent<EffectHintSource>();
            if (source == null)
            {
                source = target.AddComponent<EffectHintSource>();
            }

            source.EnsureRaycastTarget();
            return source;
        }

        /// <summary>Задаёт эффект для показа. Если курсор уже над объектом, плашка обновляется сразу.</summary>
        public void SetEffect(string effectName, string effectDescription)
        {
            _effectName = effectName;
            _effectDescription = effectDescription;
            _hasData = !string.IsNullOrWhiteSpace(effectDescription);

            if (_isHovered && _hasData)
            {
                EffectHintPlate.Get().Show(_effectName, _effectDescription);
            }
        }

        /// <summary>Убирает эффект (ячейка пуста) и прячет плашку, если она показана.</summary>
        public void Clear()
        {
            _hasData = false;
            _effectName = null;
            _effectDescription = null;
            EffectHintPlate.TryHide();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (eventData != null && eventData.dragging)
            {
                return;
            }

            _isHovered = true;
            if (_hasData)
            {
                EffectHintPlate.Get().Show(_effectName, _effectDescription);
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isHovered = false;
            EffectHintPlate.TryHide();
        }

        private void OnDisable()
        {
            if (_isHovered)
            {
                _isHovered = false;
                EffectHintPlate.TryHide();
            }
        }

        private void EnsureRaycastTarget()
        {
            Graphic graphic = GetComponent<Graphic>();
            if (graphic == null)
            {
                Image image = gameObject.AddComponent<Image>();
                image.color = Color.clear;
                image.raycastTarget = true;
                return;
            }

            graphic.raycastTarget = true;
        }
    }
}
