using UnityEngine;

namespace MicroSense
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider2D), typeof(SpriteRenderer))]
    public sealed class SensePlatform : MonoBehaviour
    {
        [SerializeField] private bool _initiallyExists = true;
        [SerializeField] private Collider2D _platformCollider;
        [SerializeField] private SpriteRenderer[] _visuals;
        [SerializeField, Range(0f, 1f)] private float _absentAlpha = .15f;
        [SerializeField] private GameObject _attachedContent;

        private float[] _solidAlphas;

        public bool InitiallyExists => _initiallyExists;
        public bool Exists { get; private set; }
        public bool IsSolid => _platformCollider && _platformCollider.enabled && !_platformCollider.isTrigger;
        public bool HasExisted { get; private set; }
        public bool HasBeenAbsent { get; private set; }

        private void Awake()
        {
            if (!_platformCollider)
                _platformCollider = GetComponent<Collider2D>();
            if (_visuals == null || _visuals.Length == 0)
                _visuals = GetComponentsInChildren<SpriteRenderer>(true);

            _solidAlphas = new float[_visuals.Length];
            for (int i = 0; i < _visuals.Length; i++)
            {
                if (_visuals[i])
                    _solidAlphas[i] = _visuals[i].color.a;
            }

            ResetPlatform();
        }

        public void ConfigureInitialState(bool initiallyExists)
        {
            _initiallyExists = initiallyExists;
            if (Application.isPlaying)
            {
                ResetPlatform();
            }
            else
            {
                if (!_platformCollider)
                    _platformCollider = GetComponent<Collider2D>();
                _platformCollider.isTrigger = !initiallyExists;
            }
        }

        public bool IsWithinRange(Vector2 origin, float radius)
        {
            return _platformCollider && _platformCollider.enabled &&
                Vector2.Distance(origin, _platformCollider.ClosestPoint(origin)) <= radius;
        }

        public void SetExists(bool exists)
        {
            Exists = exists;
            HasExisted |= exists;
            HasBeenAbsent |= !exists;

            // A trigger lets players pass through while keeping the platform detectable by Sight.
            _platformCollider.isTrigger = !exists;
            for (int i = 0; i < _visuals.Length; i++)
            {
                SpriteRenderer visual = _visuals[i];
                if (!visual)
                    continue;

                Color color = visual.color;
                color.a = _solidAlphas[i] * (exists ? 1f : _absentAlpha);
                visual.color = color;
            }

            if (_attachedContent)
                _attachedContent.SetActive(exists);
        }

        public void SetAttachedContent(GameObject content)
        {
            _attachedContent = content;
            if (_attachedContent)
                _attachedContent.SetActive(Exists);
        }

        public void ResetPlatform()
        {
            HasExisted = false;
            HasBeenAbsent = false;
            SetExists(_initiallyExists);
        }
    }
}
