using UnityEngine;
using UnityEngine.Rendering;
namespace DivineSense { [DefaultExecutionOrder(-100)] public sealed class SceneModeController : MonoBehaviour {
 public GameSession Session; public Camera Camera; public SpriteRenderer Backdrop;
 [SerializeField] private SceneMode upwardScrollMode=SceneMode.Hell;
 internal const float DeathShakeDistance = .18f;
 const float DeathShakeDuration = .28f;
 private float nextFlipAt;
 double deathShakeStartedAt = double.NegativeInfinity;
 Camera shakenCamera;
 public event System.Action<SceneMode> ModeChanged;
 public float FlipRemaining => Mathf.Max(0,nextFlipAt-Session.Now);
 internal float FlipInterval => Mathf.Max(.1f,Session.Settings.SceneFlipInterval);
 public SceneMode CurrentMode {get;private set;}
 public float ScrollVelocity=>(CurrentMode==upwardScrollMode?1:-1)*Session.Settings.ScrollSpeed;
 public Rect VisibleBounds {get{float h=Camera.orthographicSize,w=h*Camera.aspect;Vector2 p=Camera.transform.position;return new Rect(p.x-w,p.y-h,w*2,h*2);}}
 public bool Contains(Vector2 p){var r=VisibleBounds;float m=Session.Settings.BoundaryMargin;return p.x>=r.xMin-m&&p.x<=r.xMax+m&&p.y>=r.yMin-m&&p.y<=r.yMax+m;}
 void Start(){CurrentMode=Session.Settings.InitialSceneMode;nextFlipAt=FlipInterval;Refresh();}
 void Update(){
 if(!Session.IsPlaying||Session.IsPuzzle)return;
 float interval=FlipInterval;
 while(Session.Now>=nextFlipAt){nextFlipAt+=interval;ToggleMode();}
 }
 public void ToggleMode(){if(!Session.IsPlaying||Session.IsPuzzle)return;CurrentMode=CurrentMode==SceneMode.Heaven?SceneMode.Hell:SceneMode.Heaven;Refresh();ModeChanged?.Invoke(CurrentMode);}
 void Refresh(){Camera.backgroundColor=CurrentMode==SceneMode.Heaven?new Color(.13f,.23f,.34f):new Color(.19f,.045f,.09f);if(Backdrop)Backdrop.color=Camera.backgroundColor;}

 internal void ShakeOnDeath() => deathShakeStartedAt = Time.unscaledTimeAsDouble;

 void OnEnable()
 {
     RenderPipelineManager.beginCameraRendering += ApplyDeathShake;
     RenderPipelineManager.endCameraRendering += RestoreDeathShake;
 }

 void OnDisable()
 {
     RenderPipelineManager.beginCameraRendering -= ApplyDeathShake;
     RenderPipelineManager.endCameraRendering -= RestoreDeathShake;
     deathShakeStartedAt = double.NegativeInfinity;
     ResetShakenCamera();
 }

 void ApplyDeathShake(ScriptableRenderContext context, Camera camera)
 {
     if (camera != Camera) return;

     float progress = (float)((Time.unscaledTimeAsDouble - deathShakeStartedAt) / DeathShakeDuration);
     if (progress >= 1f) return;

     float strength = DeathShakeDistance * (1f - progress) * (1f - progress);
     float phase = progress * Mathf.PI * 6f;
     var offset = new Vector3(Mathf.Sin(phase), Mathf.Cos(phase * 1.3f), 0f) * strength;
     // Offset the rendered view while gameplay and the audio listener use the camera transform.
     camera.worldToCameraMatrix = Matrix4x4.Translate(offset) * camera.worldToCameraMatrix;
     shakenCamera = camera;
 }

 void RestoreDeathShake(ScriptableRenderContext context, Camera camera)
 {
     if (camera == shakenCamera) ResetShakenCamera();
 }

 void ResetShakenCamera()
 {
     if (shakenCamera) shakenCamera.ResetWorldToCameraMatrix();
     shakenCamera = null;
 }
} }
