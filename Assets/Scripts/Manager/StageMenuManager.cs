using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using TMPro;

public class StageMenuManager : MonoBehaviour
{
    public static StageMenuManager Instance { get; private set; }

    private enum MenuState
    {
        Closed,        // 閉じている
        FirstMenu,     // 第1段階：「退出する」 or 「閉じる」
        FinalMenu      // 第2段階：「はい」 or 「いいえ」
    }
    private MenuState currentMenuState = MenuState.Closed;

    [Header("1枚目: メインメニューパネル設定")]
    [SerializeField] private GameObject firstmenuPanel;
    [SerializeField] private RectTransform firstMenuCursor; // 第1メニューのカーソル画像
    [SerializeField] private RectTransform ExplanationTransform; // 「ギミック説明」ボタンの座標
    [SerializeField] private RectTransform exitButtonTransform;  // 「退出する」ボタンの座標
    [SerializeField] private RectTransform retryButtonTransform; // 「リトライ」ボタンの座標
    [SerializeField] private RectTransform closeButtonTransform; // 「閉じる」ボタンの座標
    private int currentFirstIndex = 1; // 0: ギミック説明, 1: 退出する, 2: リトライ, 3: 閉じる

    [Header("2枚目: 確認パネル設定")]
    [SerializeField] private GameObject confirmationPanel;
    [SerializeField] private RectTransform confirmCursor;   // 第2メニューのカーソル画像
    [SerializeField] private RectTransform yesButtonTransform;   // 「はい」ボタンの座標
    [SerializeField] private RectTransform noButtonTransform;    // 「いいえ」ボタンの座標
    private int currentConfirmIndex = 1; // 0: はい, 1: いいえ (初期位置は「いいえ」)

    [Header("カーソル表示のX軸オフセット微調整用")]
    [SerializeField] private float cursorOffsetX = -120f; // ボタンからどれだけ左にズラすか

    [Header("SE（効果音）設定")]
    [SerializeField] private AudioSource seAudioSource;
    [SerializeField] private AudioClip moveSeClip;    // カーソル移動時
    [SerializeField] private AudioClip submitSeClip;  // 決定・開く時
    [SerializeField] private AudioClip cancelSeClip;  // キャンセル・閉じる時

    private bool isNavigating = false;

    [Header("画面左上のメニューボタン")]
    [SerializeField] private Button menuOpenButton;

    [Header("退出確認用のUI要素")]
    [SerializeField] private TMP_Text yesButtonText;

    [Header("左上のスターUIの親オブジェクト")]
    [SerializeField] private Transform starUIPanel;

    [Header("生成するスターアイコンのプレハブ")]
    [SerializeField] private GameObject starIconPrefab; // 黄色の星プレハブ

    [Header("未獲得時に表示する白スターのプレハブ")]
    [SerializeField] private GameObject missingStarIconPrefab;

    [Header("このステージのインデックス（0から開始）")]
    [SerializeField] private int currentStageStageIndex = 0;

    [Header("ステージ選択画面のシーン名")]
    [SerializeField] private string stageSelectSceneName = "StageSelectScene";

    // Input System用のコントローラー
    private CommunicationUI controls;

    private int readyPlayersCount = 0;
    private bool player0Ready = false;
    private bool player1Ready = false;
    public bool isMenuOpen { get; private set; } = false;
    private bool hasPressedYes = false;
    private GameObject currentSpawnedStar = null;
    private const string ItemIdPrefix = "Stage_";

    [SerializeField] private GameObject panel;
    [SerializeField] private GameObject Image;
    [SerializeField] private Text stageNameText;
    [SerializeField] private Text LoadText;

    [Header("退出同期用の変数（追記）")]
    private bool myExitVote = false;      // 自分が「はい」を押したか
    private bool remoteExitVote = false;  // 相手が「はい」を押したか
    public bool isExitingScene = false;   // 二重遷移防止フラグ

    [SerializeField] private Text exitStatusText;

    [SerializeField] private Button yesButton;

    private bool myRetryVote = false;      // 自分がリトライを押したか
    private bool remoteRetryVote = false;  // 相手がリトライを押したか

    [SerializeField] private Text retryButtonText;
    public static bool isRetry = false;

    [SerializeField] public GameObject Mask;

    [SerializeField] GameObject ExplanationPanel;

    public bool m_Explanation_flag;

    private bool justClosedExplanation = false;

    [SerializeField] private Animator circleAnimator; // 円アニメーションを制御するAnimator
    [SerializeField] private float waitAfterClose = 0.5f; // 円が閉じた後に少し待つ時間（秒）
    public bool isIntroPlaying { get; private set; } = true;

    private PlayerController playerController;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(Instance.gameObject);
        }
        Instance = this;

        if (seAudioSource == null)
        {
            seAudioSource = GetComponent<AudioSource>();
        }

        controls = new CommunicationUI();
    }

    private void OnEnable()
    {
        // プレイヤー操作（ActionMap）を有効化
        controls.Player.Enable();
        controls.SecondMenu.Disable();
        controls.FinalMenu.Disable();
        controls.Explanation.Disable();
    }

    private void OnDisable()
    {
        // すべて無効化
        controls.Player.Disable();
        controls.SecondMenu.Disable();
        controls.FinalMenu.Disable();
        controls.Explanation.Disable();
    }

    private void Start()
    {
        if (firstmenuPanel != null) firstmenuPanel.SetActive(false);
        if (confirmationPanel != null) confirmationPanel.SetActive(false);

        Time.timeScale = 1f;
        if (menuOpenButton != null)
        {
            menuOpenButton.interactable = true;
            menuOpenButton.onClick.AddListener(OnMenuOpenButtonClicked);
        }

        InitializeStageStarDisplay();

        ExplanationPanel.SetActive(false);

        if (isRetry)
        {
            Debug.Log("リトライ");
            StartCoroutine(OpenRetryCircleRoutine());
        }
        else if (stageNameText != null)
        {
            Mask.SetActive(false);
            stageNameText.gameObject.SetActive(true);
            if (LoadText != null) LoadText.gameObject.SetActive(true);
            if (Image != null) Image.gameObject.SetActive(true);
            if (panel != null) panel.SetActive(true);

            int displayStageNumber = currentStageStageIndex + 1;
            stageNameText.text = $"ステージ {displayStageNumber}";
            if (LoadText != null) LoadText.text = "読み込み中";

            StartCoroutine(AnimateStageNameRoutine());
        }
    }

    private void PlaySe(AudioClip clip)
    {
        if (clip == null) return;

        if (seAudioSource != null)
        {
            seAudioSource.PlayOneShot(clip);
        }
        else
        {
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                AudioSource.PlayClipAtPoint(clip, mainCam.transform.position);
            }
        }
    }

    private void OnMenuOpenButtonClicked()
    {
        if (currentMenuState == MenuState.Closed)
        {
            PlaySe(submitSeClip);
        }
        ToggleMenu();
    }

    private IEnumerator OpenRetryCircleRoutine()
    {
        if (circleAnimator != null)
        {
            circleAnimator.SetTrigger("Open");
            yield return new WaitForSecondsRealtime(waitAfterClose);
            if (Mask != null) Mask.SetActive(false);
        }

        if (stageNameText != null) stageNameText.gameObject.SetActive(false);
        if (LoadText != null) LoadText.gameObject.SetActive(false);
        if (Image != null) Image.SetActive(false);
        if (panel != null) panel.SetActive(false);

        isIntroPlaying = false;
        isRetry = false; // フラグをリセット
    }

    private void Update()
    {
        if (m_Explanation_flag) return;

        if (InputSystem.GetDevice<Gamepad>() != null && Gamepad.current.startButton.wasPressedThisFrame)
        {
            if (currentMenuState == MenuState.Closed)
            {
                // プレイ画面のときだけ、メニューを開く
                PlaySe(submitSeClip);
                ToggleMenu();
                return;
            }
            else if (currentMenuState == MenuState.FirstMenu)
            {
                // 1枚目のメニューを開いているときにスタートボタンを押したら閉じる
                PlaySe(cancelSeClip);
                ToggleMenu();
                return;
            }
            else if (currentMenuState == MenuState.FinalMenu)
            {
                // 「2枚目の確認パネル」のときは、スタートボタンを押しても何もさせない
                return;
            }
        }

        if (currentMenuState == MenuState.Closed) return;

        if (myExitVote || myRetryVote || isExitingScene) return;

        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }

        // 横移動の処理
        float navigateInput = controls.SecondMenu.Maps.ReadValue<float>();

        if (Mathf.Abs(navigateInput) > 0.5f)
        {
            if (!isNavigating)
            {
                isNavigating = true;
                HandleHorizontalNavigation(navigateInput);
            }
        }
        else
        {
            isNavigating = false;
        }

        if (justClosedExplanation)
        {
            justClosedExplanation = false;
            return;
        }

        // 決定ボタン（Aボタン）
        if (controls.SecondMenu.Submit.triggered)
        {
            PlaySelectionSeImmediate();
            StartCoroutine(ExecuteSelectionWithDelay());
            return;
        }
    }

    private void PlaySelectionSeImmediate()
    {
        if (currentMenuState == MenuState.FirstMenu)
        {
            if (currentFirstIndex == 3)
            {
                PlaySe(cancelSeClip); // 閉じる
            }
            else
            {
                PlaySe(submitSeClip); // ギミック説明・退出する・リトライ
            }
        }
        else if (currentMenuState == MenuState.FinalMenu)
        {
            if (currentConfirmIndex == 0)
            {
                PlaySe(submitSeClip); // はい
            }
            else
            {
                PlaySe(cancelSeClip); // いいえ
            }
        }
    }

    private IEnumerator ExecuteSelectionWithDelay()
    {
        yield return null; // 1フレーム待つ
        ExecuteSelection();
    }

    // 横移動の数値に基づいてカーソルを切り替える
    private void HandleHorizontalNavigation(float direction)
    {
        bool moved = false;

        if (currentMenuState == MenuState.FirstMenu)
        {
            // 左移動
            if (direction < -0.5f && currentFirstIndex > 0)
            {
                currentFirstIndex--;
                moved = true;
            }
            // 右移動
            else if (direction > 0.5f && currentFirstIndex < 3)
            {
                currentFirstIndex++;
                moved = true;
            }
        }
        else if (currentMenuState == MenuState.FinalMenu)
        {
            if (direction < -0.5f && currentConfirmIndex == 1)
            {
                currentConfirmIndex = 0; // 「はい」へ
                moved = true;
            }
            else if (direction > 0.5f && currentConfirmIndex == 0)
            {
                currentConfirmIndex = 1; // 「いいえ」へ
                moved = true;
            }
        }

        if (moved)
        {
            PlaySe(moveSeClip);
            UpdateCursorPositions();
        }
    }

    // Aボタンが押されたときの実行処理
    private void ExecuteSelection()
    {
        if (currentMenuState == MenuState.FirstMenu)
        {
            if (currentFirstIndex == 0)
            {
                m_Explanation_flag = true;
                OpenExplanation();

                Debug.Log("ギミック説明が選択されました");
            }
            else if (currentFirstIndex == 1)
            {
                OpenConfirmation(); // 「退出する」
            }
            else if (currentFirstIndex == 2)
            {
                Debug.Log("リトライボタンが決定されました");
                controls.SecondMenu.Disable();
                PressRetryByClick();
            }
            else if (currentFirstIndex == 3)
            {
                ToggleMenu(); // 「閉じる」
            }
        }
        else if (currentMenuState == MenuState.FinalMenu)
        {
            if (currentConfirmIndex == 0)
            {
                controls.SecondMenu.Disable();
                PressYesByClick(); // 「はい」
            }
            else
            {
                CancelExit(); // 「いいえ」
            }
        }
    }

    // メニューの開閉処理
    public void ToggleMenu()
    {
        isMenuOpen = !isMenuOpen;

        if (isMenuOpen)
        {
            currentMenuState = MenuState.FirstMenu;
            if (firstmenuPanel != null) firstmenuPanel.SetActive(true);
            if (confirmationPanel != null) confirmationPanel.SetActive(false);

            controls.Player.Disable();
            controls.SecondMenu.Enable();
            controls.FinalMenu.Disable();

            if (menuOpenButton != null) menuOpenButton.interactable = false;

            UpdateRetryStatusUI();

            currentFirstIndex = 1;
            UpdateCursorPositions();
        }
        else
        {
            currentMenuState = MenuState.Closed;
            if (firstmenuPanel != null) firstmenuPanel.SetActive(false);
            if (confirmationPanel != null) confirmationPanel.SetActive(false);

            ResetReadyStatus();

            controls.Player.Enable();
            controls.SecondMenu.Disable();
            controls.FinalMenu.Disable();

            if (menuOpenButton != null) menuOpenButton.interactable = true;
        }
    }

    // 2枚目の確認画面を開く
    public void OpenConfirmation()
    {
        currentMenuState = MenuState.FinalMenu;
        if (firstmenuPanel != null) firstmenuPanel.SetActive(true);
        if (confirmationPanel != null) confirmationPanel.SetActive(true);

        if (yesButton != null) yesButton.interactable = true;

        // 自分がまだ押していないフラグ
        myExitVote = false;

        // テキストを「0/2」
        UpdateExitStatusUI();

        controls.SecondMenu.Enable();

        currentConfirmIndex = 1; // 初期位置は「いいえ」
        UpdateCursorPositions();
    }

    public void OpenExplanation()
    {
        if (ExplanationPanel == null) return;

        if (m_Explanation_flag)
        {
            ExplanationPanel.SetActive(true);
            if (firstMenuCursor != null) firstMenuCursor.gameObject.SetActive(false);

            controls.SecondMenu.Disable();
            controls.Explanation.Enable();
        }
        else
        {
            CloseExplanation();
        }
    }

    public void CloseExplanation()
    {
        PlaySe(cancelSeClip);
        m_Explanation_flag = false;
        justClosedExplanation = true;

        if (ExplanationPanel != null)
        {
            ExplanationPanel.SetActive(false);
        }

        controls.Explanation.Disable();
        controls.SecondMenu.Enable();

        UpdateCursorPositions();
    }

    // カーソル位置の更新処理
    private void UpdateCursorPositions()
    {
        // 1枚目メインメニューのアクティブ時
        if (currentMenuState == MenuState.FirstMenu && firstmenuPanel != null && firstmenuPanel.activeSelf)
        {
            if (firstMenuCursor != null)
            {
                firstMenuCursor.gameObject.SetActive(true);

                // currentFirstIndex に応じて対象ボタンのTransformを切り替え
                RectTransform targetButton = exitButtonTransform;
                if (currentFirstIndex == 0) targetButton = ExplanationTransform;
                else if (currentFirstIndex == 1) targetButton = exitButtonTransform;
                else if (currentFirstIndex == 2) targetButton = retryButtonTransform;
                else if (currentFirstIndex == 3) targetButton = closeButtonTransform;

                if (targetButton != null)
                {
                    firstMenuCursor.position = targetButton.position;
                }
            }
            if (confirmCursor != null) confirmCursor.gameObject.SetActive(false);
        }
        // 2枚目確認パネルのアクティブ時
        else if (currentMenuState == MenuState.FinalMenu && confirmationPanel != null && confirmationPanel.activeSelf)
        {
            if (confirmCursor != null)
            {
                confirmCursor.gameObject.SetActive(true);
                RectTransform targetTransform = (currentConfirmIndex == 0) ? yesButtonTransform : noButtonTransform;
                if (targetTransform != null)
                {
                    Vector2 targetAnchorPos = targetTransform.anchoredPosition;
                    confirmCursor.anchoredPosition = new Vector2(targetAnchorPos.x + cursorOffsetX, targetAnchorPos.y);
                }
            }
            if (firstMenuCursor != null) firstMenuCursor.gameObject.SetActive(false);
        }
        else
        {
            if (firstMenuCursor != null) firstMenuCursor.gameObject.SetActive(false);
            if (confirmCursor != null) confirmCursor.gameObject.SetActive(false);
        }
    }

    public async void PressYesByClick()
    {
        if (myExitVote || isExitingScene) return;

        myExitVote = true;

        if (yesButton != null)
        {
            yesButton.interactable = false;
        }

        UpdateExitStatusUI();

        if (NetworkManager.Instance != null)
        {
            int myIndex = NetworkManager.Instance.myRealSelectedChar;
            if (myIndex == -1) myIndex = NetworkManager.Instance.myCharaIndex;

            NetworkManager.Instance.SendMenuToggle(myIndex);
        }

        CheckBothPlayersReadyToExit();
    }

    public async void PressRetryByClick()
    {
        if (myRetryVote || isExitingScene) return;

        myRetryVote = true;

        // 自分の画面のUIを更新
        UpdateRetryStatusUI();

        if (NetworkManager.Instance != null)
        {
            int myIndex = NetworkManager.Instance.myRealSelectedChar;
            if (myIndex == -1) myIndex = NetworkManager.Instance.myCharaIndex;

            NetworkManager.Instance.SendMenuRetry(myIndex);
        }

        CheckBothPlayersReadyToRetry();
    }

    public void ReceiveExitReady(int senderIndex)
    {
        int myIndex = -1;
        if (NetworkManager.Instance != null)
        {
            myIndex = NetworkManager.Instance.myRealSelectedChar;
            if (myIndex == -1) myIndex = NetworkManager.Instance.myCharaIndex;
        }

        // 自分自身の送信メッセージがループバックして届いた場合は無視する
        if (senderIndex == myIndex) return;

        remoteExitVote = true; // 相手が「はい」を押した場合のみ立てる

        // UIを更新する
        UpdateExitStatusUI();

        // 全員揃ったか判定
        CheckBothPlayersReadyToExit();
    }

    public void ReceiveRetryReady(int senderIndex)
    {
        int myIndex = -1;
        if (NetworkManager.Instance != null)
        {
            myIndex = NetworkManager.Instance.myRealSelectedChar;
            if (myIndex == -1) myIndex = NetworkManager.Instance.myCharaIndex;
        }

        Debug.Log($"[ReceiveRetryReady] 送信元 char_index: {senderIndex} / 自分の char_index: {myIndex}");

        // 自分自身の送信ループバックは無視
        if (senderIndex == myIndex)
        {
            Debug.LogWarning("[ReceiveRetryReady] 自分の送信ループバックのため無視されました。");
            return;
        }

        remoteRetryVote = true;
        Debug.Log("【成功】相手からのリトライ同意を正常に受け取りました！");

        // 相手から届いた時も画面の数字（1/2など）を更新
        UpdateRetryStatusUI();

        CheckBothPlayersReadyToRetry();
    }

    public void ReceiveExitCancel(int senderIndex)
    {
        int myIndex = -1;
        if (NetworkManager.Instance != null)
        {
            myIndex = NetworkManager.Instance.myRealSelectedChar;
            if (myIndex == -1) myIndex = NetworkManager.Instance.myCharaIndex;
        }

        // 自分自身のメッセージなら無視
        if (senderIndex == myIndex) return;

        remoteExitVote = false;
        UpdateExitStatusUI();
    }

    private void CheckBothPlayersReadyToRetry()
    {
        bool isOffline = (NetworkManager.Instance == null);
        bool isReady = isOffline ? myRetryVote : (myRetryVote && remoteRetryVote);

        if (isReady && !isExitingScene)
        {
            isExitingScene = true;
            isRetry = true;
            if (Mask != null) Mask.SetActive(true);

            StartCoroutine(RetrySequenceRoutine(false));
        }
    }

    public IEnumerator RetrySequenceRoutine(bool isFromDeath)
    {
        if (SaveManager.Instance != null)
        {
            string targetItemId = ItemIdPrefix + currentStageStageIndex;
            if (SaveManager.Instance.CurrentSaveData?.obtainedItemIds != null)
            {
                SaveManager.Instance.CurrentSaveData.obtainedItemIds.Remove(targetItemId);
            }
            SaveManager.Instance.LoadGame();
        }

        if (circleAnimator != null)
        {
            circleAnimator.SetTrigger("Close");
        }

        yield return new WaitForSecondsRealtime(waitAfterClose);

        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    private void UpdateExitStatusUI()
    {
        if (isExitingScene) return;

        int voteCount = 0;
        if (myExitVote) voteCount++;
        if (remoteExitVote) voteCount++;

        string statusString = $"はい {voteCount}/2";

        if (exitStatusText != null)
        {
            exitStatusText.text = statusString;
        }

        if (yesButtonText != null)
        {
            yesButtonText.text = statusString;
        }
    }

    private void CheckBothPlayersReadyToExit()
    {
        if (myExitVote && remoteExitVote && !isExitingScene)
        {
            isExitingScene = true;

            // 獲得スターの取り消し処理
            if (SaveManager.Instance != null)
            {
                string targetItemId = ItemIdPrefix + currentStageStageIndex;
                if (SaveManager.Instance.CurrentSaveData?.obtainedItemIds != null)
                {
                    SaveManager.Instance.CurrentSaveData.obtainedItemIds.Remove(targetItemId);
                }
                SaveManager.Instance.LoadGame();
            }

            // 1.5秒後にステージ選択へ
            Invoke("LoadStageSelectScene", 1.5f);
        }
    }

    private void LoadStageSelectScene()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(stageSelectSceneName);
    }

    private void SetPlayerReady(int index)
    {
        if (index == 0) player0Ready = true;
        if (index == 1) player1Ready = true;

        UpdateYesButtonText();

        if (player0Ready && player1Ready)
        {
            Debug.Log("両プレイヤーの同意を確認。ステージ選択に戻ります。");

            if (SaveManager.Instance != null)
            {
                string targetItemId = ItemIdPrefix + currentStageStageIndex;

                if (SaveManager.Instance.CurrentSaveData?.obtainedItemIds != null)
                {
                    SaveManager.Instance.CurrentSaveData.obtainedItemIds.Remove(targetItemId);
                }

                SaveManager.Instance.LoadGame();
                Debug.Log($"【退出リセット】途中でやめたため、{targetItemId} の獲得をキャンセルしてデータを巻き戻しました。");
            }

            player0Ready = false;
            player1Ready = false;

            Time.timeScale = 1f;
            SceneManager.LoadScene(stageSelectSceneName);
        }
    }

    private void UpdateYesButtonText()
    {
        if (yesButtonText != null)
        {
            int count = 0;
            if (player0Ready) count++;
            if (player1Ready) count++;

            yesButtonText.text = $"はい {count}/2";
        }
    }

    public async void CancelExit()
    {
        hasPressedYes = false;
        myExitVote = false;
        ResetReadyStatus();

        currentMenuState = MenuState.FirstMenu;
        if (confirmationPanel != null) confirmationPanel.SetActive(false);
        if (firstmenuPanel != null) firstmenuPanel.SetActive(true);

        controls.Player.Disable();
        controls.SecondMenu.Enable();

        currentFirstIndex = 1;
        UpdateCursorPositions();

        if (NetworkManager.Instance != null)
        {
            int currentMyIndex = NetworkManager.Instance.myCharaIndex;

            NetworkManager.Instance.SendMenuExitCansel(currentMyIndex);
        }
    }

    private void ResetReadyStatus()
    {
        int myIndex = (NetworkManager.Instance != null) ? NetworkManager.Instance.myCharaIndex : 0;
        if (myIndex == 0) player0Ready = false;
        if (myIndex == 1) player1Ready = false;

        myExitVote = false;
        remoteExitVote = false;
        myRetryVote = false;
        remoteRetryVote = false;
        hasPressedYes = false;

        UpdateYesButtonText();
    }

    public void RetryStage()
    {
        // 仮獲得したスター等のデータをリセット
        if (SaveManager.Instance != null)
        {
            string targetItemId = ItemIdPrefix + currentStageStageIndex;
            if (SaveManager.Instance.CurrentSaveData?.obtainedItemIds != null)
            {
                SaveManager.Instance.CurrentSaveData.obtainedItemIds.Remove(targetItemId);
            }
            SaveManager.Instance.LoadGame();
        }

        Time.timeScale = 1f;
        // 現在アクティブなシーン（ステージ）を再読み込み
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    private void InitializeStageStarDisplay()
    {
        if (starUIPanel == null) return;

        foreach (Transform child in starUIPanel)
        {
            Destroy(child.gameObject);
        }
        currentSpawnedStar = null;

        string targetItemId = ItemIdPrefix + currentStageStageIndex;

        if (SaveManager.Instance != null)
        {
            SaveManager.Instance.LoadGame();
        }

        if (SaveManager.Instance != null && SaveManager.Instance.HasItem(targetItemId))
        {
            if (starIconPrefab != null)
            {
                currentSpawnedStar = Instantiate(starIconPrefab, starUIPanel);
                ResetUIElementTransform(currentSpawnedStar);
                Debug.Log($"【UI初期化】{targetItemId} は獲得済みのため、黄色の星を表示します。");
            }
        }
        else
        {
            if (missingStarIconPrefab != null)
            {
                currentSpawnedStar = Instantiate(missingStarIconPrefab, starUIPanel);
                ResetUIElementTransform(currentSpawnedStar);
                Debug.Log($"【UI初期化】{targetItemId} は未獲得のため、白星を表示します。");
            }
        }
    }

    public void AddStar()
    {
        if (starUIPanel == null || starIconPrefab == null) return;

        if (currentSpawnedStar != null)
        {
            Destroy(currentSpawnedStar);
        }

        currentSpawnedStar = Instantiate(starIconPrefab, starUIPanel);
        ResetUIElementTransform(currentSpawnedStar);

        if (SaveManager.Instance != null)
        {
            string targetItemId = ItemIdPrefix + currentStageStageIndex;
            SaveManager.Instance.AddItem(targetItemId);
            Debug.Log($"【仮取得】メモリに星 {targetItemId} をキープしました。クリア時に正式保存されます。");
        }
    }

    public void PrepareClearSceneTransition()
    {
        PlayerPrefs.SetInt("CurrentStageIndex", currentStageStageIndex);
        PlayerPrefs.SetString("RetrySceneName", SceneManager.GetActiveScene().name);
        PlayerPrefs.SetInt("NextStageIndex", SceneManager.GetActiveScene().buildIndex + 1);
        PlayerPrefs.Save();
        Debug.Log($"【クリア準備】ステージ {currentStageStageIndex} の情報を引き渡し用に保存しました。");
    }

    private void ResetUIElementTransform(GameObject targetObj)
    {
        if (targetObj == null) return;

        targetObj.transform.localScale = Vector3.one;

        RectTransform rect = targetObj.GetComponent<RectTransform>();
        if (rect != null)
        {
            Vector3 localPos = rect.localPosition;
            localPos.z = 0f;
            rect.localPosition = localPos;
        }
    }

    private void UpdateRetryStatusUI()
    {
        if (retryButtonText == null || isExitingScene) return;

        int voteCount = 0;
        if (myRetryVote) voteCount++;
        if (remoteRetryVote) voteCount++;

        retryButtonText.text = $"{voteCount}/2";
    }

    private IEnumerator AnimateStageNameRoutine()
    {
        isIntroPlaying = true;
        yield return new WaitForSecondsRealtime(0.5f);

        int displayStageNumber = currentStageStageIndex + 1;
        string baseText = $"ステージ {displayStageNumber}";
        string lText = "読み込み中";

        float duration = 3f;
        float interval = 0.3f;
        float elapsedTime = 0f;
        int dotCount = 0;

        while (elapsedTime < duration)
        {
            string dots = new string('.', dotCount);
            LoadText.text = lText + dots;

            yield return new WaitForSecondsRealtime(interval);
            elapsedTime += interval;

            dotCount = (dotCount + 1) % 4;
        }

        stageNameText.text = baseText;
        LoadText.text = lText + "...";
        yield return new WaitForSecondsRealtime(0.3f);

        stageNameText.gameObject.SetActive(false);
        LoadText.gameObject.SetActive(false);

        Image.SetActive(false);
        panel.SetActive(false);

        isIntroPlaying = false;

        Debug.Log("3秒間のアニメーションが終了したため、テキストを非表示にしました。");
    }

    private void OnDestroy()
    {
        if (menuOpenButton != null)
        {
            menuOpenButton.onClick.RemoveListener(OnMenuOpenButtonClicked);
        }
        Time.timeScale = 1f;
    }
}