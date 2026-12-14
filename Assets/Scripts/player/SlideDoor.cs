using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.VisualScripting;

[RequireComponent(typeof(Animator))]
[RequireComponent(typeof(BoxCollider2D))] // 壁判定（および将来のワープ検知）に必須
[RequireComponent(typeof(AudioSource))]   // ★効果音再生に必須
public class WarpDoor : MonoBehaviour
{
    // --- 【ワープ機能用】将来使う場合はコメントアウトを外してください ---
    // [Header("繋がっている相方の扉")]
    // [SerializeField] private WarpDoor companionDoor;

    // [Header("ワープ後の出現オフセット")]
    // [SerializeField] private Vector2 exitOffset = new Vector2(0f, 0f);

    // [Header("再ワープまでの待機時間")]
    // [SerializeField] private float warpCooldown = 0.5f; 

    // private static float nextWarpAvailableTime = 0f;
    // -----------------------------------------------------------------

    [Header("Audio Settings (効果音)")]
    [SerializeField] private AudioClip puzzleSolvedSound; // ギミック解除成立時の音
    [SerializeField] private AudioClip openSound;          // 扉が開き始めるときの音
    //[SerializeField] private AudioClip closeSound;       // 扉が閉じた時の音
    //[SerializeField] private AudioClip warpSound;        // ワープした時の音

    [Header("同時押し設定")]
    [Tooltip("ON: 2つのボタン同時押しが必須 / OFF: ボタン1個だけでも開く")]
    [SerializeField] private bool requireSimultaneousPress = false;

    [Tooltip("2つのボタンをこの秒数以内に押すと同時押しとみなす（requireSimultaneousPressがONの時のみ使用）")]
    [SerializeField] private float simultaneousWindow = 1.0f;

    [Tooltip("成立後にボタンから離れても開いた状態を維持するか（切り替え式）")]
    [SerializeField] private bool keepOpenAfterSimultaneousPress = true;

    [Header("開閉ディレイ設定")]
    [Tooltip("カメラフォーカス使用時、解除音・カメラ演出開始から扉が開き始めるまでの待機時間（秒）")]
    [SerializeField] private float openDelay = 0.8f;

    [Header("カメラ演出設定（扉が開いた時・切り替え式）")]
    [Tooltip("扉が開いたときのカメラ演出全体を有効にするか（切り替え式）")]
    [SerializeField] private bool enableCameraEffectOnOpen = true;
    [Tooltip("未設定の場合はシーン内の CameraFollow2D を自動検索する")]
    [SerializeField] private CameraFollow2D cameraFollow;
    [Tooltip("カメラフォーカス（視点移動）を有効にするか")]
    [SerializeField] private bool useCameraFocusOnOpen = true;
    [Tooltip("扉を映す時間（秒）")]
    [SerializeField] private float cameraHoldDuration = 1.2f;
    [Tooltip("カメラが扉へ移動する際のスムーズ時間")]
    [SerializeField] private float cameraMoveSmoothTime = 0.35f;
    [Tooltip("扉中心からのカメラ表示オフセット")]
    [SerializeField] private Vector2 cameraFocusOffset = Vector2.zero;
    [Tooltip("扉が開いて音が鳴ってから、操作ロックを解除するまでの追加待機時間（秒）")]
    [SerializeField] private float unlockDelayAfterOpenSound = 0.2f;
    [Tooltip("開いた時のカメラ揺れ強さ（0で揺らさない）")]
    [SerializeField] private float openShakeMagnitude = 0.08f;
    [Tooltip("カメラ揺れの長さ（秒）")]
    [SerializeField] private float openShakeDuration = 0.25f;
    [Tooltip("カメラフォーカス中にローカルプレイヤーの操作を一時停止するか")]
    [SerializeField] private bool lockPlayerMoveDuringFocus = true;

    private Animator animator;
    private BoxCollider2D doorCollider; // 扉のコライダー
    private AudioSource audioSource;    // 効果音再生用
    private bool isOpen = false;

    // 現在押されているスイッチと、そのスイッチが押された時刻（Time.time）
    private readonly Dictionary<FloorSwitch, float> activeSwitchPressTimes = new Dictionary<FloorSwitch, float>();

    // 成立後に「開いたまま維持」されているか
    private bool isLatchedOpen = false;

    // アニメーターのパラメーター名（IsOpen）のハッシュ値
    private static readonly int IsOpenParam = Animator.StringToHash("IsOpen");

    // エフェクト
    [SerializeField] private DustCloudCheck dust1;
    [SerializeField] private DustCloudCheck dust2;

    [SerializeField] private GameObject shutterDie;
    [SerializeField] private float shutterMoveDuration = 0.8f;
    [SerializeField] private float dustDelay = 0.5f;

    private Coroutine dustCoroutine;
    private Coroutine shutterMoveCoroutine;
    private Coroutine openDoorCoroutine;
    private Coroutine unlockAfterSoundCoroutine;

    private bool isCameraFocusFinished = false;
    private bool isDoorOpenedAndSoundPlayed = false;
    private bool isCameraLockReleased = false;

    private static readonly Vector2 OpenShutterLocalPos = new Vector2(0.0f, 0.5533f);
    private static readonly Vector2 ClosedShutterLocalPos = new Vector2(0.0f, -1.14f);

    private bool isClosingSequence = false;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        doorCollider = GetComponent<BoxCollider2D>();
        audioSource = GetComponent<AudioSource>();

        if (cameraFollow == null)
        {
            cameraFollow = FindAnyObjectByType<CameraFollow2D>();
        }

        // AudioSourceの初期設定
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f; // 2Dサウンドとしてハッキリ鳴らす

        DustCloudCheck[] dusts = GetComponentsInChildren<DustCloudCheck>();
        if (dusts.Length > 0) dust1 = dusts[0];
        if (dusts.Length > 1) dust2 = dusts[1];

        // ゲーム開始時の初期化（最初は閉じているので壁にする）
        UpdateColliderState(instant: true);
    }

    /// <summary>
    /// 実行中やスクリプトからカメラ演出のON/OFFを切り替える
    /// </summary>
    public void SetCameraEffectEnabled(bool enabled)
    {
        enableCameraEffectOnOpen = enabled;
    }

    /// <summary>
    /// 各FloorSwitchから押下状態の変化を受け取る
    /// requireSimultaneousPressがOFFなら1個でも成立、ONならsimultaneousWindow以内に2つ押下で成立
    /// </summary>
    public void SetSwitchActive(FloorSwitch floorSwitch, bool isPressed)
    {
        if (floorSwitch == null) return;

        // ロック中のスイッチがオフ通知を送ってきた場合は無視する
        if (!isPressed && floorSwitch.IsLockedPressed) return;

        float now = Time.time;

        if (isPressed)
        {
            // すでに押されている状態なら重複処理しない
            if (activeSwitchPressTimes.ContainsKey(floorSwitch)) return;

            activeSwitchPressTimes[floorSwitch] = now;
        }
        else
        {
            // 押されていない状態なら削除
            if (!activeSwitchPressTimes.Remove(floorSwitch)) return;
        }

        bool isConditionMet = false;

        if (!requireSimultaneousPress)
        {
            // ボタン1個だけでも開くモード
            isConditionMet = activeSwitchPressTimes.Count >= 1;
        }
        else if (activeSwitchPressTimes.Count >= 2)
        {
            // 2個同時押しが必須のモード
            float latestTime = float.NegativeInfinity;
            float secondLatestTime = float.NegativeInfinity;

            foreach (float pressTime in activeSwitchPressTimes.Values)
            {
                if (pressTime >= latestTime)
                {
                    secondLatestTime = latestTime;
                    latestTime = pressTime;
                }
                else if (pressTime > secondLatestTime)
                {
                    secondLatestTime = pressTime;
                }
            }

            if (secondLatestTime > float.NegativeInfinity)
            {
                float timeDiff = latestTime - secondLatestTime;
                isConditionMet = timeDiff <= simultaneousWindow;

                Debug.Log($"ボタン押下時間差: {timeDiff:F2}秒（許容: {simultaneousWindow:F2}秒 / 成立: {isConditionMet}）");
            }
        }

        if (isConditionMet && keepOpenAfterSimultaneousPress)
        {
            isLatchedOpen = true;

            foreach (FloorSwitch sw in new List<FloorSwitch>(activeSwitchPressTimes.Keys))
            {
                if (sw != null)
                {
                    sw.LockPressedState();
                }
            }
        }

        bool wasOpen = isOpen;
        bool shouldBeOpen = isLatchedOpen || isConditionMet;

        SetDoorState(shouldBeOpen);

        // 開閉状態が実際に切り替わったときだけ砂埃演出を呼ぶ
        if (wasOpen != isOpen)
        {
            DustCloudCheck(!isOpen);
        }
    }

    /// <summary>
    /// 切り替え状態を解除して閉じた状態に戻したい場合に呼び出す
    /// </summary>
    public void ResetDoorState()
    {
        if (openDoorCoroutine != null)
        {
            StopCoroutine(openDoorCoroutine);
            openDoorCoroutine = null;
        }

        if (unlockAfterSoundCoroutine != null)
        {
            StopCoroutine(unlockAfterSoundCoroutine);
            unlockAfterSoundCoroutine = null;
        }

        isCameraFocusFinished = false;
        isDoorOpenedAndSoundPlayed = false;
        isCameraLockReleased = true;
        SetLocalPlayersCameraLock(false);

        isLatchedOpen = false;

        foreach (FloorSwitch sw in new List<FloorSwitch>(activeSwitchPressTimes.Keys))
        {
            if (sw != null)
            {
                sw.UnlockPressedState();
            }
        }

        activeSwitchPressTimes.Clear();

        if (isOpen)
        {
            SetDoorState(false);
            DustCloudCheck(true);
        }
    }

    // 扉の開閉状態を設定するメソッド
    public void SetDoorState(bool open)
    {
        // 状態に変化がない場合は音を鳴らさない（毎フレーム呼ばれた際のエラー・音の重複防止）
        if (isOpen == open) return;

        // 進行中の開くディレイがあれば停止
        if (openDoorCoroutine != null)
        {
            StopCoroutine(openDoorCoroutine);
            openDoorCoroutine = null;
        }

        if (open)
        {
            bool shouldDelayForCamera = enableCameraEffectOnOpen && useCameraFocusOnOpen && openDelay > 0f;

            // ギミック解除の合図音を再生
            PlaySound(puzzleSolvedSound);

            // 切り替え式で有効な場合のみ、先にカメラ演出を開始
            if (enableCameraEffectOnOpen)
            {
                TriggerOpenCameraEffect();
            }

            if (shouldDelayForCamera)
            {
                openDoorCoroutine = StartCoroutine(OpenDoorWithDelayCoroutine());
            }
            else
            {
                ExecuteOpenDoor();
            }
        }
        else
        {
            isOpen = false;

            // アニメーターの「IsOpen」パラメーターを更新してアニメーションを切り替える
            animator.SetBool(IsOpenParam, false);

            // 扉の状態に合わせて、当たり判定の性質を切り替える
            UpdateColliderState(instant: false);

            StartCoroutine(CloseDoorRoutine());
        }
    }

    private IEnumerator OpenDoorWithDelayCoroutine()
    {
        yield return new WaitForSeconds(openDelay);

        openDoorCoroutine = null;

        if (isOpen) yield break;

        ExecuteOpenDoor();
    }

    private void ExecuteOpenDoor()
    {
        isOpen = true;

        // アニメーターの「IsOpen」パラメーターを更新してアニメーションを切り替える
        animator.SetBool(IsOpenParam, true);

        // 扉の状態に合わせて、当たり判定の性質（壁か、通り抜け可能か）を切り替える
        UpdateColliderState(instant: false);

        // ★扉が開き始めるときの音を再生
        PlaySound(openSound);

        // 扉が開いて音が鳴ったことを記録し、条件が揃えば操作ロックを解除へ進める
        isDoorOpenedAndSoundPlayed = true;
        TryReleaseCameraFocusLock();
    }

    private void TriggerOpenCameraEffect()
    {
        if (!enableCameraEffectOnOpen) return;

        if (cameraFollow == null)
        {
            cameraFollow = FindAnyObjectByType<CameraFollow2D>();
        }
        if (cameraFollow == null) return;

        if (openShakeMagnitude > 0f && openShakeDuration > 0f)
        {
            cameraFollow.Shake(openShakeDuration, openShakeMagnitude);
        }

        if (useCameraFocusOnOpen)
        {
            isCameraFocusFinished = false;
            isDoorOpenedAndSoundPlayed = false;
            isCameraLockReleased = false;

            if (unlockAfterSoundCoroutine != null)
            {
                StopCoroutine(unlockAfterSoundCoroutine);
                unlockAfterSoundCoroutine = null;
            }

            SetLocalPlayersCameraLock(true);

            Vector2 focusPos = (Vector2)transform.position + cameraFocusOffset;
            cameraFollow.FocusTemporary(
                focusPos,
                cameraHoldDuration,
                cameraMoveSmoothTime,
                () =>
                {
                    isCameraFocusFinished = true;
                    TryReleaseCameraFocusLock();
                }
            );
        }
    }

    private void TryReleaseCameraFocusLock()
    {
        if (!useCameraFocusOnOpen || isCameraLockReleased) return;

        // 扉が開いて音が鳴り、かつカメラフォーカス完了を迎えてから解除へ進む
        if (!isCameraFocusFinished || !isDoorOpenedAndSoundPlayed) return;

        if (unlockDelayAfterOpenSound > 0f)
        {
            if (unlockAfterSoundCoroutine == null)
            {
                unlockAfterSoundCoroutine = StartCoroutine(ReleaseCameraLockAfterDelayCoroutine());
            }
        }
        else
        {
            isCameraLockReleased = true;
            SetLocalPlayersCameraLock(false);
        }
    }

    private IEnumerator ReleaseCameraLockAfterDelayCoroutine()
    {
        yield return new WaitForSeconds(unlockDelayAfterOpenSound);

        unlockAfterSoundCoroutine = null;
        isCameraLockReleased = true;
        SetLocalPlayersCameraLock(false);
    }

    private void SetLocalPlayersCameraLock(bool isLocked)
    {
        if (!lockPlayerMoveDuringFocus) return;

        PlayerController[] players = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
        foreach (PlayerController player in players)
        {
            if (player != null && player.IsLocalPlayer)
            {
                player.SetCameraFocusLock(isLocked);
            }
        }
    }

    private IEnumerator CloseDoorRoutine()
    {
        isClosingSequence = true;

        // 1. 閉まる最中は押し出さないよう Trigger にする
        doorCollider.isTrigger = true;
        Vector2 checkSize = doorCollider.size * 1.2f;
        doorCollider.offset = Vector2.zero;

        // 2. シャッターを閉じる位置まで移動
        yield return StartCoroutine(MoveShutterDieCoroutine(ClosedShutterLocalPos, shutterMoveDuration));

        // 3. 閉まりきった瞬間に範囲内のキャラをチェックして即死させる
        Vector2 checkCenter = (Vector2)transform.position + doorCollider.offset;
        Collider2D[] hits = Physics2D.OverlapBoxAll(checkCenter, doorCollider.size, 0f);
        foreach (Collider2D hit in hits)
        {
            if (hit.TryGetComponent<PlayerController>(out PlayerController player))
            {
                Debug.Log($"{player.name} がシャッターに挟まれて即死しました！");
                player.Die();
            }
        }

        // 4. 通常の壁コライダーに戻す
        doorCollider.isTrigger = false;
        isClosingSequence = false;
    }

    public void DustCloudCheck(bool isClose)
    {
        if (dust1 != null && isClose)
        {
            if (dustCoroutine != null)
            {
                StopCoroutine(dustCoroutine);
            }

            dustCoroutine = StartCoroutine(DelayDustCoroutine());
        }
    }

    private IEnumerator DelayDustCoroutine()
    {
        yield return new WaitForSeconds(dustDelay);

        if (dust1 != null) dust1.DustCloud();
        if (dust2 != null) dust2.DustCloud();

        dustCoroutine = null;
    }

    private void UpdateColliderState(bool instant)
    {
        if (doorCollider == null) return;

        Vector2 targetShutterLocalPos;

        if (isOpen)
        {
            doorCollider.isTrigger = true;
            Debug.Log($"{gameObject.name} が開いたため、通り抜け可能になりました。");

            doorCollider.size = new Vector2(2.16f, 0.8019378f);
            doorCollider.offset = new Vector2(0.0f, 0.8590311f);
            targetShutterLocalPos = OpenShutterLocalPos;
        }
        else
        {
            doorCollider.isTrigger = false;
            Debug.Log($"{gameObject.name} が閉じたため、通行不可の壁になりました。");

            doorCollider.size = new Vector2(2.16f, 2.52f);
            doorCollider.offset = new Vector2(0.0f, 0.0f);
            targetShutterLocalPos = ClosedShutterLocalPos;
        }

        if (shutterDie == null) return;

        if (shutterMoveCoroutine != null)
        {
            StopCoroutine(shutterMoveCoroutine);
            shutterMoveCoroutine = null;
        }

        if (instant || shutterMoveDuration <= 0f)
        {
            shutterDie.transform.localPosition = targetShutterLocalPos;
        }
        else
        {
            shutterMoveCoroutine = StartCoroutine(MoveShutterDieCoroutine(targetShutterLocalPos, shutterMoveDuration));
        }
    }

    private IEnumerator MoveShutterDieCoroutine(Vector2 targetLocalPos, float duration)
    {
        Vector2 startLocalPos = shutterDie.transform.localPosition;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            shutterDie.transform.localPosition = Vector2.Lerp(startLocalPos, targetLocalPos, smoothT);
            yield return null;
        }

        shutterDie.transform.localPosition = targetLocalPos;
        shutterMoveCoroutine = null;
    }

    private void PlaySound(AudioClip clip)
    {
        if (clip != null && audioSource != null)
        {
            audioSource.PlayOneShot(clip);
        }
    }
}