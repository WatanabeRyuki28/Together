using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class StageManager : MonoBehaviour
{
    [SerializeField] private RectTransform[] stageButtons;
    [SerializeField] private RectTransform homeButton;

    [Header("ホストの選択枠（カーソル画像や太枠）")]
    [SerializeField] private RectTransform selectionCursor;

    [Header("SE（効果音）設定")]
    [SerializeField] private AudioSource seAudioSource;
    [SerializeField] private AudioClip cursorMoveClip;
    [SerializeField] private AudioClip submitClip;
    [SerializeField][Range(0f, 1f)] private float seVolume = 1f;

    [Header("アイテム・星表示用の設定")]
    [SerializeField] private SpriteRenderer[] itemIcons;

    [SerializeField] private Sprite obtainedStarSprite;
    [SerializeField] private Sprite missingStarSprite;

    private const string StarObjectName = "StarItem";
    private const string ItemIdPrefix = "Stage_";

    private int currentStageIndex = 0;     // 0〜9: ステージ1〜10
    private bool isHomeSelected = false;    // true: ホームへもどるを選択中
    private int maxUnlockedStageIndex = 0; // 解放されている最大ステージ（0 = Stage1のみ）

    [SerializeField] private GameObject[] offPanel;
    [SerializeField] private Color lockedColor = new Color(0.3f, 0.3f, 0.3f, 1f);
    [SerializeField] private GameObject gestPanel;

    [Header("デバッグ用（開発時のみ全ステージ解放などにする場合）")]
    [SerializeField] private bool debugUnlockAll = false;
    [SerializeField] private int debugUnlockedStageIndex = 0;

    private CommunicationUI controls;

    void Awake()
    {
        controls = new CommunicationUI();
        EnsureAudioSource();
    }

    void OnEnable()
    {
        if (controls != null) controls.StageSelect.Enable();

        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnStageSelected += HandleRemoteStageMessage;
        }
    }

    void OnDisable()
    {
        if (controls != null) controls.StageSelect.Disable();

        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnStageSelected -= HandleRemoteStageMessage;
        }
    }

    void Start()
    {
        // ステージ選択画面に戻った時点で未確定の計測を破棄
        StageTimerManager.Instance?.DiscardTimer();

        CheckHost();

        if (SaveManager.Instance != null)
        {
            SaveManager.Instance.LoadGame();
        }

        // ★ stageResults のクリア済み数から解放ステージ数を計算・確定
        int clearedCount = GetClearedStageCountFromSave();
        int unlockedFromSave = Mathf.Clamp(clearedCount, 0, Mathf.Max(0, stageButtons.Length - 1));

        if (debugUnlockAll)
        {
            maxUnlockedStageIndex = Mathf.Max(0, stageButtons.Length - 1);
        }
        else
        {
            int clampedDebug = Mathf.Clamp(debugUnlockedStageIndex, 0, Mathf.Max(0, stageButtons.Length - 1));
            maxUnlockedStageIndex = Mathf.Max(unlockedFromSave, clampedDebug);
        }

        currentStageIndex = 0; // 初期位置は Stage 1
        isHomeSelected = false;

        UpdateCursorPosition();
        UpdateItemIconsDisplay();

        if (IsHost())
        {
            SendStageSelectNotification(currentStageIndex, false);
        }
    }

    void Update()
    {
        if (!IsHost()) return;

        bool isMoved = false;

        if (isHomeSelected)
        {
            if (controls.StageSelect.Down.triggered)
            {
                isHomeSelected = false;
                currentStageIndex = 0;
                isMoved = true;
            }
        }
        else
        {
            // 横移動（右）
            if (controls.StageSelect.Right.triggered)
            {
                int nextIndex = currentStageIndex + 1;
                if (nextIndex >= stageButtons.Length) nextIndex = 0;

                if (IsStageUnlocked(nextIndex))
                {
                    currentStageIndex = nextIndex;
                    isMoved = true;
                }
            }
            // 横移動（左）
            else if (controls.StageSelect.Left.triggered)
            {
                int nextIndex = currentStageIndex;
                for (int step = 0; step < stageButtons.Length; step++)
                {
                    nextIndex--;
                    if (nextIndex < 0) nextIndex = stageButtons.Length - 1;

                    if (IsStageUnlocked(nextIndex))
                    {
                        currentStageIndex = nextIndex;
                        isMoved = true;
                        break;
                    }
                }
            }
            // 縦移動（上）
            else if (controls.StageSelect.Up.triggered)
            {
                if (currentStageIndex < 5)
                {
                    isHomeSelected = true;
                    isMoved = true;
                }
                else
                {
                    int nextIndex = currentStageIndex - 5;
                    if (IsStageUnlocked(nextIndex))
                    {
                        currentStageIndex = nextIndex;
                        isMoved = true;
                    }
                }
            }
            // 縦移動（下）
            else if (controls.StageSelect.Down.triggered)
            {
                if (currentStageIndex < 5)
                {
                    int nextIndex = currentStageIndex + 5;
                    if (nextIndex < stageButtons.Length && IsStageUnlocked(nextIndex))
                    {
                        currentStageIndex = nextIndex;
                        isMoved = true;
                    }
                }
            }
        }

        if (isMoved)
        {
            PlaySound(cursorMoveClip);
            UpdateCursorPosition();
            int sendIndex = isHomeSelected ? -1 : currentStageIndex;
            SendStageSelectNotification(sendIndex, false);
        }

        if (controls.StageSelect.Submit.triggered)
        {
            ConfirmStageSelection();
        }
    }

    private void EnsureAudioSource()
    {
        if (seAudioSource == null)
        {
            seAudioSource = GetComponent<AudioSource>();
            if (seAudioSource == null)
            {
                seAudioSource = gameObject.AddComponent<AudioSource>();
            }
        }

        seAudioSource.playOnAwake = false;
    }

    private void PlaySound(AudioClip clip)
    {
        if (clip == null) return;
        EnsureAudioSource();
        seAudioSource.PlayOneShot(clip, seVolume);
    }

    private bool IsStageUnlocked(int index)
    {
        return index >= 0 && index <= maxUnlockedStageIndex;
    }

    private int GetClearedStageCountFromSave()
    {
        var save = SaveManager.Instance?.CurrentSaveData;
        if (save == null || save.stageResults == null) return 0;

        int count = 0;
        foreach (var r in save.stageResults)
        {
            if (r != null && r.isCleared) count++;
        }
        return count;
    }

    public static void ClearStage(int clearedStageIndex)
    {
        if (SaveManager.Instance == null) return;

        string stageId = "Stage" + (clearedStageIndex + 1);
        var existing = SaveManager.Instance.GetStageResult(stageId);
        if (existing == null || !existing.isCleared)
        {
            SaveManager.Instance.RecordStageResult(stageId, 0f, 1, 0, out _, out _);
            Debug.Log($"ステージ {clearedStageIndex + 1} をクリア記録しました。");
        }
    }

    void UpdateCursorPosition()
    {
        if (selectionCursor == null) return;

        selectionCursor.gameObject.SetActive(true);

        if (isHomeSelected)
        {
            selectionCursor.sizeDelta = new Vector2(320f, 125f);
            if (homeButton != null) selectionCursor.position = homeButton.position;
        }
        else
        {
            if (stageButtons != null && currentStageIndex >= 0 && currentStageIndex < stageButtons.Length)
            {
                selectionCursor.sizeDelta = new Vector2(280f, 340f);
                selectionCursor.position = stageButtons[currentStageIndex].position;
            }
        }
    }

    private void UpdateItemIconsDisplay()
    {
        if (stageButtons == null) return;

        itemIcons = new SpriteRenderer[stageButtons.Length];

        for (int i = 0; i < stageButtons.Length; i++)
        {
            if (stageButtons[i] == null) continue;

            bool isUnlocked = IsStageUnlocked(i);

            if (offPanel != null && i < offPanel.Length && offPanel[i] != null)
            {
                offPanel[i].SetActive(!isUnlocked);
            }

            Transform starTransform = stageButtons[i].Find(StarObjectName) ?? FindChildRecursive(stageButtons[i], StarObjectName);

            if (starTransform != null && starTransform.TryGetComponent<SpriteRenderer>(out SpriteRenderer starRenderer))
            {
                itemIcons[i] = starRenderer;
                starRenderer.enabled = true;

                string targetItemId = ItemIdPrefix + i;
                string stageId = "Stage" + (i + 1);
                var result = SaveManager.Instance?.GetStageResult(stageId);

                bool hasItem = SaveManager.Instance != null && SaveManager.Instance.HasItem(targetItemId);
                bool hasStars = result != null && result.bestStars > 0;

                if (!isUnlocked)
                {
                    if (missingStarSprite != null) starRenderer.sprite = missingStarSprite;
                }
                else if (hasItem || hasStars)
                {
                    if (obtainedStarSprite != null) starRenderer.sprite = obtainedStarSprite;
                }
                else
                {
                    if (missingStarSprite != null) starRenderer.sprite = missingStarSprite;
                }
                starRenderer.color = Color.white;
            }
        }
    }

    private Transform FindChildRecursive(Transform parent, string name)
    {
        foreach (Transform child in parent)
        {
            if (child.name == name) return child;
            Transform result = FindChildRecursive(child, name);
            if (result != null) return result;
        }
        return null;
    }

    public void ConfirmStageSelection()
    {
        if (!IsHost()) return;

        if (isHomeSelected)
        {
            PlaySound(submitClip);
            Debug.Log("【ホスト】ホームへもどるを選択しました。");
            SendStageSelectNotification(currentStageIndex, true);
            LoadHomeScene();
        }
        else
        {
            if (!IsStageUnlocked(currentStageIndex)) return;

            PlaySound(submitClip);
            Debug.Log($"【ホスト】ステージ {currentStageIndex + 1} で決定しました。");
            SendStageSelectNotification(currentStageIndex, true);
            LoadTargetScene(currentStageIndex);
        }
    }

    #region 送信
    public void SendStageSelectNotification(int stageIndex, bool isReady)
    {
        NetworkManager.Instance.SendStageSelect(stageIndex, isReady);
    }
    #endregion

    #region 受信
    public void HandleRemoteStageMessage(NetMessage stageData)
    {
        if (stageData == null) return;

        if (stageData.type == "stage_select" && stageData.name_id != NetworkManager.Instance.myPlayerId)
        {
            Debug.Log($"<color=cyan>【受信】ステージ同期データ受取: index={stageData.stage_index}, is_ready={stageData.is_ready}</color>");

            if (!stageData.is_ready)
            {
                if (stageData.stage_index == -1)
                {
                    isHomeSelected = true;
                }
                else
                {
                    isHomeSelected = false;
                    currentStageIndex = stageData.stage_index;
                }
                UpdateCursorPosition();
            }
            else
            {
                Debug.Log($"<color=magenta>【受信】ホストがステージ決定！ index={stageData.stage_index} に移行します</color>");

                if (stageData.stage_index == -1)
                {
                    LoadHomeScene();
                }
                else
                {
                    LoadTargetScene(stageData.stage_index);
                }
            }
        }
    }
    #endregion

    private void LoadHomeScene()
    {
        if (controls != null) controls.StageSelect.Disable();
        StageTimerManager.Instance?.DiscardTimer();
        NetworkManager.Instance.DeleteData();
        SceneManager.LoadScene("SecondScene");
    }

    private void LoadTargetScene(int stageIndex)
    {
        if (controls != null) controls.StageSelect.Disable();

        string stageId = "Stage" + (stageIndex + 1);
        StageTimerManager.Instance?.StartStage(stageId);
        SceneManager.LoadScene(stageId);
    }

    private bool IsHost() => NetworkManager.Instance != null && NetworkManager.Instance.myPlayerIndex == 0;

    private void CheckHost()
    {
        if (NetworkManager.Instance == null) return;

        if (IsHost())
        {
            if (gestPanel != null) gestPanel.SetActive(false);
            Debug.Log("あなたはホストです。キーボードでステージ選択が可能です。");
        }
        else
        {
            if (gestPanel != null) gestPanel.SetActive(true);
            Debug.Log("あなたはゲストです。ホストのカーソル同期を待機しています。");
        }
    }
}