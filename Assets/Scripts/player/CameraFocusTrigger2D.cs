using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class CameraFocusTrigger2D : MonoBehaviour
{
    public enum TriggerAction
    {
        None,
        SwitchToTarget, // ターゲットオブジェクトへ移動
        ReturnToPlayer  // プレイヤーへ戻す
    }

    [Header("右向き（+X）に通過した時の動作")]
    [SerializeField] private TriggerAction rightPassAction = TriggerAction.SwitchToTarget;

    [Header("左向き（-X）に通過した時の動作")]
    [SerializeField] private TriggerAction leftPassAction = TriggerAction.ReturnToPlayer;

    [Header("移動先オブジェクト（SwitchToTarget時に使用）")]
    [SerializeField] private Transform focusTargetObject;

    [Header("カメラ補間時間")]
    [SerializeField] private float moveSmoothTime = 0.35f;

    [Header("プレイヤー判定用タグ（空ならPlayerControllerで判定）")]
    [SerializeField] private string playerTag = "Player";

    private CameraFollow2D camFollow;

    private void Awake()
    {
        camFollow = FindObjectOfType<CameraFollow2D>();

        Collider2D col = GetComponent<Collider2D>();
        if (!col.isTrigger)
        {
            col.isTrigger = true;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!IsPlayer(other)) return;

        if (camFollow == null)
        {
            camFollow = FindObjectOfType<CameraFollow2D>();
            if (camFollow == null) return;
        }

        float dirX = GetHorizontalDirection(other);
        if (Mathf.Approximately(dirX, 0f)) return;

        TriggerAction actionToRun = dirX > 0f ? rightPassAction : leftPassAction;
        ExecuteAction(actionToRun);
    }

    private float GetHorizontalDirection(Collider2D playerCol)
    {
        // 1. Rigidbody2DのX速度で判定
        Rigidbody2D rb = playerCol.attachedRigidbody;
        if (rb != null && Mathf.Abs(rb.velocity.x) > 0.05f)
        {
            return Mathf.Sign(rb.velocity.x);
        }

        // 2. 速度がほぼ0の場合は、トリガー中心から見たX位置で判定
        float deltaX = playerCol.transform.position.x - transform.position.x;
        if (Mathf.Abs(deltaX) > 0.01f)
        {
            return -Mathf.Sign(deltaX);
        }

        return 0f;
    }

    private void ExecuteAction(TriggerAction action)
    {
        switch (action)
        {
            case TriggerAction.SwitchToTarget:
                if (focusTargetObject != null)
                {
                    camFollow.EnterZoneFocus(focusTargetObject, moveSmoothTime);
                }
                else
                {
                    Debug.LogWarning($"[CameraFocusTrigger2D] {name} の focusTargetObject が未設定です。", this);
                }
                break;

            case TriggerAction.ReturnToPlayer:
                camFollow.ExitZoneFocus(moveSmoothTime);
                break;

            case TriggerAction.None:
            default:
                break;
        }
    }

    private bool IsPlayer(Collider2D other)
    {
        if (!string.IsNullOrEmpty(playerTag) && other.CompareTag(playerTag))
        {
            return true;
        }
        return other.GetComponent<PlayerController>() != null;
    }
}