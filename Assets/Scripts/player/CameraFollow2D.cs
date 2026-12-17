using System;
using System.Collections;
using UnityEngine;

public class CameraFollow2D : MonoBehaviour
{
    private Transform player1;
    private Rigidbody2D playerRb;
    private PlayerController playerController;

    [Header("カメラの追従速度 (数値が小さいほどキビキビ動く)")]
    [SerializeField] private float smoothTimeX = 0.2f;
    [SerializeField] private float smoothTimeY = 0.35f;

    [Header("横方向（X軸）の前方予測（Look-Ahead）")]
    [SerializeField] private float lookAheadFactorX = 2.0f;
    [SerializeField] private float lookAheadMoveSpeedX = 5.0f;

    [Header("縦方向（Y軸）の視界・オフセット調整")]
    [SerializeField] private float offsetY_Up = 2.0f;
    [SerializeField] private float offsetY_Down = -1.0f;
    [SerializeField] private float offsetChangeSpeed = 2.0f;

    [Header("落下（崖降り）の判定基準")]
    [SerializeField] private float fallThresholdY = 1.5f;

    [Header("ステージの境界線（限界値）")]
    [SerializeField] private float minX = -15.0f;
    [SerializeField] private float maxX = 50.0f;
    [SerializeField] private float minY = 0.0f;
    [SerializeField] private float maxY = 100.0f;

    // 内部計算用変数
    private Vector3 currentVelocity;
    private float currentOffsetY;
    private float currentLookAheadX;
    private float lastFollowedY;
    private Vector3 debugFinalTarget;

    // 一時フォーカス・ゾーンフォーカス・シェイク制御用
    private bool isTemporaryFocusActive = false;
    private Vector3 temporaryFocusTarget;
    private float temporaryFocusSmoothTime = 0.35f;
    private Coroutine temporaryFocusCoroutine;

    private bool isZoneFocusActive = false;
    private Transform zoneFocusTarget;
    private Vector3 zoneFixedPosition;
    private bool useZoneTargetTransform = false;

    private Vector2 currentShakeOffset = Vector2.zero;
    private Coroutine shakeCoroutine;

    void FixedUpdate()
    {
        if (player1 == null && !isTemporaryFocusActive && !isZoneFocusActive) return;

        Vector3 desiredBasePos;

        if (isTemporaryFocusActive)
        {
            // 一時フォーカス中は指定座標を目標にする
            desiredBasePos = new Vector3(
                Mathf.Clamp(temporaryFocusTarget.x, minX, maxX),
                Mathf.Clamp(temporaryFocusTarget.y, minY, maxY),
                transform.position.z
            );

            debugFinalTarget = desiredBasePos;
            debugFinalTarget.z = 0f;

            float focusX = Mathf.SmoothDamp(transform.position.x, desiredBasePos.x, ref currentVelocity.x, temporaryFocusSmoothTime, Mathf.Infinity, Time.fixedDeltaTime);
            float focusY = Mathf.SmoothDamp(transform.position.y, desiredBasePos.y, ref currentVelocity.y, temporaryFocusSmoothTime, Mathf.Infinity, Time.fixedDeltaTime);
            desiredBasePos = new Vector3(focusX, focusY, transform.position.z);
        }
        else if (isZoneFocusActive)
        {
            // 通過トリガーによる固定/追従フォーカス中
            Vector3 focusPoint = useZoneTargetTransform && zoneFocusTarget != null
                ? zoneFocusTarget.position
                : zoneFixedPosition;

            desiredBasePos = new Vector3(
                Mathf.Clamp(focusPoint.x, minX, maxX),
                Mathf.Clamp(focusPoint.y, minY, maxY),
                transform.position.z
            );

            debugFinalTarget = desiredBasePos;
            debugFinalTarget.z = 0f;

            float focusX = Mathf.SmoothDamp(transform.position.x, desiredBasePos.x, ref currentVelocity.x, temporaryFocusSmoothTime, Mathf.Infinity, Time.fixedDeltaTime);
            float focusY = Mathf.SmoothDamp(transform.position.y, desiredBasePos.y, ref currentVelocity.y, temporaryFocusSmoothTime, Mathf.Infinity, Time.fixedDeltaTime);
            desiredBasePos = new Vector3(focusX, focusY, transform.position.z);
        }
        else
        {
            // 通常のプレイヤー追従計算
            float targetX = player1.position.x;

            float velX = (playerRb != null) ? playerRb.velocity.x : 0f;
            float velY = (playerRb != null) ? playerRb.velocity.y : 0f;

            float targetLeadX = currentLookAheadX;
            if (velX > 0.1f)
            {
                targetLeadX = lookAheadFactorX;
            }
            else if (velX < -0.1f)
            {
                targetLeadX = -lookAheadFactorX;
            }
            currentLookAheadX = Mathf.MoveTowards(currentLookAheadX, targetLeadX, lookAheadMoveSpeedX * Time.fixedDeltaTime);

            float targetOffsetY_Goal = offsetY_Up;
            bool isTrulyFallingDown = (velY < -0.05f) && (player1.position.y < lastFollowedY - fallThresholdY);

            if (playerController != null && playerController.isGrounded)
            {
                lastFollowedY = player1.position.y;
                targetOffsetY_Goal = offsetY_Up;
            }
            else if (isTrulyFallingDown)
            {
                lastFollowedY = player1.position.y;
                targetOffsetY_Goal = offsetY_Down;
            }
            else
            {
                targetOffsetY_Goal = offsetY_Up;
            }

            currentOffsetY = Mathf.Lerp(currentOffsetY, targetOffsetY_Goal, offsetChangeSpeed * Time.fixedDeltaTime);
            float targetY = lastFollowedY + currentOffsetY;

            Vector3 finalCameraTarget = new Vector3(targetX + currentLookAheadX, targetY, transform.position.z);
            finalCameraTarget.x = Mathf.Clamp(finalCameraTarget.x, minX, maxX);
            finalCameraTarget.y = Mathf.Clamp(finalCameraTarget.y, minY, maxY);

            debugFinalTarget = finalCameraTarget;
            debugFinalTarget.z = 0f;

            float posX = Mathf.SmoothDamp(transform.position.x, finalCameraTarget.x, ref currentVelocity.x, smoothTimeX, Mathf.Infinity, Time.fixedDeltaTime);
            float posY = Mathf.SmoothDamp(transform.position.y, finalCameraTarget.y, ref currentVelocity.y, smoothTimeY, Mathf.Infinity, Time.fixedDeltaTime);

            desiredBasePos = new Vector3(posX, posY, transform.position.z);
        }

        // シェイクオフセットを最終座標に反映
        transform.position = desiredBasePos + new Vector3(currentShakeOffset.x, currentShakeOffset.y, 0f);
    }

    /// <summary>
    /// 指定Transformへカメラを切り替える（プレイヤーに戻るまで維持）
    /// </summary>
    public void EnterZoneFocus(Transform targetTransform, float moveSmoothTime = 0.35f)
    {
        if (targetTransform == null) return;

        if (temporaryFocusCoroutine != null)
        {
            StopCoroutine(temporaryFocusCoroutine);
            temporaryFocusCoroutine = null;
            isTemporaryFocusActive = false;
        }

        zoneFocusTarget = targetTransform;
        useZoneTargetTransform = true;
        temporaryFocusSmoothTime = Mathf.Max(0.05f, moveSmoothTime);
        isZoneFocusActive = true;
        currentVelocity = Vector3.zero;
    }

    /// <summary>
    /// 指定座標へカメラを切り替える（プレイヤーに戻るまで維持）
    /// </summary>
    public void EnterZoneFocus(Vector2 worldPosition, float moveSmoothTime = 0.35f)
    {
        if (temporaryFocusCoroutine != null)
        {
            StopCoroutine(temporaryFocusCoroutine);
            temporaryFocusCoroutine = null;
            isTemporaryFocusActive = false;
        }

        zoneFixedPosition = new Vector3(worldPosition.x, worldPosition.y, transform.position.z);
        useZoneTargetTransform = false;
        temporaryFocusSmoothTime = Mathf.Max(0.05f, moveSmoothTime);
        isZoneFocusActive = true;
        currentVelocity = Vector3.zero;
    }

    /// <summary>
    /// プレイヤー追従へ戻す
    /// </summary>
    public void ExitZoneFocus(float moveSmoothTime = 0.35f)
    {
        if (!isZoneFocusActive) return;

        isZoneFocusActive = false;
        zoneFocusTarget = null;
        temporaryFocusSmoothTime = Mathf.Max(0.05f, moveSmoothTime);

        if (player1 != null)
        {
            lastFollowedY = player1.position.y;
            currentOffsetY = offsetY_Up;
        }
        currentVelocity = Vector3.zero;
    }

    /// <summary>
    /// 一時的に指定座標へカメラを向け、holdDuration秒後にプレイヤー追従へ戻し、完了時にonCompleteを呼ぶ
    /// </summary>
    public void FocusTemporary(Vector2 worldPosition, float holdDuration, float moveSmoothTime = 0.35f, Action onComplete = null)
    {
        if (temporaryFocusCoroutine != null)
        {
            StopCoroutine(temporaryFocusCoroutine);
        }

        temporaryFocusCoroutine = StartCoroutine(TemporaryFocusRoutine(worldPosition, holdDuration, moveSmoothTime, onComplete));
    }

    private IEnumerator TemporaryFocusRoutine(Vector2 worldPosition, float holdDuration, float moveSmoothTime, Action onComplete)
    {
        isTemporaryFocusActive = true;
        temporaryFocusTarget = new Vector3(worldPosition.x, worldPosition.y, transform.position.z);
        temporaryFocusSmoothTime = Mathf.Max(0.05f, moveSmoothTime);
        currentVelocity = Vector3.zero;

        if (holdDuration > 0f)
        {
            yield return new WaitForSeconds(holdDuration);
        }

        // 追従再開時にY基準と速度をリセットして急な跳ねを防ぐ
        if (player1 != null)
        {
            lastFollowedY = player1.position.y;
            currentOffsetY = offsetY_Up;
        }
        currentVelocity = Vector3.zero;
        isTemporaryFocusActive = false;
        temporaryFocusCoroutine = null;

        onComplete?.Invoke();
    }

    /// <summary>
    /// カメラを一時的に揺らす
    /// </summary>
    public void Shake(float duration, float magnitude)
    {
        if (duration <= 0f || magnitude <= 0f) return;

        if (shakeCoroutine != null)
        {
            StopCoroutine(shakeCoroutine);
        }

        shakeCoroutine = StartCoroutine(ShakeRoutine(duration, magnitude));
    }

    private IEnumerator ShakeRoutine(float duration, float magnitude)
    {
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            currentShakeOffset = UnityEngine.Random.insideUnitCircle * magnitude;
            yield return null;
        }

        currentShakeOffset = Vector2.zero;
        shakeCoroutine = null;
    }

    public void AssignPlayer(int assignedCameraIndex, Transform playerTransform)
    {
        if (playerTransform == null) return;

        if (assignedCameraIndex == 0)
        {
            player1 = playerTransform;
            playerRb = player1.GetComponent<Rigidbody2D>();
            playerController = player1.GetComponent<PlayerController>();

            lastFollowedY = player1.position.y;
            currentOffsetY = offsetY_Up;
            float startX = Mathf.Clamp(player1.position.x, minX, maxX);
            float startY = Mathf.Clamp(player1.position.y + offsetY_Up, minY, maxY);
            transform.position = new Vector3(startX, startY, transform.position.z);

            Debug.Log("[CameraFollow2D] 【自分】をカメラの追従ターゲットに設定しました！");
        }
        else if (assignedCameraIndex == 1)
        {
            Debug.Log("[CameraFollow2D] 相手プレイヤーの登録を受け取りましたが、追従はせず無視します。");
        }
    }

    void OnDrawGizmos()
    {
        Gizmos.color = Color.red;
        Vector3 minPoint = new Vector3(minX, minY, 0);
        Vector3 maxPoint = new Vector3(maxX, maxY, 0);

        Vector3 clampCenter = (minPoint + maxPoint) / 2f;
        Vector3 clampSize = new Vector3(Mathf.Abs(maxX - minX), Mathf.Abs(maxY - minY), 0.1f);

        if (clampSize.x < 0.2f) clampSize.x = 0.2f;
        if (clampSize.y < 0.2f) clampSize.y = 0.2f;

        Gizmos.DrawWireCube(clampCenter, clampSize);

        if (Application.isPlaying && player1 != null)
        {
            Gizmos.color = Color.blue;
            Gizmos.DrawSphere(debugFinalTarget, 0.4f);

            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(player1.position, debugFinalTarget);
        }
    }
}