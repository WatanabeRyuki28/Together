using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(AudioSource))]
public class PushableBox : MonoBehaviour
{
    private const float MinMoveSpeedThreshold = 0.2f;
    private const float FloatMoveSpeed = 5.0f;
    private const float MinTopSurfaceNormalY = 0.5f;

    [Header("状態の設定")]
    [SerializeField] private StatusCondition currentStatus = StatusCondition.Normal;
    public StatusCondition CurrentStatus => currentStatus;

    [Header("水面ぷかぷか設定")]
    [Tooltip("ぷかぷか揺れる上下の幅（高さ）")]
    [SerializeField] private float floatAmplitude = 0.1f;
    [Tooltip("ぷかぷか揺れる速さ（周期）")]
    [SerializeField] private float floatFrequency = 3.0f;

    [Header("動く床との連携・慣性設定")]
    [Tooltip("床から離れたときに水平慣性を残す倍率 (1.0 = そのまま維持)")]
    [SerializeField] private float exitInertiaMultiplier = 1.0f;

    [Header("リスポーン設定")]
    [SerializeField] private Vector3 respawnPosition;
    [SerializeField] private float respawnDelay = 1.5f;

    [Header("効果音設定")]
    [SerializeField] private AudioClip pushSound;

    [Header("エフェクト設定")]
    [SerializeField] private GameObject fireEffect;

    private Rigidbody2D rb;
    private AudioSource audioSource;
    private float defaultGravityScale;
    private float buoyantBaseY;
    private Vector2 previousPosition;
    private BoilerGimmick standingPlatform;

    public Vector2 CurrentVelocity { get; private set; }

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        audioSource = GetComponent<AudioSource>();

        audioSource.playOnAwake = false;
        audioSource.loop = true;

        defaultGravityScale = rb.gravityScale;
    }

    private void Start()
    {
        respawnPosition = transform.position;
        previousPosition = rb.position;
        CurrentVelocity = Vector2.zero;
    }

    private void Update()
    {
        HandlePushSound();

        //// デバッグ用（Lキーで強制燃焼）
        //if (Input.GetKey(KeyCode.L) && currentStatus != StatusCondition.Burning)
        //{
        //    SetStatus(StatusCondition.Burning);
        //}
    }

    private void FixedUpdate()
    {
        if (!rb.simulated)
        {
            CurrentVelocity = Vector2.zero;
            previousPosition = rb.position;
            return;
        }

        // 水に濡れている（Wet）状態のときは物理更新に合わせてぷかぷかさせる
    
        if (currentStatus == StatusCondition.Wet)
        {
            ApplyFloatingMotion();
        }

        Vector2 currentPosition = rb.position;
        if (Time.fixedDeltaTime > 0f)
        {
            CurrentVelocity = (currentPosition - previousPosition) / Time.fixedDeltaTime;
        }
        else
        {
            CurrentVelocity = Vector2.zero;
        }

        previousPosition = currentPosition;
    }



    private void HandlePushSound()
    {
        if (pushSound == null) return;

        // 動く床に乗っている場合は床の横速度を引いた「相対的な滑り・押し速度」で判定する
        float platformVx = standingPlatform != null ? standingPlatform.CurrentPlatformVelocity.x : 0f;
        float relativeHorizontalSpeed = Mathf.Abs(rb.velocity.x - platformVx);

        if (relativeHorizontalSpeed > MinMoveSpeedThreshold)
        {
            if (!audioSource.isPlaying)
            {
                audioSource.clip = pushSound;
                audioSource.Play();
            }
        }
        else
        {
            if (audioSource.isPlaying && audioSource.clip == pushSound)
            {
                audioSource.Stop();
            }
        }
    }

    public void SetStatus(StatusCondition newStatus)
    {
        // すでに同じ状態なら処理しない（ただしWetに入る瞬間は高さを再取得するため通す）
        if (currentStatus == newStatus && newStatus != StatusCondition.Wet) return;

        if (newStatus == StatusCondition.Wet)
        {
            buoyantBaseY = transform.position.y;
        }

        currentStatus = newStatus;

        switch (currentStatus)
        {
            case StatusCondition.Normal:
                rb.gravityScale = defaultGravityScale;
                break;

            case StatusCondition.Burning:
                BurnBox();
                break;

            case StatusCondition.Wet:
                ApplyBuoyancy();
                break;
        }
    }

    private void BurnBox()
    {
        if (fireEffect != null)
        {
            Instantiate(fireEffect, transform.position, fireEffect.transform.rotation);
        }
        Debug.Log("箱がマグマで燃え上がりました。");

        rb.velocity = Vector2.zero;
        rb.simulated = false;
        standingPlatform = null;
        CurrentVelocity = Vector2.zero;
        previousPosition = rb.position;

        Invoke(nameof(RespawnBox), respawnDelay);
    }

    private void RespawnBox()
    {
        CancelInvoke(nameof(RespawnBox));

        transform.position = respawnPosition;
        currentStatus = StatusCondition.Normal;
        rb.gravityScale = defaultGravityScale;
        rb.simulated = true;
        rb.velocity = Vector2.zero;
        standingPlatform = null;

        previousPosition = rb.position;
        CurrentVelocity = Vector2.zero;

        Debug.Log("箱がリスポーンしました。");
    }

    private void ApplyBuoyancy()
    {
        Debug.Log("箱が水に濡れ、水面で浮いています。");
        rb.gravityScale = 0f;
        rb.velocity = new Vector2(rb.velocity.x, 0f);
        buoyantBaseY = transform.position.y;
    }

    private void ApplyFloatingMotion()
    {
        float targetY = buoyantBaseY + Mathf.Sin(Time.time * floatFrequency) * floatAmplitude;
        float newY = Mathf.MoveTowards(transform.position.y, targetY, Time.fixedDeltaTime * FloatMoveSpeed);
        rb.MovePosition(new Vector2(transform.position.x, newY));
        rb.velocity = new Vector2(rb.velocity.x, 0f);
    }

    /// <summary>
    /// 水ブロックが上昇した際、浮遊の基準Y座標も一緒に持ち上げる（上昇ギミック連動用）
    /// </summary>
    public void AddBuoyantBaseY(float amount)
    {
        buoyantBaseY += amount;
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        TryUpdateStandingPlatform(collision);
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        TryUpdateStandingPlatform(collision);
    }

    private void OnCollisionExit2D(Collision2D collision)
    {
        BoilerGimmick gimmick = collision.gameObject.GetComponentInParent<BoilerGimmick>();
        if (gimmick != null && gimmick == standingPlatform)
        {
            // 床から離れたときに慣性を調整して残す
            rb.velocity = new Vector2(rb.velocity.x * exitInertiaMultiplier, rb.velocity.y);
            standingPlatform = null;
        }
    }

    private void TryUpdateStandingPlatform(Collision2D collision)
    {
        BoilerGimmick gimmick = collision.gameObject.GetComponentInParent<BoilerGimmick>();
        if (gimmick == null || gimmick.MovingPlatform == null) return;
        if (collision.transform != gimmick.MovingPlatform && !collision.transform.IsChildOf(gimmick.MovingPlatform)) return;

        foreach (ContactPoint2D contact in collision.contacts)
        {
            if (contact.normal.y >= MinTopSurfaceNormalY)
            {
                standingPlatform = gimmick;
                return;
            }
        }
    }

    // 水エリアのトリガーから完全に出たとき
    private void OnTriggerExit2D(Collider2D collision)
    {
        ElementHazardArea hazard = collision.GetComponent<ElementHazardArea>();
        if (hazard != null)
        {
            if (currentStatus == StatusCondition.Wet)
            {
                SetStatus(StatusCondition.Normal);
                Debug.Log("水エリアから出たため、Normal状態に戻りました。");
            }
        }
    }
}