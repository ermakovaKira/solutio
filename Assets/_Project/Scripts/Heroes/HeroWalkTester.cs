using UnityEngine;

namespace Solutio.Heroes
{
    /// <summary>Тестовое движение героя прямо вправо с возвратом в начало у правого края.</summary>
    [DisallowMultipleComponent]
    public sealed class HeroWalkTester : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float walkSpeed = 0.6f;
        [SerializeField] private float startX = -6f;
        [SerializeField] private float endX = 6f;

        private HeroAnimatorView _view;

        public void Configure(float speed, float from, float to)
        {
            walkSpeed = speed;
            startX = from;
            endX = to;
        }

        private void Awake()
        {
            _view = GetComponent<HeroAnimatorView>();
        }

        private void Start()
        {
            if (_view != null)
            {
                _view.Face(false);
            }
        }

        private void Update()
        {
            Transform t = transform;
            Vector3 p = t.position;
            p.x += walkSpeed * Time.deltaTime;
            if (p.x > endX)
            {
                p.x = startX;
            }
            t.position = p;
        }
    }
}
