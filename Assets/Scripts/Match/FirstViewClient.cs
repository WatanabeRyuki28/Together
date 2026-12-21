using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
using UnityEngine.InputSystem;

public class FirstViewClient : MonoBehaviour
{
    #region 定数
    const string HOST_NAME = "1P";
    const string GEST_NAME = "2P";
    #endregion


    [Header("ルーム作成orルーム参加ボタン")]
    [SerializeField] private GameObject[] uiButtons; // 操作したいボタンの配列
    [SerializeField] private RectTransform cursorImage;
    [SerializeField] private float cursorOffsetOfX = -100f;

    private int currentSelectedIndex = 0;           // 現在選択されているボタンの番号

    [Header("表示パネル")]
    [SerializeField] GameObject WhichPanel;
    [SerializeField] GameObject HostPanel;
    [SerializeField] GameObject GestPanel;


    [SerializeField] Text passwordText;
    string password;

    [SerializeField] InputField inputPlayerName;
    [SerializeField] InputField inputRoomId;

    bool MatchNowflag;
    bool Startflag;

    public Text P1Text;
    public Text P2Text;
    public GameObject HostText;
    public GameObject GestText;

    [SerializeField] private GameObject WaitingForGuestText;

    private CommunicationUI controls;

    


   

    private Vector2 moveInput;
    private bool isInputReset = true; // スティックが中央に戻ったかどうかの判定フラグ

   

    [Header("長押しの設定")]
    [SerializeField] private float holdDelay = 0.4f;    // 連続移動が始まるまでの時間（秒）
    [SerializeField] private float repeatRate = 0.15f;  // 連続移動する間隔（秒）

    private Coroutine movementCoroutine;


    private Vector2 currentInput;
    private float moveTimer = 0f;    // 長押し時間を計るタイマー
    private bool isHolding = false;  // 絶賛長押し中かどうかのフラグ

    [Header("干渉防止用")]
    [SerializeField] private GameObject keyboardMenuCanvas;


    private void OnEnable()
    {
        // 通信画面が開いた時だけ、新しくcontrolsを作ってUIマップだけを起動する
        controls = new CommunicationUI();
        controls.UI.Enable();

        // 決定イベントを登録
        controls.UI.Submit.performed += OnSubmit;

        UpdateCursorPosition();
        isHolding = false;
        moveTimer = 0f;
    }

    private void OnDisable()
    {
        // 通信画面が閉じる時は、完全にすべてをシャットダウンしてクリアする
        if (controls != null)
        {
            controls.UI.Submit.performed -= OnSubmit;
            controls.UI.Disable();
            controls = null; // 無効化
        }

        isHolding = false;
        moveTimer = 0f;
        currentInput = Vector2.zero;

        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnInitReceived -= HandleInit;
            NetworkManager.Instance.OnLobbyStatusReceived -= HandleLobbyStatus;
        }
    }


 
    void Start()
    {


        Init(true, false);
        HostText.SetActive(false);
        GestText.SetActive(false);
        WaitingForGuestText.SetActive(false);
       

        Startflag = false;
        controls = new CommunicationUI();
        controls.UI.Enable();

        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnInitReceived -= HandleInit;
            NetworkManager.Instance.OnInitReceived += HandleInit;

            NetworkManager.Instance.OnLobbyStatusReceived -= HandleLobbyStatus;
            NetworkManager.Instance.OnLobbyStatusReceived += HandleLobbyStatus;

            Debug.Log("<color=green>【TopViewClient】NetworkManagerのイベントを登録しました</color>");
        }
        else
        {
            Debug.LogError("【TopViewClient】NetworkManager.Instanceが見つかりません！");
        }
    }

    void Update()
    {
        GameObject keyboardMenu = GameObject.Find("CanvasKeyborad");
        if (keyboardMenu != null && keyboardMenu.activeSelf)
        {
            return;
        }

        if (controls.UI.Cansel.triggered)
        {
            if (GestPanel != null  && GestPanel.activeSelf)
            {
                Debug.Log("-> DeleteDataButtonを実行します");
                DeleteDataButton();
            }
            if (HostPanel != null && HostPanel.activeSelf)
            {
                Debug.Log("-> DeleteDataButtonを実行します");
                DeleteDataButton();
            }
        }
        if (controls.UI.Match.triggered)
        {
            if (GestPanel != null && GestPanel.activeSelf && !GestPanel.activeSelf)
            {
                Debug.Log("-> PushJoinButtonを実行します");
                PushJoinButton();
            }
        }

        

        // GameStart（Xボタン）の処理

        if (controls.UI.GameStart.triggered)
        {
            if (HostPanel != null && HostPanel.activeSelf && Startflag == true)
            {
                Debug.Log("-> SendPlayerDataを実行します");
                SendGameStartMessage();
            }
        }

        if (uiButtons.Length == 0 || !gameObject.activeInHierarchy || controls == null) return;


        GameObject lobbyPanel = GameObject.Find("LobbyPanel");
        if ((keyboardMenuCanvas != null && keyboardMenuCanvas.activeSelf) || (lobbyPanel != null && lobbyPanel.activeSelf))
        {
            isHolding = false;
            moveTimer = 0f;
            return;
        }

        // これより下は通常時の処理
        currentInput = controls.UI.Move.ReadValue<Vector2>();

        int moveY = 0;
        if (currentInput.y > 0.3f) moveY = -1;
        else if (currentInput.y < -0.3f) moveY = 1;

        if (moveY != 0)
        {
            if (!isHolding)
            {
                ChangeSelection(moveY);
                isHolding = true;
                moveTimer = holdDelay;
            }
            else
            {
                moveTimer -= Time.deltaTime;
                if (moveTimer <= 0f)
                {
                    ChangeSelection(moveY);
                    moveTimer = repeatRate;
                }
            }
        }
        else
        {
            isHolding = false;
            moveTimer = 0f;
        }
    }


    string GeneratePassword()
    {
        const string all = "0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";
  
        char[] passwordChars = new char[5]; // パスワード長さ

        for (int i = 0; i < 5; i++)
        {
            int allIndex = Random.Range(0, all.Length);
         

            passwordChars[i] = all[allIndex];
        }

        return new string(passwordChars);
    }

    private void OnDestroy()
    {
        if (controls != null)
        {
            controls.UI.Disable();
            controls = null;
        }
    }


    // 自分の初期情報（init）を受け取ったとき
    private void HandleInit(NetMessage msg)
    {
        NetworkManager.Instance.myPlayerId = msg.name_id;
        NetworkManager.Instance.myRoomID = msg.room_id;
        NetworkManager.Instance.myPlayerIndex = msg.index;

        Debug.Log($"<color=cyan>【システム】接続完了。自分のID: {msg.name_id}, 入室順: {msg.index}</color>");

        // 自分のインデックス（0 または 1）の場所に名前を反映
        UpdatePlayerUI(msg.index, msg.name_id);
    }

    // サーバーからロビーの状態（lobby_status）を受け取ったとき
    private void HandleLobbyStatus(NetMessage msg)
    {

        // ゲーム開始の合図が来たら最優先でシーンを切り替える 
        if (msg.IsStarted)
        {
            Debug.Log("<color=green>【シーン移行】ゲーム開始シグナルを受信しました。キャラクターセレクトへ移動します</color>");
            SceneManager.LoadScene("CharacterSelectScene");
            return;
        }

        if (msg.index == 0) P1Text.text = msg.name_id;
        else if (msg.index == 1) P2Text.text = msg.name_id;

        CheckStartButtonCondition();
    }

    #region 送信
    public void SendGameStartMessage()
    {
        NetworkManager.Instance.SendGameStart();
        SceneManager.LoadScene("CharacterSelectScene");
    }
    #endregion

    public void PushJoinButton()
    {
        var playerNameInput = inputPlayerName.text;
        var roomIdInput = inputRoomId.text;

        Debug.Log($"接続試行: Name={playerNameInput}, Room={roomIdInput}");

        if (string.IsNullOrEmpty(roomIdInput) || string.IsNullOrEmpty(playerNameInput))
        {
            print("ルームID、プレイヤー名は必須です");
            return;
        }

        Init(false, true);

        // ボタンを押した瞬間に自分の名前をP1へ仮置きし、相方を「待機中...」にする
        P1Text.text = playerNameInput;
        P2Text.text = "待機中...";

        // 通信開始をNetworkManagerに依頼する
        NetworkManager.Instance.Connect(playerNameInput, roomIdInput);
    }

    private void Init(bool IP, bool LP)
    {
        WhichPanel.SetActive(IP);
        HostPanel.SetActive(LP);
        GestPanel.SetActive(LP);

    }


    // インデックスごとにテキストを割り当て、スタートボタンの条件をチェックする
    private void UpdatePlayerUI(int index, string playerName)
    {
        if (index == 0)
        {
            P1Text.text = playerName;
        }
        else if (index == 1)
        {
            P2Text.text = playerName;
        }

        CheckStartButtonCondition();
    }

    private void CheckStartButtonCondition()
    {
        bool isP1Ready = !string.IsNullOrEmpty(P1Text.text) && P1Text.text != "待機中...";
        bool isP2Ready = !string.IsNullOrEmpty(P2Text.text) && P2Text.text != "待機中...";

        int myIndex = NetworkManager.Instance.myPlayerIndex;

        // 自分がホスト（P1）の場合
        if (myIndex == 0)
        {
            GestText.SetActive(false);

            if (isP1Ready && isP2Ready)
            {
                HostText.SetActive(true);
                if (WaitingForGuestText != null) WaitingForGuestText.SetActive(false);
                Startflag = true;
            }
            else
            {
                HostText.SetActive(false);
                if (WaitingForGuestText != null) WaitingForGuestText.SetActive(true);
                Startflag = false;
            }
        }
        // 自分がゲスト（P2）の場合
        else
        {
            HostText.SetActive(false);
            if (WaitingForGuestText != null) WaitingForGuestText.SetActive(false);
            GestText.SetActive(true);
            Startflag = false;
        }
    }


    #region パブリック関数
    public void OpenHost()
    {
        WhichPanel.SetActive(false);
        HostPanel.SetActive(true);

        password = GeneratePassword();

        passwordText.text = "ルームID:" + password;

    }
    public void OpenGest()
    {
        WhichPanel.SetActive(false);
        GestPanel.SetActive(true);

    }
    #endregion
    public async void DeleteDataButton()
    {
        if (NetworkManager.Instance.ws != null)
        {
            Debug.Log("サーバー接続を切断中...");
            await NetworkManager.Instance.ws.Close();
            Debug.Log("サーバー接続完了");
        }
        MatchNowflag = true;
        NetworkManager.Instance.DeleteData();

        UIInit();
    }

    private void UIInit()
    {
       /* P1Text.text = string.Empty;
        P2Text.text = string.Empty;
        HostText.SetActive(false);
        GestText.SetActive(false);*/

        Init(true, false);
    }

    // 決定ボタンが押されたとき
    public void OnSubmit(InputAction.CallbackContext context)
    {
        if (!context.performed) return;

        if (keyboardMenuCanvas != null && keyboardMenuCanvas.activeSelf) return;

        GameObject lobbyPanel = GameObject.Find("LobbyPanel");
        if (HostPanel != null && HostPanel.activeSelf) return;

        if (uiButtons.Length == 0 || uiButtons[currentSelectedIndex] == null) return;

        Debug.Log($"{uiButtons[currentSelectedIndex].name} が決定されました！");

        Button targetButton = uiButtons[currentSelectedIndex].GetComponent<Button>();
        if (targetButton != null && targetButton.interactable)
        {
            targetButton.onClick.Invoke();
            Debug.Log($"{uiButtons[currentSelectedIndex].name} を決定ボタンで実行しました！");
        }
    }

    // 選択を切り替えるメソッド
    private void ChangeSelection(int direction)
    {
        currentSelectedIndex += direction;
        if (currentSelectedIndex < 0) currentSelectedIndex = uiButtons.Length - 1;
        if (currentSelectedIndex >= uiButtons.Length) currentSelectedIndex = 0;

        //  選択が切り替わったらカーソルの位置を更新する
        UpdateCursorPosition();
    }



    private void UpdateCursorPosition()
    {
        if (uiButtons.Length == 0 || uiButtons[currentSelectedIndex] == null || cursorImage == null) return;

        // 選択中のボタンの RectTransform を取得
        RectTransform buttonRect = uiButtons[currentSelectedIndex].GetComponent<RectTransform>();

        if (buttonRect != null)
        {
            // ボタンの現在位置（ローカル座標）を取得
            Vector3 targetPosition = buttonRect.anchoredPosition;

            // カーソルをボタンの少し左側（X軸をマイナス）にずらして配置する
            targetPosition.x += cursorOffsetOfX;

            // カーソルの位置を決定
            cursorImage.anchoredPosition = targetPosition;
        }

        Debug.Log($"現在選択中: {uiButtons[currentSelectedIndex].name}");
    }
}