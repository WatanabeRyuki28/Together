using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class BoilerGimmick : MonoBehaviour, IInteractable
{
    public enum PlatformMoveMode
    {
        Linear, // スタート〜エンドの直線移動
        Snake   // 複数ウェイポイントをたどるスネーク移動
    }

    private const float MinTopSurfaceNormalY = 0.5f;
    private const float BoxVelocitySnapThreshold = 0.05f;
    private const float WaypointArriveThreshold = 0.001f;

    [Header("チャージ設定")]
    [Tooltip("1秒あたりのチャージ量 (0.25 = 25%)")]
    [SerializeField] private float chargeRate = 0.25f;
    [Tooltip("1秒あたりの自動減少量 (0.25 = 25%)")]
    [SerializeField] private float decreaseRate = 0.25f;

    [Header("動く床の設定")]
    [SerializeField] private Transform movingPlatform;
    [Tooltip("床の移動モードを切り替え")]
    [SerializeField] private PlatformMoveMode moveMode = PlatformMoveMode.Linear;
    [Tooltip("1秒あたりの床の移動速度")]
    [SerializeField] private float moveSpeed = 3f;
    [Tooltip("床に乗った箱へ与える水平速度（慣性）の倍率")]
    [SerializeField] private float carryInertiaMultiplier = 1.0f;

    [Header("Linearモード用（スタート〜エンド）")]
    [SerializeField] private Vector3 startPosition;
    [SerializeField] private Vector3 endPosition;

    [Header("Snakeモード用（通過点リスト）")]
    [Tooltip("順番に通るローカル座標のリスト（要素0が開始位置になる想定）")]
    [SerializeField] private List<Vector3> waypoints = new List<Vector3>();

    [Header("共通の移動オプション（Linear / Snake 両対応）")]
    [Tooltip("終点まで到達したら最初に戻るか")]
    [SerializeField] private bool loopToStart = false;
    [Tooltip("チャージが0になったら逆順で戻るか（1回以上チャージされた後のみ有効）")]
    [SerializeField] private bool reverseWhenEmpty = false;

    [Header("メーター（UI）の設定")]
    [SerializeField] private Slider gaugeSlider;

    [Header("アニメーションの設定")]
    [SerializeField] private Animator boilerAnimator;
    [SerializeField] private string isWorkingParam = "IsWorking";

    private float currentCharge = 0f;
    private bool isFireNearby = false;
    private bool isHitByFire = false;
    private float fireHitTimer = 0f;
    private bool wasZeroBefore = true;
    private bool hasEverCharged = false;

    // Linearモード用：trueならendPositionへ、falseならstartPositionへ向かう
    private bool linearMovingForward = true;

    private int currentWaypointIndex = 0;

    private Vector3 previousPlatformWorldPos;
    private readonly HashSet<PushableBox> ridingBoxes = new HashSet<PushableBox>();

    /// <summary>
    /// PushableBox と同じ方式で算出した、床の現在の実効移動速度（ワールド単位/秒）
    /// </summary>
    public Vector2 CurrentPlatformVelocity { get; private set; }

    public Transform MovingPlatform => movingPlatform;
    public PlatformMoveMode MoveMode => moveMode;
    public Vector3 StartPosition { get => startPosition; set => startPosition = value; }
    public Vector3 EndPosition { get => endPosition; set => endPosition = value; }
    public List<Vector3> Waypoints => waypoints;
    public bool LoopToStart => loopToStart;

    private readonly Dictionary<PushableBox, Transform> originalParents = new Dictionary<PushableBox, Transform>();

    private void Start()
    {
        if (movingPlatform != null)
        {
            startPosition = movingPlatform.localPosition;
            linearMovingForward = true;

            if (waypoints.Count == 0)
            {
                waypoints.Add(movingPlatform.localPosition);
            }
            else if (moveMode == PlatformMoveMode.Snake)
            {
                movingPlatform.localPosition = waypoints[0];
                currentWaypointIndex = Mathf.Min(1, waypoints.Count - 1);
            }

            previousPlatformWorldPos = movingPlatform.position;
        }

        CurrentPlatformVelocity = Vector2.zero;

        if (boilerAnimator == null)
        {
            boilerAnimator = GetComponent<Animator>();
        }
    }

    private void Update()
    {
        if (isHitByFire)
        {
            fireHitTimer -= Time.deltaTime;
            if (fireHitTimer <= 0f)
            {
                isHitByFire = false;
            }
        }

        bool isActivating = (isFireNearby || isHitByFire);

        if (isActivating)
        {
            currentCharge += chargeRate * Time.deltaTime;
        }
        else
        {
            currentCharge -= decreaseRate * Time.deltaTime;
        }

        currentCharge = Mathf.Clamp01(currentCharge);

        if (currentCharge <= 0f && !wasZeroBefore)
        {
            OnChargeReachedZero();
        }
        else if (currentCharge > 0f && wasZeroBefore)
        {
            OnChargeStarted();
        }
        wasZeroBefore = (currentCharge <= 0f);

        bool hasCharge = currentCharge > 0f;

        UpdateGaugeUI();
        UpdateAnimatorState(hasCharge);
    }

    private void FixedUpdate()
    {
        if (movingPlatform == null)
        {
            CurrentPlatformVelocity = Vector2.zero;
            return;
        }

        bool hasCharge = currentCharge > 0f;
        UpdatePlatform(hasCharge);

        Vector3 currentPlatformWorldPos = movingPlatform.position;
        Vector3 deltaWorld = currentPlatformWorldPos - previousPlatformWorldPos;

        if (Time.fixedDeltaTime > 0f)
        {
            CurrentPlatformVelocity = (Vector2)(deltaWorld / Time.fixedDeltaTime);
        }
        else
        {
            CurrentPlatformVelocity = Vector2.zero;
        }

        previousPlatformWorldPos = currentPlatformWorldPos;

        CarryRidingBoxes(deltaWorld);
    }

    private void AttachBoxToPlatform(PushableBox box)
    {
        if (box == null || movingPlatform == null) return;
        if (box.transform.parent == movingPlatform) return;

        if (!originalParents.ContainsKey(box))
        {
            originalParents[box] = box.transform.parent;
        }

        box.transform.SetParent(movingPlatform, true);
    }

    private void DetachBoxFromPlatform(PushableBox box)
    {
        if (box == null) return;

        if (originalParents.TryGetValue(box, out Transform parent))
        {
            if (box.transform.parent == movingPlatform)
            {
                box.transform.SetParent(parent, true);
            }
            originalParents.Remove(box);
        }
        else if (box.transform.parent == movingPlatform)
        {
            box.transform.SetParent(null, true);
        }
    }

    private void CarryRidingBoxes(Vector3 deltaWorld)
    {
        if (ridingBoxes.Count == 0) return;

        List<PushableBox> toRemove = null;

        foreach (PushableBox box in ridingBoxes)
        {
            if (box == null)
            {
                toRemove ??= new List<PushableBox>();
                toRemove.Add(box);
                continue;
            }

            Rigidbody2D boxRb = box.GetComponent<Rigidbody2D>();
            if (boxRb == null || !boxRb.simulated) continue;

            if (box.CurrentStatus == StatusCondition.Wet && Mathf.Abs(deltaWorld.y) > 0.000001f)
            {
                box.AddBuoyantBaseY(deltaWorld.y);
            }

            // movingPlatform の子になっている間は親の移動に任せる
            // （もし子になっていない場合のフォールバックとして残すなら条件分岐にする）
            if (box.transform.parent != movingPlatform && deltaWorld.sqrMagnitude > 0.000001f)
            {
                boxRb.MovePosition(boxRb.position + (Vector2)deltaWorld);
            }
        }

        if (toRemove != null)
        {
            foreach (PushableBox box in toRemove)
            {
                DetachBoxFromPlatform(box);
                ridingBoxes.Remove(box);
            }
        }
    }

    public void NotifyBoxCollision(Collision2D collision)
    {
        TryAddRidingBoxFromTop(collision);
    }

    public void NotifyBoxExit(Collision2D collision)
    {
        PushableBox box = collision.collider.GetComponentInParent<PushableBox>();
        if (box != null)
        {
            DetachBoxFromPlatform(box);
            bool removed = ridingBoxes.Remove(box);
            Debug.Log($"[BoilerGimmick] 接触終了: box={box.name}, 削除={removed}, 残り={ridingBoxes.Count}");
        }
    }

    public void OnInteract(ElementType type)
    {
        if (type == ElementType.Fire)
        {
            isHitByFire = true;
            fireHitTimer = 0.5f;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        PlayerController player = other.GetComponent<PlayerController>();
        if (player != null && player.Element == ElementType.Fire)
        {
            isFireNearby = true;
        }
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        PlayerController player = other.GetComponent<PlayerController>();
        if (player != null)
        {
            isFireNearby = (player.Element == ElementType.Fire);
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        PlayerController player = other.GetComponent<PlayerController>();
        if (player != null && player.Element == ElementType.Fire)
        {
            isFireNearby = false;
        }
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        TryAddRidingBoxFromTop(collision);
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        TryAddRidingBoxFromTop(collision);
    }

    private void OnCollisionExit2D(Collision2D collision)
    {
        PushableBox box = collision.collider.GetComponentInParent<PushableBox>();
        if (box != null)
        {
            DetachBoxFromPlatform(box);
            ridingBoxes.Remove(box);
        }
    }

    private void TryAddRidingBoxFromTop(Collision2D collision)
    {
        PushableBox box = collision.collider.GetComponentInParent<PushableBox>();
        if (box == null) return;

        foreach (ContactPoint2D contact in collision.contacts)
        {
            if (contact.normal.y <= -MinTopSurfaceNormalY)
            {
                bool isNew = ridingBoxes.Add(box);
                AttachBoxToPlatform(box);
                if (isNew)
                {
                    Debug.Log($"[BoilerGimmick] 上面接触OK（親子付け）: box={box.name}, normal={contact.normal}, 合計={ridingBoxes.Count}");
                }
                return;
            }
            else
            {
                Debug.Log($"[BoilerGimmick] 上面以外で接触: box={box.name}, normal={contact.normal}");
            }
        }
    }

    private void UpdatePlatform(bool hasCharge)
    {
        if (movingPlatform == null) return;

        switch (moveMode)
        {
            case PlatformMoveMode.Linear:
                UpdateLinearPlatform(hasCharge);
                break;

            case PlatformMoveMode.Snake:
                UpdateSnakePlatform(hasCharge);
                break;
        }
    }

    private void UpdateLinearPlatform(bool hasCharge)
    {
        if (hasCharge)
        {
            Vector3 targetPos = linearMovingForward ? endPosition : startPosition;
            movingPlatform.localPosition = Vector3.MoveTowards(
                movingPlatform.localPosition,
                targetPos,
                moveSpeed * Time.fixedDeltaTime
            );

            if (Vector3.Distance(movingPlatform.localPosition, targetPos) < WaypointArriveThreshold)
            {
                if (loopToStart)
                {
                    linearMovingForward = !linearMovingForward;
                }
            }
        }
        else if (reverseWhenEmpty && hasEverCharged)
        {
            movingPlatform.localPosition = Vector3.MoveTowards(
                movingPlatform.localPosition,
                startPosition,
                moveSpeed * Time.fixedDeltaTime
            );

            if (Vector3.Distance(movingPlatform.localPosition, startPosition) < WaypointArriveThreshold)
            {
                linearMovingForward = true;
            }
        }
        // reverseWhenEmpty が false の場合はその場で停止し、再チャージ時に続きから再開する
    }

    private void UpdateSnakePlatform(bool hasCharge)
    {
        if (waypoints.Count == 0) return;

        if (hasCharge)
        {
            Vector3 targetPos = waypoints[currentWaypointIndex];
            movingPlatform.localPosition = Vector3.MoveTowards(
                movingPlatform.localPosition,
                targetPos,
                moveSpeed * Time.fixedDeltaTime
            );

            if (Vector3.Distance(movingPlatform.localPosition, targetPos) < WaypointArriveThreshold)
            {
                if (currentWaypointIndex < waypoints.Count - 1)
                {
                    currentWaypointIndex++;
                }
                else if (loopToStart)
                {
                    currentWaypointIndex = 0;
                }
            }
        }
        else if (reverseWhenEmpty && hasEverCharged)
        {
            if (waypoints.Count <= 1) return;

            Vector3 targetPos = waypoints[currentWaypointIndex];
            movingPlatform.localPosition = Vector3.MoveTowards(
                movingPlatform.localPosition,
                targetPos,
                moveSpeed * Time.fixedDeltaTime
            );

            if (Vector3.Distance(movingPlatform.localPosition, targetPos) < WaypointArriveThreshold && currentWaypointIndex > 0)
            {
                currentWaypointIndex--;
            }
        }
        // reverseWhenEmpty が false の場合はその場で停止し、再チャージ時に続きから再開する
    }

    private void UpdateGaugeUI()
    {
        if (gaugeSlider != null)
        {
            gaugeSlider.value = currentCharge;
        }
    }

    private void UpdateAnimatorState(bool isWorking)
    {
        if (boilerAnimator != null)
        {
            boilerAnimator.SetBool(isWorkingParam, isWorking);
        }
    }

    private void OnChargeReachedZero()
    {
        Debug.Log("メーターが0になりました！");
    }

    private void OnChargeStarted()
    {
        hasEverCharged = true;
        Debug.Log("チャージが開始されました！");
    }

    public Transform GetSpaceRoot()
    {
        if (movingPlatform == null) return transform;
        return movingPlatform.parent != null ? movingPlatform.parent : transform;
    }

    private void OnDrawGizmosSelected()
    {
        if (movingPlatform == null) return;

        Transform spaceRoot = GetSpaceRoot();
        const float sphereRadius = 0.22f;
        const float cubeSize = 0.14f;

        if (moveMode == PlatformMoveMode.Linear)
        {
            Vector3 localStart = Application.isPlaying ? startPosition : movingPlatform.localPosition;
            Vector3 worldStart = spaceRoot.TransformPoint(localStart);
            Vector3 worldEnd = spaceRoot.TransformPoint(endPosition);

            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(worldStart, worldEnd);

            DrawCoordinateMarker(worldStart, Color.green, sphereRadius, cubeSize);
            DrawCoordinateMarker(worldEnd, Color.yellow, sphereRadius, cubeSize);

#if UNITY_EDITOR
            Handles.color = Color.green;
            Handles.Label(worldStart + Vector3.up * 0.35f, $"Start ({localStart:F1})");

            Handles.color = Color.yellow;
            Handles.Label(worldEnd + Vector3.up * 0.35f, $"End ({endPosition:F1})");
#endif
        }
        else if (moveMode == PlatformMoveMode.Snake)
        {
            if (waypoints == null || waypoints.Count == 0) return;

            for (int i = 0; i < waypoints.Count; i++)
            {
                Vector3 localWp = waypoints[i];
                Vector3 currentWorld = spaceRoot.TransformPoint(localWp);

                Color markerColor;
                string labelText;

                if (i == 0)
                {
                    markerColor = Color.green;
                    labelText = $"WP 0 [Start] ({localWp:F1})";
                }
                else if (i == waypoints.Count - 1)
                {
                    markerColor = Color.yellow;
                    labelText = $"WP {i} [End] ({localWp:F1})";
                }
                else
                {
                    markerColor = Color.cyan;
                    labelText = $"WP {i} ({localWp:F1})";
                }

                DrawCoordinateMarker(currentWorld, markerColor, sphereRadius, cubeSize);

#if UNITY_EDITOR
                Handles.color = markerColor;
                Handles.Label(currentWorld + Vector3.up * 0.35f, labelText);
#endif

                if (i < waypoints.Count - 1)
                {
                    Vector3 nextWorld = spaceRoot.TransformPoint(waypoints[i + 1]);
                    Gizmos.color = Color.cyan;
                    Gizmos.DrawLine(currentWorld, nextWorld);
                }
            }

            if (loopToStart && waypoints.Count > 1)
            {
                Vector3 lastWorld = spaceRoot.TransformPoint(waypoints[waypoints.Count - 1]);
                Vector3 firstWorld = spaceRoot.TransformPoint(waypoints[0]);
                Gizmos.color = new Color(0f, 1f, 1f, 0.5f);
                Gizmos.DrawLine(lastWorld, firstWorld);
            }
        }
    }

    private void DrawCoordinateMarker(Vector3 worldPos, Color color, float sphereRadius, float cubeSize)
    {
        Gizmos.color = color;
        Gizmos.DrawWireSphere(worldPos, sphereRadius);
        Gizmos.DrawWireCube(worldPos, Vector3.one * cubeSize);
    }
}

#if UNITY_EDITOR
[CustomEditor(typeof(BoilerGimmick))]
public class BoilerGimmickEditor : Editor
{
    private void OnSceneGUI()
    {
        BoilerGimmick gimmick = (BoilerGimmick)target;
        if (gimmick == null || gimmick.MovingPlatform == null) return;

        Transform spaceRoot = gimmick.GetSpaceRoot();

        if (gimmick.MoveMode == BoilerGimmick.PlatformMoveMode.Linear)
        {
            Vector3 localStart = Application.isPlaying
                ? gimmick.StartPosition
                : gimmick.MovingPlatform.localPosition;

            Vector3 newLocalStart = DrawDraggableHandle(
                gimmick,
                spaceRoot.TransformPoint(localStart),
                spaceRoot,
                "Move Linear Start"
            );

            if (Vector3.Distance(localStart, newLocalStart) > 0.0001f)
            {
                gimmick.StartPosition = newLocalStart;
                if (!Application.isPlaying)
                {
                    Undo.RecordObject(gimmick.MovingPlatform, "Move Platform To Start");
                    gimmick.MovingPlatform.localPosition = newLocalStart;
                    EditorUtility.SetDirty(gimmick.MovingPlatform);
                }
            }

            Vector3 newLocalEnd = DrawDraggableHandle(
                gimmick,
                spaceRoot.TransformPoint(gimmick.EndPosition),
                spaceRoot,
                "Move Linear End"
            );

            if (Vector3.Distance(gimmick.EndPosition, newLocalEnd) > 0.0001f)
            {
                gimmick.EndPosition = newLocalEnd;
            }
        }
        else if (gimmick.MoveMode == BoilerGimmick.PlatformMoveMode.Snake)
        {
            List<Vector3> wps = gimmick.Waypoints;
            if (wps == null || wps.Count == 0) return;

            for (int i = 0; i < wps.Count; i++)
            {
                Vector3 currentLocal = wps[i];
                Vector3 newLocal = DrawDraggableHandle(
                    gimmick,
                    spaceRoot.TransformPoint(currentLocal),
                    spaceRoot,
                    $"Move Waypoint {i}"
                );

                if (Vector3.Distance(currentLocal, newLocal) > 0.0001f)
                {
                    wps[i] = newLocal;
                    if (i == 0 && !Application.isPlaying)
                    {
                        Undo.RecordObject(gimmick.MovingPlatform, "Move Platform To WP 0");
                        gimmick.MovingPlatform.localPosition = newLocal;
                        EditorUtility.SetDirty(gimmick.MovingPlatform);
                    }
                }
            }
        }
    }

    private Vector3 DrawDraggableHandle(BoilerGimmick gimmick, Vector3 worldPos, Transform spaceRoot, string undoLabel)
    {
        EditorGUI.BeginChangeCheck();
        Vector3 movedWorld = Handles.PositionHandle(worldPos, Quaternion.identity);

        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(gimmick, undoLabel);
            Vector3 movedLocal = spaceRoot.InverseTransformPoint(movedWorld);
            EditorUtility.SetDirty(gimmick);
            return movedLocal;
        }

        return spaceRoot.InverseTransformPoint(worldPos);
    }
}
#endif