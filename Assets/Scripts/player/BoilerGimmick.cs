using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class BoilerGimmick : MonoBehaviour, IInteractable
{
    public enum PlatformMoveMode
    {
        Linear, // スタート〜エンドの直線移動
        Snake   // 複数ウェイポイントをたどるスネーク移動
    }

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

    [Header("Linearモード用（スタート〜エンド）")]
    [SerializeField] private Vector3 startPosition;
    [SerializeField] private Vector3 endPosition;

    [Header("Snakeモード用（通過点リスト）")]
    [Tooltip("順番に通るローカル座標のリスト（要素0が開始位置になる想定）")]
    [SerializeField] private List<Vector3> waypoints = new List<Vector3>();
    [Tooltip("終点まで到達したら最初に戻るか")]
    [SerializeField] private bool loopToStart = false;
    [Tooltip("チャージが0になったら逆順で戻るか")]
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

    private int currentWaypointIndex = 0;

    private void Start()
    {
        if (movingPlatform != null)
        {
            startPosition = movingPlatform.localPosition;

            if (waypoints.Count == 0)
            {
                waypoints.Add(movingPlatform.localPosition);
            }
            else if (moveMode == PlatformMoveMode.Snake)
            {
                movingPlatform.localPosition = waypoints[0];
                currentWaypointIndex = Mathf.Min(1, waypoints.Count - 1);
            }
        }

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

        UpdatePlatform(hasCharge);
        UpdateGaugeUI();
        UpdateAnimatorState(hasCharge);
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
        Vector3 targetPosition = hasCharge ? endPosition : startPosition;
        movingPlatform.localPosition = Vector3.MoveTowards(
            movingPlatform.localPosition,
            targetPosition,
            moveSpeed * Time.deltaTime
        );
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
                moveSpeed * Time.deltaTime
            );

            if (Vector3.Distance(movingPlatform.localPosition, targetPos) < 0.001f)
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
        else if (reverseWhenEmpty)
        {
            Vector3 targetPos = waypoints[currentWaypointIndex];
            movingPlatform.localPosition = Vector3.MoveTowards(
                movingPlatform.localPosition,
                targetPos,
                moveSpeed * Time.deltaTime
            );

            if (Vector3.Distance(movingPlatform.localPosition, targetPos) < 0.001f && currentWaypointIndex > 0)
            {
                currentWaypointIndex--;
            }
        }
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
        Debug.Log("チャージが開始されました！");
    }

    private void OnDrawGizmosSelected()
    {
        if (movingPlatform == null) return;

        // movingPlatform の localPosition と同じ基準座標系（親がいなければ自身の Transform）
        Transform spaceRoot = movingPlatform.parent != null ? movingPlatform.parent : transform;
        const float pointRadius = 0.2f;

        if (moveMode == PlatformMoveMode.Linear)
        {
            // 再生前かつ startPosition が未初期化なら、現在の床位置を始点として扱う
            Vector3 localStart = Application.isPlaying ? startPosition : movingPlatform.localPosition;
            Vector3 worldStart = spaceRoot.TransformPoint(localStart);
            Vector3 worldEnd = spaceRoot.TransformPoint(endPosition);

            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(worldStart, worldEnd);

            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(worldStart, pointRadius);

            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(worldEnd, pointRadius);
        }
        else if (moveMode == PlatformMoveMode.Snake)
        {
            if (waypoints == null || waypoints.Count == 0) return;

            for (int i = 0; i < waypoints.Count; i++)
            {
                Vector3 currentWorld = spaceRoot.TransformPoint(waypoints[i]);

                // 開始点は緑、終点は黄、中間点はシアンで識別しやすくする
                if (i == 0)
                {
                    Gizmos.color = Color.green;
                }
                else if (i == waypoints.Count - 1)
                {
                    Gizmos.color = Color.yellow;
                }
                else
                {
                    Gizmos.color = Color.cyan;
                }
                Gizmos.DrawWireSphere(currentWorld, pointRadius);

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
}