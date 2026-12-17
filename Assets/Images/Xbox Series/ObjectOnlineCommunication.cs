using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class ObjectOnlineCommunication : MonoBehaviour
{
    [SerializeField] private GameObject[] playersPrefab; // 0:赤のPrefab, 1:青のPrefab
    public Dictionary<int, GameObject> players = new Dictionary<int, GameObject>();

    [SerializeField] private GameObject ghostPrefab;
    public Dictionary<int, GameObject> ghostObjects = new Dictionary<int, GameObject>();

    [Header("飛ばすもの（弾など）のPrefabリスト")]
    [SerializeField] private GameObject[] projectilePrefabs; // 0:赤の弾、1:青の弾などを登録

    [Header("氷柱の設定")]
    [SerializeField] private GameObject icePillarPrefab; // 氷柱のPrefab
    [SerializeField] private int maxPillarCount = 3;     // 氷柱の最大数制限

    public Dictionary<int, NetworkIdentity2D> syncObjects = new Dictionary<int, NetworkIdentity2D>();


    void OnEnable()
    {
        if (NetworkManager.Instance != null)
        {
            // NetworkManager側にあるメッセージ受信イベントに自分を結びつける
         
            NetworkManager.Instance.OnPlayerPosReceived += HandleWebSocketMessage;
            NetworkManager.Instance.OnSpawnProjectile += HandleWebSocketMessage;


            NetworkManager.Instance.OnMenuToggleReceived += HandleWebSocketMessage;
            NetworkManager.Instance.OnMenuRetryReceived += HandleWebSocketMessage;
            NetworkManager.Instance.OnMenuExitCancelReceived += HandleWebSocketMessage;

        }
    }

    void OnDisable()
    {
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnPlayerPosReceived -= HandleWebSocketMessage;
            NetworkManager.Instance.OnSpawnProjectile -= HandleWebSocketMessage;


            NetworkManager.Instance.OnMenuToggleReceived -= HandleWebSocketMessage;
            NetworkManager.Instance.OnMenuRetryReceived -= HandleWebSocketMessage;
            NetworkManager.Instance.OnMenuExitCancelReceived -= HandleWebSocketMessage;

        }
    }

    IEnumerator Start()
    {
        // 1フレームだけ待つことで、カメラ側の初期化を確実に終わらせる
        yield return null;

        // NetworkManager がある場合
        if (NetworkManager.Instance != null)
        {
            int myColorIndex = NetworkManager.Instance.myRealSelectedChar;
            if (myColorIndex == -1) myColorIndex = NetworkManager.Instance.myCharaIndex;
            int opponentColorIndex = (myColorIndex == 0) ? 1 : 0;

            Vector3 myStartPos = Vector3.zero;
            Vector3 opponentStartPos = Vector3.zero;

            string currentSceneName = SceneManager.GetActiveScene().name;

            if (myColorIndex == 0)
            {
                if (currentSceneName == "Stage1"
                        || currentSceneName == "Stage2"
                        || currentSceneName == "Stage3")
                {
                    myStartPos = new Vector3(-12f, -1.5f, 0f);
                    opponentStartPos = new Vector3(-7f, -1.5f, 0f);
                }
                else if (currentSceneName == "Stage4")
                {
                    myStartPos = new Vector3(-11.41f, -1.5f, 0f);
                    opponentStartPos = new Vector3(-11.41f, 4.0f, 0f);
                }
                else if (currentSceneName == "Stage5")
                {
                    myStartPos = new Vector3(-9.6f, 4.75655f, 0f);
                    opponentStartPos = new Vector3(-4.09f, 4.75655f, 0f);
                }
                else if (currentSceneName == "Stage6")
                {
                    myStartPos = new Vector3(-1.5f, -1.5f, 0f);
                    opponentStartPos = new Vector3(1.5f, -1.5f, 0f);
                }
                else if (currentSceneName == "Stage7"
                         || currentSceneName == "Stage8")
                {
                    myStartPos = new Vector3(-9.2f, -1.5f, 0f);
                    opponentStartPos = new Vector3(-3.8f, -1.5f, 0f);
                }
                else if (currentSceneName == "Stage9")
                {
                    myStartPos = new Vector3(-4.36f, -1.75016f, 0f);
                    opponentStartPos = new Vector3(-2.02f, -1.75016f, 0f);
                }
                else if (currentSceneName == "Stage10")
                {
                    myStartPos = new Vector3(-9.043864f, -1.603868f, 0f);
                    opponentStartPos = new Vector3(-4.36f, -1.603868f, 0f);
                }

            }
            else
            {
                if (currentSceneName == "Stage1"
                        || currentSceneName == "Stage2"
                        || currentSceneName == "Stage3")
                {
                    myStartPos = new Vector3(-7f, -1.5f, 0f);
                    opponentStartPos = new Vector3(-12f, -1.5f, 0f);
                }
                else if (currentSceneName == "Stage4")
                {
                    myStartPos = new Vector3(-11.41f, 4.0f, 0f);
                    opponentStartPos = new Vector3(-11.41f, -1.5f, 0f);
                }
                else if (currentSceneName == "Stage5")
                {
                    myStartPos = new Vector3(-4.09f, 4.75655f, 0f);
                    opponentStartPos = new Vector3(-9.6f, 4.75655f, 0f);

                }
                else if (currentSceneName == "Stage6")
                {
                    myStartPos = new Vector3(1.5f, -1.5f, 0f);
                    opponentStartPos = new Vector3(-1.5f, -1.5f, 0f);
                }
                else if (currentSceneName == "Stage7"
                        || currentSceneName == "Stage8")
                {
                    myStartPos = new Vector3(-3.8f, -1.5f, 0f);
                    opponentStartPos = new Vector3(-9.2f, -1.5f, 0f);
                }
                else if (currentSceneName == "Stage9")
                {
                    myStartPos = new Vector3(-2.02f, -1.75016f, 0f);
                    opponentStartPos = new Vector3(-4.36f, -1.75016f, 0f);
                }
                else if (currentSceneName == "Stage10")
                {
                    myStartPos = new Vector3(-4.36f, -1.603868f, 0f);
                    opponentStartPos = new Vector3(-9.043864f, -1.603868f, 0f);
                }
            }

            CreatePlayer(myColorIndex, myStartPos, true);
            CreatePlayer(opponentColorIndex, opponentStartPos, false);
        }
        // NetworkManager がない場合
        else
        {
            Debug.LogWarning("[警告] NetworkManager が見つかりません。テスト用として赤スライムをローカルプレイヤーとして生成します。");
            CreatePlayer(0, Vector3.zero, true);
        }

        // ステージ内のオブジェクト探索
        NetworkIdentity2D[] sceneObjects = FindObjectsOfType<NetworkIdentity2D>();
        foreach (var obj in sceneObjects)
        {
            if (!syncObjects.ContainsKey(obj.objectId))
            {
                syncObjects[obj.objectId] = obj;
            }
        }
    }

    public void CreatePlayer(int charaindex, Vector3 pos, bool isLocal)
    {
        var player = Instantiate(playersPrefab[charaindex], pos, Quaternion.identity);

        // キャラクターの種類（0:赤、1:青）をキーにして辞書に保存
        players[charaindex] = player;

        var controller = player.GetComponent<PlayerController>();
        if (controller != null)
        {
            controller.IsLocalPlayer = isLocal;
        }

        if (isLocal)
        {
            // ローカルプレイヤー処理
        }
        else
        {
            // 相手キャラの物理演算を止める（Kinematicにする）
            var rb = player.GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.bodyType = RigidbodyType2D.Kinematic;
                rb.velocity = Vector2.zero;
            }

            // ゴーストを生成して辞書に保存
            if (ghostPrefab != null)
            {
                var ghost = Instantiate(ghostPrefab, pos, Quaternion.identity);
                ghost.name = $"Ghost_Player_{charaindex}";
                ghostObjects[charaindex] = ghost;
            }

            // OffScreenIndicator に相手を登録する部分
            OffScreenIndicator indicator = FindFirstObjectByType<OffScreenIndicator>(FindObjectsInactive.Include);
            if (indicator != null)
            {
                indicator.gameObject.SetActive(true);
                indicator.SetupTarget(player.transform, charaindex);
                Debug.Log($"[成功] OffScreenIndicator に相手プレイヤー({player.name} / CharaIndex:{charaindex})をターゲットとして自動登録しました。");
            }
        }
    }

    public void HandleWebSocketMessage(NetMessage data)
    {

            if (data == null) return;

            try
            {
                // 1. メニュー関連の処理
                if (data.type == "menu_toggle" && StageMenuManager.Instance != null)
                {
                    StageMenuManager.Instance.ReceiveExitReady(data.char_index);
                    return;
                }
                else if (data.type == "menu_exit_cancel" && StageMenuManager.Instance != null)
                {
                    StageMenuManager.Instance.ReceiveExitCancel(data.char_index);
                    return;
                }
                else if (data.type == "menu_retry" && StageMenuManager.Instance != null)
                {
                    Debug.Log($"[ObjectOnlineComm] menu_retryを受信しました！ char_index: {data.char_index}");
                    StageMenuManager.Instance.ReceiveRetryReady(data.char_index);
                    return;
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError($"メニューデータの振り分けでエラーが発生: {e.Message}");
            }

            // 2. インゲームの各アクション・同期処理（dataType または type で判定）
            // ※ もし NetworkManager 側で dataType に代入するようにしている場合は data.dataType を使ってください
            string actionType = !string.IsNullOrEmpty(data.dataType) ? data.dataType : data.type;

            if (actionType == "player" || actionType == "player_pos")
            {
                HandlePlayerSync(data);
            }
            else if (actionType == "object" || actionType == "spawn_projectile")
            {
                HandleObjectSync(data);
            }
            else if (actionType == "spawn_pillar")
            {
                HandleSpawnPillar(data);
            }
        
    }

    private void HandlePlayerSync(NetMessage data)
    {
        if (NetworkManager.Instance == null) return;

        int myRealColor = NetworkManager.Instance.myRealSelectedChar;
        if (myRealColor == -1) myRealColor = NetworkManager.Instance.myCharaIndex;

        // 自分のデータや別ルームのデータは無視
        if (data.char_index == myRealColor) return;
        if (data.room_id != NetworkManager.Instance.myRoomID) return;

        Vector3 targetPos = new Vector3(data.position_x, data.position_y, 0f);

        // 1. ゴースト（受信した最新座標の目印）を更新
        if (ghostObjects.ContainsKey(data.char_index) && ghostObjects[data.char_index] != null)
        {
            ghostObjects[data.char_index].transform.position = targetPos;
        }

        // 2. 相手プレイヤーへ位置・向き・接地状態を反映
        if (players.ContainsKey(data.char_index) && players[data.char_index] != null)
        {
            GameObject remotePlayerObj = players[data.char_index];

            var controller = remotePlayerObj.GetComponent<PlayerController>();
            if (controller != null)
            {
                controller.ApplyNetworkState(targetPos, data.IsGrounded, data.is_flip_x, data.is_dead);
            }
        }
    }

    private void HandleObjectSync(NetMessage data)
    {
        if (NetworkManager.Instance == null) return;
        if (data.room_id != NetworkManager.Instance.myRoomID) return;

        Vector3 targetPos = new Vector3(data.position_x, data.position_y, 0);

        if (data.dataType == "spawn_projectile")
        {
            int bulletType = data.char_index;

            if (projectilePrefabs != null && bulletType < projectilePrefabs.Length && projectilePrefabs[bulletType] != null)
            {
                float direction = data.id;
                Quaternion spawnRotation = (direction == -1f) ? Quaternion.identity : Quaternion.Euler(0, 0, 180f);

                GameObject spawnedProjectile = Instantiate(projectilePrefabs[bulletType], targetPos, spawnRotation);

                Projectile projectileScript = spawnedProjectile.GetComponent<Projectile>();
                if (projectileScript != null)
                {
                    ElementType bulletElement = (bulletType == 0) ? ElementType.Fire : ElementType.Ice;
                    projectileScript.Initialize(direction, bulletElement);
                }

                if (players != null && players.ContainsKey(bulletType))
                {
                    GameObject remotePlayerObj = players[bulletType];
                    if (remotePlayerObj != null)
                    {
                        PlayerController pc = remotePlayerObj.GetComponent<PlayerController>();

                        if (pc != null && !pc.IsLocalPlayer)
                        {
                            Animator remoteAnim = pc.GetComponent<Animator>();
                            if (remoteAnim != null)
                            {
                                remoteAnim.SetTrigger("Attack");
                            }

                            // 追加：相手プレイヤーの射撃SEを再生
                            pc.PlayRemoteShootSound();
                        }
                    }
                }
            }

            return;
        }

        // オブジェクトの同期処理（壁破壊・位置更新など）
        if (syncObjects.ContainsKey(data.id))
        {
            var targetObj = syncObjects[data.id];

            // 通常の動的オブジェクトの位置更新
            targetObj.UpdatePositionFromNetwork(targetPos);
        }

    }

    /// <summary>
    /// 相手から送られてきた氷柱生成イベントを処理する
    /// </summary>
    private void HandleSpawnPillar(NetMessage data)
    {
        if (NetworkManager.Instance == null) return;
        if (data.room_id != NetworkManager.Instance.myRoomID) return;

        // 自分のアクション（自分がローカルで既に生成済み）の場合は無視する
        int myRealColor = NetworkManager.Instance.myRealSelectedChar;
        if (myRealColor == -1) myRealColor = NetworkManager.Instance.myCharaIndex;
        if (data.char_index == myRealColor) return;

        if (icePillarPrefab == null)
        {
            Debug.LogWarning("[ObjectOnlineComm] IcePillarPrefab がインスペクターでセットされていません！");
            return;
        }

        // 画面内の既存の氷柱を取得
        GameObject[] currentPillars = GameObject.FindGameObjectsWithTag("IcePillar");

        // 上限（最大3個など）を超過していたら一番古い氷柱を破棄
        if (currentPillars.Length >= maxPillarCount)
        {
            Destroy(currentPillars[0]);
        }

        // 指定位置に氷柱を生成
        Vector3 spawnPos = new Vector3(data.position_x, data.position_y, 0f);
        Instantiate(icePillarPrefab, spawnPos, Quaternion.identity);
    }
}
