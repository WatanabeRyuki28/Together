using UnityEngine;
using UnityEngine.EventSystems;
using System.Threading.Tasks;
using NativeWebSocket;
using UnityEngine.UI;
using System.Collections;

// 状態の定義（燃えている、濡れている、通常）
public enum StatusCondition
{
    Normal,
    Burning, // 炎で燃えている
    Wet      // 水で濡れている
}

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(AudioSource))]
public class PlayerController : MonoBehaviour
{
    // --- 定数定義（マジックナンバー排除） ---
    private const float MinMoveInputThreshold = 0.01f;
    private const float MinFlipInputThreshold = 0.1f;
    private const float StickDeadZone = 0.2f;
    private const float MinGroundAngleY = 0.5f;
    private const float BoxCheckDistance = 1.0f;
    private const float PositionSyncThreshold = 0.01f;
    private const float RemoteSpeedThreshold = 0.2f;
    private const float RemoteLerpFactor = 0.05f;
    private const float FrictionSlipperyThreshold = 0.01f;

    [Header("操作方法の設定 (チェックONで有効)")]
    [SerializeField] private bool useKeyboard = true;
    [SerializeField] private bool useGamepad = false;

    [Header("プレイヤー番号の設定")]
    [Tooltip("1Pなら1、2Pなら2を設定してください")]
    public int playerNumber = 1;

    [Header("キャラクターの属性")]
    [SerializeField] private ElementType element;
    public ElementType Element => element;

    [Header("ステータス設定（HP・死亡）")]
    [SerializeField] private int maxHp = 1;
    private int currentHp;
    public bool isDead = false;
    public bool IsDead => isDead;

    [Header("現在の状態異常")]
    [SerializeField] private StatusCondition currentStatus = StatusCondition.Normal;
    public StatusCondition CurrentStatus => currentStatus;

    [Header("移動・ジャンプ設定")]
    [SerializeField] private float moveSpeed = 5.0f;
    [SerializeField] private float pushSpeedMultiplier = 0.5f;
    [SerializeField] private float jumpForce = 6.5f;

    [Header("射撃（クールタイム）設定")]
    [SerializeField] private float fireRate = 0.3f;
    private float nextFireTime = 0f;

    [Header("効果音（SE）設定")]
    [SerializeField] private AudioClip jumpSound;
    [SerializeField] private AudioClip shootSound;
    [SerializeField] private AudioClip walkSound;

    private KeyCode leftKey = KeyCode.A;
    private KeyCode rightKey = KeyCode.D;
    private KeyCode jumpKey = KeyCode.Space;
    private KeyCode fireKey = KeyCode.Return;

    [Header("各種参照設定")]
    [SerializeField] private GameObject projectilePrefab;
    [SerializeField] private Transform firePoint;
    [SerializeField] private LayerMask groundLayer;
    [SerializeField] private LayerMask pushableLayer;

    public bool CanMove { get; set; } = true;


    [Header("同期送信の設定")]
    [Tooltip("送信間隔（秒）。例: 0.05f = 約20回/秒、0.033f = 約30回/秒")]
    [SerializeField] private float sendInterval = 0.05f;

    [Tooltip("前回送信時からこの距離以上動いたら送る")]
    [SerializeField] private float moveSendThreshold = 0.03f;

    private float lastSendTime = 0f;

    private bool prevRemoteGrounded = true;

    /// <summary>
    /// カメラ演出中など、一時的にプレイヤー操作を停止・再開する
    /// </summary>
    public void SetCameraFocusLock(bool isLocked)
    {
        if (!IsLocalPlayer) return;

        if (isLocked)
        {
            if (isDead) return;

            CanMove = false;

            if (rb != null)
            {
                float platformVx = (standingBox != null) ? standingBox.CurrentVelocity.x : 0f;
                rb.velocity = new Vector2(platformVx, rb.velocity.y);
            }

            if (audioSource != null && audioSource.isPlaying && audioSource.clip == walkSound)
            {
                audioSource.Stop();
            }
        }
        else
        {
            if (!isDead)
            {
                CanMove = true;
            }
        }
    }

    private Rigidbody2D rb;
    private Animator anim;
    private SpriteRenderer spriteRenderer;
    private AudioSource audioSource;

    public bool isGrounded { get; set; }
    private bool isOnSlipperyFloor;
    private bool isPushing;
    private PushableBox standingBox;

    public bool IsLocalPlayer { get; set; } = true;
    private NetworkManager networkManager;

    private Vector2 lastPosition;
    public Vector3 TargetPosition { get; set; }

    [SerializeField] private int projectilePrefabIndex;
    private CommunicationUI controls;

    private StageMenuManager stageMenuManager;
    private VideoAreaTrigger videoExplanation;

    private bool remoteIsDead = false;

    [SerializeField] int Char = 1;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        audioSource = GetComponent<AudioSource>();
        stageMenuManager = FindFirstObjectByType<StageMenuManager>();
        videoExplanation = FindFirstObjectByType<VideoAreaTrigger>();

        if (audioSource != null)
        {
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
        }

        controls = new CommunicationUI();
    }

    private void OnEnable()
    {
        if (IsLocalPlayer && controls != null)
        {
            controls.Player.Enable();
        }

        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnSpawnProjectile += HandleRemoteSpawnProjectile;
        }
    }

    private void OnDisable()
    {
        if (controls != null)
        {
            controls.Player.Disable();
        }

        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnSpawnProjectile -= HandleRemoteSpawnProjectile;
        }
    }

    private void HandleRemoteSpawnProjectile(NetMessage msg)
    {
        // 自分が撃った弾の通知は無視し、相手プレイヤーの弾のときだけ音を鳴らす
        if (IsLocalPlayer) return;
        if (NetworkManager.Instance != null && !string.IsNullOrEmpty(msg.name_id) && msg.name_id == NetworkManager.Instance.myPlayerId)
        {
            return;
        }

        // 複数プレイヤーがいる場合は char_index などで自分のキャラ宛てか確認する
        PlayRemoteShootSound();
    }

    

    void Start()
    {
        currentHp = maxHp; // HPの初期化

        if (NetworkManager.Instance != null)
        {
            networkManager = NetworkManager.Instance;
        }
        else
        {
            Debug.LogWarning("[警告] NetworkManager が見つかりません。");
        }

        lastPosition = transform.position;

        CameraFollow2D cameraFollow = FindFirstObjectByType<CameraFollow2D>();

        if (spriteRenderer != null)
        {
            spriteRenderer.sortingOrder = IsLocalPlayer ? 51 : 50;
        }
        if (cameraFollow != null)
        {
            int cameraIndex = IsLocalPlayer ? 0 : 1;
            cameraFollow.AssignPlayer(cameraIndex, this.transform);
        }
    }

    void Update()
    {
        if (isDead)
        {
            if (IsLocalPlayer && networkManager != null && (Time.time - lastSendTime) >= sendInterval)
            {
                SendPlayerData(transform.position, isGrounded);
                lastSendTime = Time.time;
            }
            return;
        }

        if (!IsLocalPlayer)
        {
            if (rb != null) rb.velocity = Vector2.zero;

            Vector3 previousPosition = transform.position;
            bool wasGrounded = isGrounded;

            float distanceToTarget = Vector2.Distance(transform.position, TargetPosition);
            if (distanceToTarget > 2.0f)
            {
                transform.position = TargetPosition;
            }
            else
            {
                transform.position = Vector3.Lerp(transform.position, TargetPosition, 15f * Time.deltaTime);
            }

            Vector2 simulatedVelocity = Time.deltaTime > 0f
                ? (Vector2)((transform.position - previousPosition) / Time.deltaTime)
                : Vector2.zero;

            if (wasGrounded && !isGrounded && simulatedVelocity.y > 0.5f)
            {
                PlayRemoteJumpSound();
            }

            UpdateAnimationParametersForRemote(simulatedVelocity, this.isGrounded, remoteIsDead);
            UpdateRemoteWalkSound(simulatedVelocity);
            return;
        }

        if (StageMenuManager.Instance != null && (StageMenuManager.Instance.isIntroPlaying || StageMenuManager.Instance.isMenuOpen))
        {
            Vector2 currentVel = rb != null ? rb.velocity : Vector2.zero;
            if (rb != null)
            {
                float platformVx = standingBox != null ? standingBox.CurrentVelocity.x : 0f;
                rb.velocity = new Vector2(platformVx, rb.velocity.y);
            }
            UpdateAnimationParameters(new Vector2(0f, currentVel.y));

            if (audioSource != null && audioSource.isPlaying && audioSource.clip == walkSound)
            {
                audioSource.Stop();
            }
            return;
        }

        if (CanMove)
        {
            Move();

            bool keyboardJump = useKeyboard && Input.GetKeyDown(jumpKey);
            bool gamepadJump = useGamepad && controls != null && controls.Player.Jump.triggered;

            if ((keyboardJump || gamepadJump) && isGrounded)
            {
                Jump();
            }

            bool keyboardFire = useKeyboard && Input.GetKeyDown(fireKey);
            bool gamepadFire = useGamepad && controls != null && controls.Player.Tama.triggered;

            if (keyboardFire || gamepadFire)
            {
                if (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject())
                {
                    Shoot();
                }
            }

            bool keyboardMenu = useKeyboard && Input.GetKeyDown(KeyCode.Escape);
            bool gamepadMenu = useGamepad && controls != null && controls.Player.Menu.triggered;

            if (keyboardMenu || gamepadMenu)
            {
                if (StageMenuManager.Instance != null)
                {
                    StageMenuManager.Instance.ToggleMenu();
                }
            }

            /*if (videoExplanation != null)
            {
                bool gimmick = controls != null && controls.GimmickExplanation.Submit.triggered;

                if (gimmick)
                {
                    if (videoExplanation.guidePanelObject != null)
                    {
                        videoExplanation.guidePanelObject.SetActive(false);
                    }
                    videoExplanation.hasExplanation = false;
                }

                if (videoExplanation.hasExplanation)
                {
                    if (controls != null)
                    {
                        controls.Player.Disable();
                        controls.GimmickExplanation.Enable();
                    }
                }
                else
                {
                    if (controls != null)
                    {
                        controls.Player.Enable();
                        controls.GimmickExplanation.Disable();
                    }
                }
            }*/
        }

        Vector2 velForAnimAndSound = rb != null ? rb.velocity : Vector2.zero;
        UpdateAnimationParameters(velForAnimAndSound);
        HandleWalkSound(velForAnimAndSound);

 

        float movedDistance = Vector2.Distance(transform.position, lastPosition);
        bool timeElapsed = (Time.time - lastSendTime) >= sendInterval;

        if (timeElapsed && movedDistance >= moveSendThreshold)
        {
            SendPlayerData(transform.position, isGrounded);
            lastPosition = transform.position;
            lastSendTime = Time.time;
        }
    }

    private void Move()
    {
        if (rb == null) return;

        float moveInput = 0f;

        if (useKeyboard && Char == 0)
        {
            if (Input.GetKey(leftKey)) moveInput -= 1f;
            if (Input.GetKey(rightKey)) moveInput += 1f;
        }
        if (useKeyboard && Char == 1)
        {
            if (Input.GetKey(KeyCode.J)) moveInput -= 1f;
            if (Input.GetKey(KeyCode.L)) moveInput += 1f;
        }
        if (useGamepad && controls != null)
        {
            float gamepadInput = controls.Player.Move.ReadValue<float>();
            if (Mathf.Abs(gamepadInput) < StickDeadZone) gamepadInput = 0f;
            if (moveInput == 0f) moveInput = gamepadInput;
        }

        moveInput = Mathf.Clamp(moveInput, -1f, 1f);

        float platformVx = (standingBox != null) ? standingBox.CurrentVelocity.x : 0f;

        if (Mathf.Abs(moveInput) < MinMoveInputThreshold)
        {
            if (!isOnSlipperyFloor)
            {
                rb.velocity = new Vector2(platformVx, rb.velocity.y);
            }
        }
        else
        {
            bool isActuallyPushing = isPushing && IsInputtingTowardsBox(moveInput);
            float currentSpeed = isActuallyPushing ? moveSpeed * pushSpeedMultiplier : moveSpeed;
            rb.velocity = new Vector2((moveInput * currentSpeed) + platformVx, rb.velocity.y);
        }

        if (spriteRenderer != null)
        {
            if (moveInput > MinFlipInputThreshold) spriteRenderer.flipX = false;
            else if (moveInput < -MinFlipInputThreshold) spriteRenderer.flipX = true;
        }
    }

    private bool IsInputtingTowardsBox(float moveInput)
    {
        if (moveInput == 0) return false;
        RaycastHit2D hit = Physics2D.Raycast(transform.position, new Vector2(moveInput, 0), BoxCheckDistance, pushableLayer);
        return hit.collider != null;
    }

    private void Jump()
    {
        if (rb == null) return;

        // ジャンプする時は動く足場の子供や箱から外れる
        if (transform.parent != null)
        {
            transform.SetParent(null);
        }
        standingBox = null;

        rb.velocity = new Vector2(rb.velocity.x, 0);
        rb.AddForce(Vector2.up * jumpForce, ForceMode2D.Impulse);

        if (jumpSound != null && audioSource != null)
        {
            audioSource.PlayOneShot(jumpSound);
        }
    }

    private void Shoot()
    {
        if (Time.time < nextFireTime) return;
        if (projectilePrefab == null || firePoint == null) return;

        if (anim != null) anim.SetTrigger("Attack");

        float moveInput = 0f;
        if (useKeyboard)
        {
            if (Input.GetKey(leftKey)) moveInput -= 1f;
            if (Input.GetKey(rightKey)) moveInput += 1f;
        }
        if (useGamepad && controls != null)
        {
            moveInput += controls.Player.Move.ReadValue<float>();
        }

        bool facingLeft = spriteRenderer != null && spriteRenderer.flipX;
        float direction = (moveInput < -MinFlipInputThreshold) ? -1f : (moveInput > MinFlipInputThreshold ? 1f : (facingLeft ? -1f : 1f));

        Quaternion spawnRotation = (direction == -1f) ? Quaternion.identity : Quaternion.Euler(0, 0, 180f);
        GameObject projectileObj = Instantiate(projectilePrefab, firePoint.position, spawnRotation);

        Projectile projectileScript = projectileObj.GetComponent<Projectile>();
        if (projectileScript != null)
        {
            projectileScript.Initialize(direction, element);
        }

        if (shootSound != null && audioSource != null)
        {
            audioSource.PlayOneShot(shootSound);
        }

        int myBulletIndex = (element == ElementType.Fire) ? 0 : 1;
        SendSpawnProjectileEvent(firePoint.position, direction, myBulletIndex);

        nextFireTime = Time.time + fireRate;
    }

    private void HandleWalkSound(Vector2 currentVelocity)
    {
        if (walkSound == null || audioSource == null) return;

        float relativeHorizontalSpeed = Mathf.Abs(currentVelocity.x - (standingBox != null ? standingBox.CurrentVelocity.x : 0f));

        if (isGrounded && relativeHorizontalSpeed > RemoteSpeedThreshold)
        {
            if (!audioSource.isPlaying || audioSource.clip != walkSound)
            {
                audioSource.clip = walkSound;
                audioSource.loop = true;
                audioSource.Play();
            }
        }
        else
        {
            if (audioSource.isPlaying && audioSource.clip == walkSound)
            {
                audioSource.Stop();
            }
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        DestructibleWall wall = other.GetComponent<DestructibleWall>();
        if (wall != null)
        {
            wall.OnPlayerDirectTouch(this.Element);
        }
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        CheckContact(collision, true);

        DestructibleWall wall = collision.gameObject.GetComponent<DestructibleWall>();
        if (wall != null)
        {
            // 自分の属性（Element）を渡して壁に直接接触したことを伝える
            wall.OnPlayerDirectTouch(this.Element);
        }

        // 動く足場（Rigidbody2Dを持つ床）に乗った際、親にして一緒に移動させる
        if (((1 << collision.gameObject.layer) & groundLayer) != 0)
        {
            if (collision.gameObject.CompareTag("MovingPlatform"))
            {
                transform.SetParent(collision.transform);
            }
        }

        // プレイヤー同士が接触したときの処理（燃やす・濡らす）
        PlayerController otherPlayer = collision.gameObject.GetComponent<PlayerController>();
        if (otherPlayer != null)
        {
            if (this.element == ElementType.Fire)
            {
                otherPlayer.ApplyStatus(StatusCondition.Burning); // 触れたら燃やす
            }
            else if (this.element == ElementType.Ice) // ※水属性がIceの場合
            {
                otherPlayer.ApplyStatus(StatusCondition.Wet);      // 触れたら濡らす
            }
        }
    }

    private void OnCollisionExit2D(Collision2D collision)
    {
        CheckContact(collision, false);

        PushableBox box = collision.gameObject.GetComponent<PushableBox>();
        if (box != null && box == standingBox)
        {
            standingBox = null;
        }

        if (transform.parent == null || !collision.gameObject.activeInHierarchy)
        {
            return;
        }

        // 足場から離れたら親子関係を解除する
        if (((1 << collision.gameObject.layer) & groundLayer) != 0)
        {
            if (collision.transform == transform.parent)
            {
                transform.SetParent(null);
            }
        }
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        CheckContact(collision, true);

        PushableBox box = collision.gameObject.GetComponent<PushableBox>();
        if (box != null)
        {
            foreach (ContactPoint2D contact in collision.contacts)
            {
                // プレイヤーの足元が箱の上面に触れている場合
                if (contact.normal.y >= MinGroundAngleY)
                {
                    standingBox = box;
                    isGrounded = true;
                    return;
                }
            }
        }
    }

    /// <summary>
    /// 外部や接触から状態異常（燃焼・濡れ）を付与される
    /// </summary>
    public void ApplyStatus(StatusCondition newStatus)
    {
        currentStatus = newStatus;
        Debug.Log($"{playerNumber}P の状態が変化: {newStatus}");
    }

    /// <summary>
    /// ダメージを受ける処理（弾のヒット時など）
    /// </summary>
    public void TakeDamage(int damage)
    {
        if (isDead) return;

        currentHp -= damage;
        Debug.Log($"{playerNumber}P がダメージを受けました！ 残りHP: {currentHp}");

        if (currentHp <= 0)
        {
            Die();
        }
    }

    /// <summary>
    /// 死亡処理
    /// </summary>
    public void Die()
    {
        if (isDead) return;

        isDead = true;
        CanMove = false;
        if (rb != null) rb.velocity = Vector2.zero;

        // 死亡時に足場や箱から離れる
        if (transform.parent != null)
        {
            transform.SetParent(null);
        }
        standingBox = null;

        if (anim != null)
        {
            anim.SetBool("isDead", true);
        }

        // 自分の死んだ状態をネットワークへ確実に送信
        if (IsLocalPlayer)
        {
            SendPlayerData(transform.position, isGrounded);
        }

        // 自分が死んだので、リトライ演出を流す
        if (audioSource != null && audioSource.isPlaying)
        {
            audioSource.Stop();
        }

        StartCoroutine(WaitDeathAnimationAndRetry());

        Debug.Log($"{playerNumber}P が死亡しました。");
    }

    // ネットワークから位置や状態データを受け取るメソッド

    public void ApplyNetworkState(Vector3 targetPos, bool grounded, bool flipX, bool dead)
    {
        bool jumped = prevRemoteGrounded && !grounded && (targetPos.y > transform.position.y + 0.05f);
        prevRemoteGrounded = grounded;

        TargetPosition = new Vector3(targetPos.x, targetPos.y, transform.position.z);
        isGrounded = grounded;
        remoteIsDead = dead;

        if (jumped && !dead)
        {
            PlayRemoteJumpSound();
        }

        if (spriteRenderer != null)
        {
            spriteRenderer.flipX = flipX;
        }

        // 相手が死亡したときの演出同期
        if (dead && !isDead)
        {
            isDead = true;
            CanMove = false;
            if (rb != null) rb.velocity = Vector2.zero;

            if (anim != null)
            {
                anim.SetBool("isDead", true);
            }

            StartCoroutine(WaitDeathAnimationAndRetry());
        }
    }

    private IEnumerator WaitDeathAnimationAndRetry()
    {
        // 方法A: Animator Controllerから「isDead」に対応するアニメーションクリップの長さを自動取得する
        float waitTime = 1f; // デフォルトの予備時間
        if (anim != null)
        {
            RuntimeAnimatorController ac = anim.runtimeAnimatorController;
            if (ac != null)
            {
                foreach (var clip in ac.animationClips)
                {
                    // アニメーション名に "Death" や "Dead" が含まれているクリップを探す（プロジェクトに合わせて変更してください）
                    if (clip.name.Contains("Death") || clip.name.Contains("Dead"))
                    {
                        waitTime = clip.length;
                        break;
                    }
                }
            }
        }
        // アニメーションの長さ分だけ待機（または Animator.GetCurrentAnimatorStateInfo を使うことも可能）
        yield return new WaitForSeconds(waitTime);

        // アニメーション終了後にリトライ演出を実行
        TriggerRetrySequence();
    }

    private void TriggerRetrySequence()
    {
        if (stageMenuManager != null && !stageMenuManager.isExitingScene)
        {
            stageMenuManager.isExitingScene = true;
            StageMenuManager.isRetry = true;
            if (stageMenuManager.Mask != null)
            {
                stageMenuManager.Mask.SetActive(true);
            }

            stageMenuManager.StartCoroutine(stageMenuManager.RetrySequenceRoutine(true));
        }
    }

    private void CheckContact(Collision2D collision, bool state)
    {
        int layer = collision.gameObject.layer;

        bool isGroundLayer = ((1 << layer) & groundLayer) != 0;
        bool isPushableLayer = ((1 << layer) & pushableLayer) != 0;

        if (isGroundLayer)
        {
            if (state)
            {
                if (collision.collider.sharedMaterial != null && collision.collider.sharedMaterial.friction <= FrictionSlipperyThreshold)
                {
                    isOnSlipperyFloor = true;
                }

                foreach (ContactPoint2D contact in collision.contacts)
                {
                    if (contact.normal.y >= MinGroundAngleY)
                    {
                        isGrounded = true;

                       
                        break;
                    }
                }
            }
            else
            {
                isGrounded = false;
                isOnSlipperyFloor = false;

               
            }
        }

        if (isPushableLayer) isPushing = state;
    }

    #region 送信

    private void SendPlayerData(Vector3 pos, bool groundedStatus)
    {
        if (networkManager == null) return;

        int myRealChara = networkManager.myRealSelectedChar;
        if (myRealChara == -1)
        {
            myRealChara = (Element == ElementType.Fire) ? 0 : 1;
        }

        networkManager.SendPlayerPosition(
            myRealChara,
            pos.x,
            pos.y,
            groundedStatus,
            spriteRenderer != null && spriteRenderer.flipX,
            isDead
        );
    }

    

    private async void SendSpawnProjectileEvent(Vector3 pos, float dir, int bulletIndex)
    {
        if (NetworkManager.Instance == null) return;
        NetworkManager.Instance.SendSpawnProjectile(pos, dir, bulletIndex);
    }

    #endregion

    private void UpdateAnimationParameters(Vector2 velocity)
    {
        if (anim == null) return;

        float relativeVx = velocity.x - (standingBox != null ? standingBox.CurrentVelocity.x : 0f);
        float currentHorizontalSpeed = Mathf.Abs(relativeVx);
        anim.SetFloat("Speed", currentHorizontalSpeed);
        anim.SetBool("isGround", isGrounded);
        anim.SetFloat("yVelocity", velocity.y);
    }

    private void UpdateAnimationParametersForRemote(Vector2 simulatedVelocity, bool remoteIsGrounded, bool isRemoteDead)
    {
        if (anim == null) return;

        float currentHorizontalSpeed = Mathf.Abs(simulatedVelocity.x);
        if (currentHorizontalSpeed < RemoteSpeedThreshold) currentHorizontalSpeed = 0f;

        anim.SetFloat("Speed", currentHorizontalSpeed);
        anim.SetBool("isGround", remoteIsGrounded);
        anim.SetFloat("yVelocity", simulatedVelocity.y);
        anim.SetBool("isDead", isRemoteDead);
    }

    // 相手プレイヤーのアクション同期から呼び出す想定のメソッド
    public void PlayRemoteShootSound()
    {
        if (IsLocalPlayer || audioSource == null || shootSound == null) return;
        audioSource.PlayOneShot(shootSound);
    }

    public void PlayRemoteJumpSound()
    {
        if (IsLocalPlayer || audioSource == null || jumpSound == null) return;
        audioSource.PlayOneShot(jumpSound);
    }

    private void UpdateRemoteWalkSound(Vector2 simulatedVelocity)
    {
        if (IsLocalPlayer || audioSource == null || walkSound == null) return;

        float speed = Mathf.Abs(simulatedVelocity.x);
        if (!isDead && isGrounded && speed > RemoteSpeedThreshold)
        {
            if (!audioSource.isPlaying || audioSource.clip != walkSound)
            {
                audioSource.clip = walkSound;
                audioSource.loop = true;
                audioSource.Play();
            }
        }
        else if (audioSource.isPlaying && audioSource.clip == walkSound)
        {
            audioSource.Stop();
        }
    }
}