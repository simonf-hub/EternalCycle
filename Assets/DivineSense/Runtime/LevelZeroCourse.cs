using System.Collections.Generic;
using UnityEngine;

namespace DivineSense
{
    [DisallowMultipleComponent]
    public sealed class LevelZeroCourse : MonoBehaviour
    {
        public GameObject PlatformPrefab;
        public GameObject CheckpointPrefab;
        [SerializeField] private FollowerCollectible movementGemPrefab;
        [SerializeField] private GameObject controlsInstructions;
        [SerializeField] private GameObject dashInstructions;

        private const float LaunchEdge = 4f;
        private const float LandingEdge = 10.45f;
        private const float RiseEdge = 14.8f;
        private const float LaunchHeight = -2f;
        private const float LandingHeight = -2.3f;
        private const float UpperWalkwayHeight = .9f;
        private const float BlessingFloorHeight = .35f;
        private const float FirstGateX = 22f;
        private const float SecondGateX = 44.5f;
        private const float ThirdGateX = 74f;

        private static readonly Color Stone = new Color(.22f, .30f, .39f);
        private static readonly Color StoneEdge = new Color(.52f, .71f, .71f);
        private static readonly Color GateFrame = new Color(.31f, .34f, .44f);
        private static readonly Color GateColor = new Color(.64f, .42f, .24f);
        private static readonly Color Gold = new Color(1f, .79f, .45f);

        private readonly BoxCollider2D[] gates = new BoxCollider2D[3];
        private readonly GameObject[] gateVisuals = new GameObject[3];
        private readonly BoxCollider2D[] checkpoints = new BoxCollider2D[4];
        private readonly Transform[,] spawns = new Transform[4, 2];
        private readonly List<CrumblingPlatform> steppedPlatforms = new List<CrumblingPlatform>(3);

        private Transform course;
        private Sprite slicedStone;
        private LevelZeroMovementDemo movementDemo;

        public float FallHeight => -7.5f;
        public float LeftLimit => -5f;
        public float RightLimit => 90f;
        public Transform BlessingHall { get; private set; }
        public float BlessingEnd => ThirdGateX;
        public Transform ZeusLocation { get; private set; }
        public int CrumbleCount { get; private set; }
        internal bool MovementGemCollected { get; private set; }

        public int CrumbledCount
        {
            get
            {
                int count = 0;
                foreach (var platform in steppedPlatforms)
                    if (!platform)
                        count++;
                return count;
            }
        }

        public void Build(GameSession session)
        {
            if (course)
                return;

            var stone = PlatformPrefab.GetComponent<SpriteRenderer>().sprite;
            // Keep the prefab's rounded corners at their original size for wide floors.
            slicedStone = Sprite.Create(stone.texture, stone.rect, new Vector2(.5f, .5f),
                stone.pixelsPerUnit, 0, SpriteMeshType.FullRect, new Vector4(8f, 8f, 8f, 8f));
            course = CreateMarker("Level 0 course", transform, Vector2.zero);
            var movement = CreateMarker("Movement practice", course, Vector2.zero);
            var temporary = CreateMarker("Temporary platforms", course, Vector2.zero);
            var blessings = CreateMarker("Blessing hall", course, Vector2.zero);
            var zeus = CreateMarker("Zeus's chamber", course, Vector2.zero);

            // Each shared obstacle is wider or higher than a normal jump. Both movement
            // kits have a way across, plus a solid landing to prepare for the next obstacle.
            AddFloor("Launch", movement, LeftLimit, LaunchEdge, LaunchHeight, 1.05f);
            AddFloor("Land from the gap", movement, LandingEdge, RiseEdge, LandingHeight, .85f);
            AddFloor("High landing and terrace", movement, RiseEdge, 26f, UpperWalkwayHeight, 3.2f);
            AddCheckpoint(0, movement, .5f, LaunchHeight);
            AddGate(0, movement, FirstGateX, UpperWalkwayHeight);
            var gemPosition = new Vector2((LaunchEdge + LandingEdge) * .5f, LaunchHeight + 2.9f);
            var gem = Instantiate(movementGemPrefab, gemPosition, Quaternion.identity, movement);
            gem.name = "Movement gem";
            gem.transform.localScale = Vector3.one * 1.5f;
            gem.ScaleVisual(.5f);
            gem.Session = session;
            gem.Collected += () => MovementGemCollected = true;

            var demonstration = CreateMarker("Movement Demo", movement, Vector2.zero).gameObject;
            demonstration.SetActive(false);
            movementDemo = demonstration.AddComponent<LevelZeroMovementDemo>();
            movementDemo.Initialize(session.Registry.Players[0].Visuals, session.Registry.Players[1].Visuals,
                new Vector2(LaunchEdge, LaunchHeight), new Vector2(LandingEdge, LandingHeight),
                new Vector2(RiseEdge, UpperWalkwayHeight));

            AddFloor("Recovery floor", temporary, 26f, 41f, -.6f, .9f);
            AddCheckpoint(1, temporary, 24f, UpperWalkwayHeight);
            AddCrumblingPlatform(session, temporary, 29.7f, 1.05f, 2.7f);
            AddCrumblingPlatform(session, temporary, 34.2f, 1.4f, 2.6f);
            AddCrumblingPlatform(session, temporary, 38.7f, .95f, 2.8f);
            AddGate(1, temporary, SecondGateX, BlessingFloorHeight);

            AddFloor("Gallery and Zeus's walkway", blessings, 41f, RightLimit, BlessingFloorHeight, 1.05f);
            AddCheckpoint(2, blessings, 46.7f, BlessingFloorHeight);
            BlessingHall = CreateMarker("Blessing hall entrance", blessings, new Vector2(SecondGateX, BlessingFloorHeight));
            AddGate(2, blessings, ThirdGateX, BlessingFloorHeight);

            AddCheckpoint(3, zeus, 76.25f, BlessingFloorHeight);
            ZeusLocation = CreateMarker("Zeus", zeus, new Vector2(84f, BlessingFloorHeight));
            AddBarrier(movement, "Left edge", LeftLimit - .25f);
            AddBarrier(zeus, "Right edge", RightLimit + .25f);
        }

        public Vector2 Spawn(int area, int player) => spawns[area, player].position;

        private bool AtCheckpoint(int area, PlayerContext player) =>
            player.CanAct && checkpoints[area].OverlapPoint(player.Endpoint);

        public bool EnteredArea(int area, PlayerContext player)
        {
            if (area == 0)
                return AtCheckpoint(area, player);

            // A jumping player can pass over the painted pad. Crossing the boundary still
            // counts, and a player who reached it first can keep moving while waiting.
            return player.CanAct && player.Endpoint.x >= gates[area - 1].transform.position.x + .7f
                && player.Endpoint.y >= FallHeight;
        }

        public void OpenGate(int area)
        {
            gates[area].enabled = false;
            gateVisuals[area].SetActive(false);
        }

        internal void SetMovementDemoVisible(bool visible)
        {
            movementDemo.gameObject.SetActive(visible);
            if (controlsInstructions)
                controlsInstructions.SetActive(visible);
        }

        internal void SetDashInstructionsVisible(bool visible)
        {
            if (dashInstructions)
                dashInstructions.SetActive(visible);
        }

        private void AddCheckpoint(int index, Transform parent, float x, float top)
        {
            var checkpoint = Instantiate(CheckpointPrefab, new Vector2(x, top), Quaternion.identity, parent);
            checkpoint.name = $"Checkpoint {index + 1}";
            checkpoints[index] = checkpoint.GetComponent<BoxCollider2D>();
            spawns[index, 0] = checkpoint.transform.Find("Ambro spawn");
            spawns[index, 1] = checkpoint.transform.Find("Sia spawn");
        }

        private void AddGate(int index, Transform parent, float x, float floor)
        {
            gates[index] = AddBarrier(parent, $"Area {index + 1} gate", x);
            Transform frame = gates[index].transform;
            AddSlab("Left post", frame, new Vector2(x - .9f, floor + 1.74f), new Vector2(.3f, 3.48f),
                GateFrame, Gold, solid: false);
            AddSlab("Right post", frame, new Vector2(x + .9f, floor + 1.74f), new Vector2(.3f, 3.48f),
                GateFrame, Gold, solid: false);
            AddSlab("Lintel", frame, new Vector2(x, floor + 3.48f), new Vector2(2.35f, .42f),
                GateFrame, Gold, solid: false);
            gateVisuals[index] = AddSlab("Locked gate", frame, new Vector2(x, floor + 1.72f), new Vector2(.5f, 3.44f),
                GateColor, Gold, solid: false);
        }

        private BoxCollider2D AddBarrier(Transform parent, string name, float x)
        {
            const float top = 19f;
            float bottom = FallHeight - 1f;
            var marker = CreateMarker(name, parent, new Vector2(x, (top + bottom) * .5f));
            marker.gameObject.layer = LayerMask.NameToLayer("Ground");
            var barrier = marker.gameObject.AddComponent<BoxCollider2D>();
            barrier.size = new Vector2(.5f, top - bottom);
            return barrier;
        }

        private void AddFloor(string name, Transform parent, float left, float right, float top, float depth)
        {
            AddSlab(name, parent, new Vector2((left + right) * .5f, top - depth * .5f),
                new Vector2(right - left, depth), Stone, StoneEdge);
        }

        private GameObject AddSlab(string name, Transform parent, Vector2 center, Vector2 size, Color stone, Color edge,
            bool solid = true)
        {
            var slab = Instantiate(PlatformPrefab, center, Quaternion.identity, parent);
            slab.name = name;
            var collider = slab.GetComponent<BoxCollider2D>();
            collider.size = size;
            collider.enabled = solid;
            SizeStone(slab.GetComponent<SpriteRenderer>(), size, stone);

            const float inlayHeight = .11f;
            var inlay = slab.transform.Find("Edge").GetComponent<SpriteRenderer>();
            inlay.transform.localScale = Vector3.one;
            inlay.transform.localPosition = new Vector3(0f, (size.y - inlayHeight) * .5f, 0f);
            SizeStone(inlay, new Vector2(size.x, inlayHeight), edge);
            return slab;
        }

        private void SizeStone(SpriteRenderer renderer, Vector2 size, Color color)
        {
            renderer.sprite = slicedStone;
            renderer.drawMode = SpriteDrawMode.Sliced;
            renderer.size = size;
            renderer.color = color;
        }

        private void AddCrumblingPlatform(GameSession session, Transform parent, float x, float top, float width)
        {
            const float depth = .33f;
            var instance = Instantiate(session.Settings.CrumblePrefab, new Vector2(x, top - depth * .5f),
                Quaternion.identity, parent);
            instance.name = $"Temporary platform {++CrumbleCount}";
            instance.transform.localScale = new Vector3(width, depth, 1f);

            var platform = instance.GetComponent<CrumblingPlatform>();
            platform.Scroller.Session = session;
            // Keep the countdown and collisions from the arena prefab. A horizontal
            // tutorial platform must stay put even when the shared camera leaves it behind.
            platform.Scroller.enabled = false;
            foreach (var follower in instance.GetComponentsInChildren<FollowerCollectible>())
            {
                follower.gameObject.SetActive(false);
                Destroy(follower.gameObject);
            }
            platform.Started += () => steppedPlatforms.Add(platform);
        }

        private static Transform CreateMarker(string name, Transform parent, Vector2 position)
        {
            var marker = new GameObject(name).transform;
            marker.SetParent(parent);
            marker.position = position;
            return marker;
        }

        private void OnDestroy()
        {
            if (slicedStone)
                Destroy(slicedStone);
        }
    }
}
