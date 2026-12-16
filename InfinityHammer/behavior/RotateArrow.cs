using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
namespace InfinityHammer;

[HarmonyPatch]
public class RotateArrow : MonoBehaviour
{
  private const float BlinkTime = 1f;
  private const int Blinks = 2;
  private const float Spacing = 0.75f;
  private const float Margin = 0.5f;
  private const float Speed = 1.5f;
  private static readonly Color[] AxisColors = [Color.red, Color.green, Color.blue];
  private static RotateArrow? Instance;
  private static GameObject? LastGhost;
  private static int LastYaw;
#nullable disable
  private GameObject Ghost;
  private Renderer Renderer;
  private Material Material;
  private Mesh Mesh;
#nullable enable
  private int Heads;
  private float Radius;
  private float Sign;
  private Vector3 Axis;
  private Vector3 Start;
  private Vector3[] Vertices = [];
  private Color[] Colors = [];
  private Vector3 LocalCenter;
  private float Timer;

  [HarmonyPatch(typeof(Player), nameof(Player.UpdatePlacementGhost)), HarmonyPostfix]
  static void CheckYaw(Player __instance)
  {
    var ghost = __instance.m_placementGhost;
    var yaw = __instance.m_placeRotation;
    if (ghost && ghost == LastGhost && yaw != LastYaw)
      Show(1, yaw - LastYaw, true);
    LastGhost = ghost;
    LastYaw = yaw;
  }

  public static void SyncYaw(int yaw) => LastYaw = yaw;

  public static void Show(int axis, float sign, bool world = false)
  {
    if (PlaceRotation.Comfy != null || PlaceRotation.Reloaded != null || sign == 0f) return;
    var ghost = HammerHelper.GetPlacementGhost();
    if (Instance) Destroy(Instance!.gameObject);
    if (!ghost || Configuration.HideRotateArrow) return;
    Instance = new GameObject("RotateArrow").AddComponent<RotateArrow>();
    Instance.Init(ghost, axis, Mathf.Sign(sign), world);
  }

  private void Init(GameObject ghost, int axis, float sign, bool world)
  {
    Ghost = ghost;
    Sign = sign;
    Material = new Material(Shader.Find("Hidden/Internal-Colored"));
    Material.color = AxisColors[axis];
    Material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
    Material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
    Material.SetInt("_Cull", (int)CullMode.Back);
    Material.SetInt("_ZWrite", 0);
    Material.SetInt("_ZTest", (int)CompareFunction.LessEqual);
    Mesh = new Mesh();
    gameObject.AddComponent<MeshFilter>().mesh = Mesh;
    Renderer = gameObject.AddComponent<MeshRenderer>();
    Renderer.material = Material;
    Renderer.shadowCastingMode = ShadowCastingMode.Off;

    var rotation = ghost.transform.rotation;
    var area = MoveArrow.Measure(ghost, rotation);
    LocalCenter = area.center;
    Axis = Vector3.zero;
    Axis[axis] = 1f;
    if (world) Axis = Quaternion.Inverse(rotation) * Vector3.up;
    Start = Vector3.Cross(Axis, Mathf.Abs(Axis.y) < 0.9f ? Vector3.up : Vector3.forward).normalized;
    Radius = Vector3.ProjectOnPlane(area.extents, Axis).magnitude + Margin;
    Heads = Mathf.CeilToInt(2f * Mathf.PI * Radius / Spacing);
    Vertices = new Vector3[Heads * MoveArrow.Head.Length];
    Colors = new Color[Heads * MoveArrow.Head.Length];
    UpdateVisual();
    var triangles = new int[Heads * MoveArrow.HeadTriangles.Length];
    for (var i = 0; i < triangles.Length; i++)
      triangles[i] = MoveArrow.HeadTriangles[i % MoveArrow.HeadTriangles.Length] + i / MoveArrow.HeadTriangles.Length * MoveArrow.Head.Length;
    Mesh.triangles = triangles;
    Mesh.bounds = new Bounds(Vector3.zero, (2f * Radius + 1f) * Vector3.one);
  }

  public void LateUpdate()
  {
    Timer += Time.deltaTime;
    var player = Player.m_localPlayer;
    if (!player || !Ghost || Ghost != player.m_placementGhost || Timer >= Blinks * BlinkTime)
    {
      Destroy(gameObject);
      return;
    }
    UpdateVisual();
  }

  private void UpdateVisual()
  {
    Renderer.enabled = Ghost.activeInHierarchy;
    var rotation = Ghost.transform.rotation;
    transform.position = Ghost.transform.position + rotation * LocalCenter;
    transform.rotation = rotation;

    var fade = Mathf.Sin(Mathf.PI * Timer / BlinkTime);
    var color = new Color(1f, 1f, 1f, fade * fade);
    var shade = new Color(0.5f, 0.5f, 0.5f, fade * fade);
    for (var i = 0; i < Heads; i++)
    {
      var angle = Sign * (360f * i / Heads + Mathf.Rad2Deg * Timer * Speed / Radius);
      var turn = Quaternion.AngleAxis(angle, Axis);
      var position = turn * Start * Radius;
      var head = Quaternion.LookRotation(turn * Vector3.Cross(Axis, Start) * Sign, Axis);
      for (var j = 0; j < MoveArrow.Head.Length; j++)
      {
        Vertices[i * MoveArrow.Head.Length + j] = position + head * MoveArrow.Head[j];
        Colors[i * MoveArrow.Head.Length + j] = j < 6 ? color : shade;
      }
    }
    Mesh.vertices = Vertices;
    Mesh.colors = Colors;
  }

  public void OnDestroy()
  {
    Destroy(Material);
    Destroy(Mesh);
  }
}
