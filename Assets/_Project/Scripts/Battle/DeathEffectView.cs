using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Solutio.Battle
{
    /// <summary>Вид анимации гибели.</summary>
    public enum DeathStyle
    {
        Hero = 0,
        Creep = 1,
        Structure = 2
    }

    /// <summary>
    /// День 18. Анимация деструкции юнита (View). Модель к этому моменту уже обновлена движком,
    /// компонент только красиво убирает объект: герой и крип сжимаются, заваливаются и гаснут,
    /// постройка трясётся, гаснет вместе со светом и рассыпается осколками.
    /// После конца анимации вызывается onDone (скрытие, возврат в пул). ResetVisual возвращает внешний вид.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DeathEffectView : MonoBehaviour
    {
        private const float UnitDuration = 0.45f;
        private const float StructureDuration = 0.9f;
        private const int ShardCount = 12;
        private const int ShardSortingOrder = 5500;

        private static Sprite _shardSprite;
        private static Texture2D _shardTexture;

        private SpriteRenderer[] _sprites;
        private Color[] _colors;
        private LineRenderer[] _lines;
        private Light2D[] _lights;
        private float[] _intensities;
        private Vector3 _scale;
        private Quaternion _rotation;
        private bool _captured;
        private bool _dying;
        private Sequence _sequence;

        public bool IsPlaying => _dying;

        /// <summary>Возвращает компонент на объекте (добавляет, если нет).</summary>
        public static DeathEffectView Get(GameObject target)
        {
            DeathEffectView view = target.GetComponent<DeathEffectView>();
            return view != null ? view : target.AddComponent<DeathEffectView>();
        }

        public void Play(DeathStyle style, Action onDone)
        {
            if (_dying)
            {
                return;
            }

            Capture();
            _dying = true;
            for (int i = 0; i < _lines.Length; i++)
            {
                if (_lines[i] != null)
                {
                    _lines[i].enabled = false;
                }
            }

            _sequence?.Kill();
            _sequence = DOTween.Sequence().SetUpdate(true).SetRecyclable(false).SetTarget(this);

            if (style == DeathStyle.Structure)
            {
                BuildStructure(_sequence);
            }
            else
            {
                BuildUnit(_sequence);
            }

            _sequence.OnComplete(() =>
            {
                _dying = false;
                onDone?.Invoke();
            });
        }

        /// <summary>Восстанавливает масштаб, поворот, цвета и маркер стороны (возрождение, повторное использование из пула).</summary>
        public void ResetVisual()
        {
            _sequence?.Kill();
            _sequence = null;
            _dying = false;
            if (!_captured)
            {
                return;
            }

            transform.localScale = _scale;
            transform.localRotation = _rotation;
            for (int i = 0; i < _sprites.Length; i++)
            {
                if (_sprites[i] != null)
                {
                    _sprites[i].color = _colors[i];
                }
            }

            for (int i = 0; i < _lines.Length; i++)
            {
                if (_lines[i] != null)
                {
                    _lines[i].enabled = true;
                }
            }

            for (int i = 0; i < _lights.Length; i++)
            {
                if (_lights[i] != null)
                {
                    _lights[i].intensity = _intensities[i];
                }
            }

            _captured = false;
        }

        private void Capture()
        {
            if (_captured)
            {
                return;
            }

            _sprites = GetComponentsInChildren<SpriteRenderer>(true);
            _lines = GetComponentsInChildren<LineRenderer>(true);
            _lights = GetComponentsInChildren<Light2D>(true);
            _colors = new Color[_sprites.Length];
            for (int i = 0; i < _sprites.Length; i++)
            {
                _colors[i] = _sprites[i].color;
            }

            _intensities = new float[_lights.Length];
            for (int i = 0; i < _lights.Length; i++)
            {
                _intensities[i] = _lights[i].intensity;
            }

            _scale = transform.localScale;
            _rotation = transform.localRotation;
            _captured = true;
        }

        private void BuildUnit(Sequence sequence)
        {
            float sign = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            sequence.Join(transform.DOScale(new Vector3(_scale.x * 0.35f, _scale.y * 0.2f, _scale.z), UnitDuration).SetEase(Ease.InQuad));
            sequence.Join(transform.DOLocalRotate(new Vector3(0f, 0f, 70f * sign), UnitDuration).SetEase(Ease.OutQuad));
            sequence.Join(DOVirtual.Float(1f, 0f, UnitDuration, SetAlpha).SetEase(Ease.InQuad));
        }

        private void BuildStructure(Sequence sequence)
        {
            Vector3 origin = transform.position;
            SpawnShards(origin);

            sequence.Join(transform.DOShakePosition(StructureDuration * 0.6f, new Vector3(0.12f, 0.06f, 0f), 28, 90f, false, false).SetUpdate(true));
            sequence.Join(DOVirtual.Float(1f, 0f, StructureDuration, value =>
            {
                SetAlpha(value);
                for (int i = 0; i < _lights.Length; i++)
                {
                    if (_lights[i] != null)
                    {
                        _lights[i].intensity = _intensities[i] * value;
                    }
                }
            }).SetEase(Ease.InQuad));
            sequence.Join(transform.DOScaleY(_scale.y * 0.55f, StructureDuration).SetEase(Ease.InCubic));
            sequence.OnKill(() =>
            {
                if (this != null)
                {
                    transform.position = origin;
                }
            });
        }

        private void SetAlpha(float value)
        {
            for (int i = 0; i < _sprites.Length; i++)
            {
                if (_sprites[i] != null)
                {
                    Color c = _colors[i];
                    c.a *= value;
                    _sprites[i].color = c;
                }
            }
        }

        private void SpawnShards(Vector3 origin)
        {
            Sprite sprite = GetShardSprite();
            Color tint = _colors.Length > 0 ? _colors[0] : Color.white;
            tint.a = 1f;
            for (int i = 0; i < ShardCount; i++)
            {
                GameObject shard = new GameObject("Shard");
                shard.transform.position = origin + new Vector3(UnityEngine.Random.Range(-0.2f, 0.2f), UnityEngine.Random.Range(0.1f, 0.5f), 0f);
                float size = UnityEngine.Random.Range(0.05f, 0.12f);
                shard.transform.localScale = new Vector3(size, size, 1f);
                shard.transform.rotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));

                SpriteRenderer renderer = shard.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                renderer.color = Color.Lerp(tint, new Color(0.25f, 0.22f, 0.2f, 1f), UnityEngine.Random.value);
                renderer.sortingOrder = ShardSortingOrder;

                float angle = UnityEngine.Random.Range(20f, 160f) * Mathf.Deg2Rad;
                float distance = UnityEngine.Random.Range(0.3f, 0.8f);
                Vector3 target = shard.transform.position + new Vector3(Mathf.Cos(angle) * distance, Mathf.Sin(angle) * distance * 0.6f - 0.35f, 0f);
                float life = UnityEngine.Random.Range(0.6f, 1f);

                Sequence shardSequence = DOTween.Sequence().SetUpdate(true).SetRecyclable(false).SetTarget(shard);
                shardSequence.Join(shard.transform.DOMove(target, life).SetEase(Ease.OutQuad));
                shardSequence.Join(shard.transform.DORotate(new Vector3(0f, 0f, UnityEngine.Random.Range(-360f, 360f)), life, RotateMode.FastBeyond360));
                shardSequence.Join(renderer.DOFade(0f, life).SetEase(Ease.InQuad));
                shardSequence.OnComplete(() => Destroy(shard));
            }
        }

        private static Sprite GetShardSprite()
        {
            if (_shardSprite == null)
            {
                _shardTexture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                Color32[] pixels = { Color.white, Color.white, Color.white, Color.white };
                _shardTexture.SetPixels32(pixels);
                _shardTexture.Apply();
                _shardSprite = Sprite.Create(_shardTexture, new Rect(0f, 0f, 2f, 2f), new Vector2(0.5f, 0.5f), 2f);
            }

            return _shardSprite;
        }

        private void OnDestroy()
        {
            _sequence?.Kill();
        }
    }
}
