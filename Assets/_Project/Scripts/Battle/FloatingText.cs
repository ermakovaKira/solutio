using System;
using DG.Tweening;
using TMPro;
using UnityEngine;

namespace Solutio.Battle
{
    /// <summary>
    /// День 18. Всплывающий текст в мире («+50», «+250»): всплывает вверх, «выпрыгивает» по масштабу и гаснет.
    /// Шрифт — по умолчанию из TMP Settings (Underdog SDF). Объекты берутся из пула GoldManager.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FloatingText : MonoBehaviour
    {
        private const int SortingOrder = 6000;
        private const float FadeStart = 0.6f;

        private TextMeshPro _text;

        public static FloatingText Create(Transform parent)
        {
            GameObject textObject = new GameObject("FloatingText");
            textObject.transform.SetParent(parent, false);
            FloatingText view = textObject.AddComponent<FloatingText>();
            view.Build();
            textObject.SetActive(false);
            return view;
        }

        private void Build()
        {
            _text = gameObject.AddComponent<TextMeshPro>();
            _text.alignment = TextAlignmentOptions.Center;
            _text.textWrappingMode = TextWrappingModes.NoWrap;
            _text.fontStyle = FontStyles.Bold;
            _text.raycastTarget = false;
            _text.outlineWidth = 0.22f;
            _text.outlineColor = new Color32(0, 0, 0, 255);
            _text.sortingOrder = SortingOrder;
        }

        /// <summary>Запускает анимацию. По окончании вызывает onDone (возврат в пул).</summary>
        public void Play(string message, Color color, float fontSize, Vector3 start, float rise, float duration, Action<FloatingText> onDone)
        {
            DOTween.Kill(gameObject);
            _text.text = message;
            _text.fontSize = fontSize;
            _text.color = color;

            Transform cached = transform;
            cached.position = start;
            cached.localScale = Vector3.one * 0.5f;
            gameObject.SetActive(true);

            DOVirtual.Float(0f, 1f, duration, t =>
                {
                    float eased = 1f - (1f - t) * (1f - t);
                    cached.position = new Vector3(start.x, start.y + rise * eased, start.z);

                    float pop = t < 0.18f ? Mathf.Lerp(0.5f, 1.25f, t / 0.18f) : Mathf.Lerp(1.25f, 1f, Mathf.Clamp01((t - 0.18f) / 0.2f));
                    cached.localScale = new Vector3(pop, pop, 1f);

                    float alpha = t < FadeStart ? 1f : 1f - (t - FadeStart) / (1f - FadeStart);
                    Color c = color;
                    c.a = alpha;
                    _text.color = c;
                })
                .SetEase(Ease.Linear)
                .SetUpdate(true)
                .SetRecyclable(false)
                .SetTarget(gameObject)
                .OnComplete(() =>
                {
                    gameObject.SetActive(false);
                    onDone?.Invoke(this);
                });
        }

        private void OnDestroy()
        {
            DOTween.Kill(gameObject);
        }
    }
}
