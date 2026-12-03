using UnityEngine;

namespace DivineSense
{
    public sealed class FollowerCollectible : MonoBehaviour
    {
        public GameSession Session;
        [SerializeField] private Transform gemVisual;
        private bool claimed;

        internal event System.Action Collected;

        internal void ScaleVisual(float multiplier) => gemVisual.localScale *= multiplier;

        private void Start()
        {
            if (!gemVisual) return;
            Vector3 inheritedScale = transform.lossyScale;
            float inheritedWidth = Mathf.Abs(inheritedScale.x);
            if (inheritedWidth == 0f) return;

            // Platform generation stretches each row's supports to different widths.
            Vector3 visualScale = gemVisual.localScale;
            visualScale.x = visualScale.y * Mathf.Abs(inheritedScale.y) / inheritedWidth;
            gemVisual.localScale = visualScale;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            var player = other.GetComponentInParent<PlayerContext>();
            if (claimed || !player || !player.CanAct || (Session && player.Session != Session)) return;

            claimed = true;
            player.Score.Add(player.Settings.FollowerPickupValue);
            Collected?.Invoke();
            Destroy(gameObject);
        }
    }
}
