using DG.Tweening;
using UnityEngine;

namespace Solutio.Battle
{
    /// <summary>
    /// День 21. Собственная система частиц разрушения базы: вспышка, ударная волна, осколки и дым.
    /// Частицы — SpriteRenderer из пула (без Instantiate/Destroy во время взрыва), анимация DOTween на unscaledTime.
    /// Спрайт строится кодом, внешних ассетов не требуется.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BaseDestroyFx : MonoBehaviour
    {
        private const int PoolSize = 96;
        private const int ShardCount = 44;
        private const int SmokeCount = 22;
        private const int SortingOrder = 5600;

        private static Sprite _squareSprite;
        private static Sprite _circleSprite;

        private SpriteRenderer[] _pool;
        private int _next;

        /// <summary>Запускает взрыв в точке мира. tint — цвет стороны разрушенной базы.</summary>
        public void Play(Vector2 position, Color tint)
        {
            EnsurePool();
            _next = 0;

            SpriteRenderer flash = Take(position, GetCircle(), Color.white, 0.2f, SortingOrder + 2);
            if (flash != null)
            {
                flash.transform.DOScale(3.2f, 0.35f).SetEase(Ease.OutQuad).SetUpdate(true).SetRecyclable(false);
                SpriteRenderer f = flash;
                f.DOFade(0f, 0.35f).SetEase(Ease.OutQuad).SetUpdate(true).SetRecyclable(false).OnComplete(() => Release(f));
            }

            SpriteRenderer wave = Take(position, GetCircle(), new Color(tint.r, tint.g, tint.b, 0.8f), 0.3f, SortingOrder + 1);
            if (wave != null)
            {
                wave.transform.DOScale(7f, 0.8f).SetEase(Ease.OutCubic).SetUpdate(true).SetRecyclable(false);
                SpriteRenderer w = wave;
                w.DOFade(0f, 0.8f).SetEase(Ease.OutCubic).SetUpdate(true).SetRecyclable(false).OnComplete(() => Release(w));
            }

            for (int i = 0; i < ShardCount; i++)
            {
                Color c = Color.Lerp(tint, new Color(1f, 0.85f, 0.45f, 1f), Random.value * 0.6f);
                float size = Random.Range(0.06f, 0.2f);
                SpriteRenderer s = Take(position, GetSquare(), c, size, SortingOrder);
                if (s == null)
                {
                    break;
                }

                float angle = Random.value * Mathf.PI * 2f;
                float dist = Random.Range(0.8f, 3.2f);
                Vector3 target = position + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * dist;
                float life = Random.Range(0.6f, 1.3f);
                s.transform.rotation = Quaternion.Euler(0f, 0f, Random.value * 360f);
                s.transform.DOMove(target, life).SetEase(Ease.OutCubic).SetUpdate(true).SetRecyclable(false);
                s.transform.DORotate(new Vector3(0f, 0f, Random.Range(-540f, 540f)), life, RotateMode.FastBeyond360).SetUpdate(true).SetRecyclable(false);
                SpriteRenderer sr = s;
                sr.DOFade(0f, life).SetEase(Ease.InQuad).SetUpdate(true).SetRecyclable(false).OnComplete(() => Release(sr));
            }

            for (int i = 0; i < SmokeCount; i++)
            {
                float size = Random.Range(0.3f, 0.6f);
                SpriteRenderer s = Take(position + Random.insideUnitCircle * 0.4f, GetCircle(), new Color(0.12f, 0.1f, 0.14f, 0.65f), size, SortingOrder - 1);
                if (s == null)
                {
                    break;
                }

                float life = Random.Range(1.2f, 2.2f);
                Vector3 target = s.transform.position + (Vector3)(Random.insideUnitCircle * 1.6f) + Vector3.up * Random.Range(0.4f, 1.2f);
                s.transform.DOMove(target, life).SetEase(Ease.OutQuad).SetUpdate(true).SetRecyclable(false);
                s.transform.DOScale(size * Random.Range(2.5f, 4f), life).SetEase(Ease.OutQuad).SetUpdate(true).SetRecyclable(false);
                SpriteRenderer sr = s;
                sr.DOFade(0f, life).SetEase(Ease.InQuad).SetUpdate(true).SetRecyclable(false).OnComplete(() => Release(sr));
            }
        }

        private void EnsurePool()
        {
            if (_pool != null)
            {
                return;
            }

            _pool = new SpriteRenderer[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                GameObject go = new GameObject("BaseFxParticle");
                go.transform.SetParent(transform, false);
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sortingOrder = SortingOrder;
                sr.enabled = false;
                _pool[i] = sr;
            }
        }

        private SpriteRenderer Take(Vector2 position, Sprite sprite, Color color, float scale, int order)
        {
            for (int n = 0; n < _pool.Length; n++)
            {
                SpriteRenderer sr = _pool[(_next + n) % _pool.Length];
                if (sr.enabled)
                {
                    continue;
                }

                _next = (_next + n + 1) % _pool.Length;
                sr.sprite = sprite;
                sr.color = color;
                sr.sortingOrder = order;
                sr.transform.position = new Vector3(position.x, position.y, 0f);
                sr.transform.rotation = Quaternion.identity;
                sr.transform.localScale = Vector3.one * scale;
                sr.enabled = true;
                return sr;
            }

            return null;
        }

        private static void Release(SpriteRenderer sr)
        {
            if (sr != null)
            {
                sr.enabled = false;
            }
        }

        private static Sprite GetSquare()
        {
            if (_squareSprite == null)
            {
                Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                t.SetPixels32(new Color32[] { Color.white, Color.white, Color.white, Color.white });
                t.Apply();
                _squareSprite = Sprite.Create(t, new Rect(0f, 0f, 2f, 2f), new Vector2(0.5f, 0.5f), 2f);
            }

            return _squareSprite;
        }

        private static Sprite GetCircle()
        {
            if (_circleSprite == null)
            {
                const int size = 64;
                Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
                Color32[] px = new Color32[size * size];
                float r = size * 0.5f;
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
                        byte a = (byte)(Mathf.Clamp01(1f - d) * 255f);
                        px[y * size + x] = new Color32(255, 255, 255, a);
                    }
                }

                t.SetPixels32(px);
                t.Apply();
                _circleSprite = Sprite.Create(t, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
            }

            return _circleSprite;
        }
    }
}
