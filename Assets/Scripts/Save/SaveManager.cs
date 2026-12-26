using System.Collections.Generic;
using System.IO;
using UnityEngine;

public class SaveManager : MonoBehaviour
{
    public static SaveManager Instance { get; private set; }

    // 現在のセーブデータ構造のインスタンス
    public SaveData CurrentSaveData { get; private set; } = new SaveData();

    private string filePath;

    [SerializeField] private int stageClearCount = 0;

    public int StageClearCount => stageClearCount;

    public struct TotalStageStats
    {
        public int clearedStageCount;
        public int totalStars;
        public float totalBestTime;
        public int totalDeathCount;
    }

    public void SetStageClearCount(int count)
    {
        EnsureListsInitialized();
        stageClearCount = Mathf.Max(0, count);
        CurrentSaveData.stageClearCount = stageClearCount;
        SaveGame();
    }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject); // シーン遷移しても壊さない

            filePath = Path.Combine(Application.persistentDataPath, "save.json");
            LoadGame();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    // ゲーム状態をJSONファイルに保存
    public void SaveGame()
    {
        EnsureListsInitialized();
        string json = JsonUtility.ToJson(CurrentSaveData, true);
        File.WriteAllText(filePath, json);
        Debug.Log($"ゲームデータを保存しました: {filePath}");
    }

    // JSONファイルからゲーム状態を読み込み
    public void LoadGame()
    {
        if (File.Exists(filePath))
        {
            string json = File.ReadAllText(filePath);
            CurrentSaveData = JsonUtility.FromJson<SaveData>(json) ?? new SaveData();
            Debug.Log("ゲームデータをロードしました。");
        }
        else
        {
            CurrentSaveData = new SaveData();
            Debug.Log("セーブファイルが見つからないため、新規データを作成しました。");
        }

        EnsureListsInitialized();
        stageClearCount = CurrentSaveData.stageClearCount;
    }

    private void EnsureListsInitialized()
    {
        if (CurrentSaveData == null)
            CurrentSaveData = new SaveData();

        if (CurrentSaveData.obtainedItemIds == null)
            CurrentSaveData.obtainedItemIds = new List<string>();

        if (CurrentSaveData.stageResults == null)
            CurrentSaveData.stageResults = new List<StageResultData>();
    }

    // -------------------------------------------------------------
    // ステージ記録の取得・保存・更新（星・クリアタイム・死亡回数）
    // -------------------------------------------------------------
    public StageResultData GetStageResult(string stageId)
    {
        EnsureListsInitialized();
        return CurrentSaveData.stageResults.Find(r => r.stageId == stageId);
    }

    public void RecordStageResult(
        string stageId,
        float clearTime,
        int stars,
        int deathCount,
        out bool isNewBestTime,
        out bool isNewBestStars)
    {
        EnsureListsInitialized();

        isNewBestTime = false;
        isNewBestStars = false;

        int clampedStars = Mathf.Clamp(stars, 0, 3);
        float safeTime = Mathf.Max(0f, clearTime);
        int safeDeaths = Mathf.Max(0, deathCount);

        StageResultData data = GetStageResult(stageId);

        if (data == null)
        {
            data = new StageResultData
            {
                stageId = stageId,
                isCleared = true,
                bestClearTime = safeTime,
                bestStars = clampedStars,
                bestDeathCount = safeDeaths
            };
            CurrentSaveData.stageResults.Add(data);
            CurrentSaveData.stageClearCount++;
            isNewBestTime = true;
            isNewBestStars = true;
        }
        else
        {
            if (!data.isCleared)
            {
                data.isCleared = true;
                CurrentSaveData.stageClearCount++;
                data.bestDeathCount = safeDeaths;
            }
            else if (safeDeaths < data.bestDeathCount)
            {
                data.bestDeathCount = safeDeaths;
            }

            if (data.bestClearTime <= 0f || safeTime < data.bestClearTime)
            {
                data.bestClearTime = safeTime;
                isNewBestTime = true;
            }

            if (clampedStars > data.bestStars)
            {
                data.bestStars = clampedStars;
                isNewBestStars = true;
            }
        }

        // クリア確定分のみ累計死亡回数へ加算（リタイア時は破棄される想定）
        CurrentSaveData.totalDeathCount += safeDeaths;
        stageClearCount = CurrentSaveData.stageClearCount;

        SaveGame();
    }

    /// <summary>
    /// リタイア時に途中までの死亡数だけを累計に残したい場合の任意メソッド
    /// </summary>
    public void AddTotalDeaths(int deaths, bool saveImmediately = true)
    {
        if (deaths <= 0) return;
        EnsureListsInitialized();
        CurrentSaveData.totalDeathCount += deaths;
        if (saveImmediately) SaveGame();
    }

    /// <summary>
    /// クリアシーンの最後に表示する総合結果を集計
    /// </summary>
    public TotalStageStats GetTotalStats()
    {
        EnsureListsInitialized();

        TotalStageStats stats = new TotalStageStats
        {
            totalDeathCount = CurrentSaveData.totalDeathCount
        };

        foreach (StageResultData data in CurrentSaveData.stageResults)
        {
            if (data == null) continue;
            if (data.isCleared) stats.clearedStageCount++;
            stats.totalStars += Mathf.Clamp(data.bestStars, 0, 3);
            if (data.bestClearTime > 0f) stats.totalBestTime += data.bestClearTime;
        }

        return stats;
    }

    // 特定のアイテムを持っているかチェックする便利な関数
    public bool HasItem(string itemId)
    {
        EnsureListsInitialized();
        return CurrentSaveData.obtainedItemIds.Contains(itemId);
    }

    // アイテムIDをセーブデータに追加する関数
    public void AddItem(string itemId)
    {
        EnsureListsInitialized();

        if (!CurrentSaveData.obtainedItemIds.Contains(itemId))
        {
            CurrentSaveData.obtainedItemIds.Add(itemId);
            SaveGame();
            Debug.Log($"セーブデータにアイテムを追加しました: {itemId}");
        }
    }

    public void ResetSaveData()
    {
        CurrentSaveData = new SaveData();
        stageClearCount = 0;

        try
        {
            if (File.Exists(filePath))
            {
                File.SetAttributes(filePath, FileAttributes.Normal);
                File.Delete(filePath);
                Debug.Log($"セーブファイルを削除し、初期化しました: {filePath}");
            }
            else
            {
                Debug.Log("セーブファイルが存在しないため、メモリ内のみ初期化しました。");
            }
        }
        catch (System.UnauthorizedAccessException ex)
        {
            Debug.LogWarning($"セーブファイルの削除権限がありませんでした（{filePath}）: {ex.Message}");
        }
        catch (System.IO.IOException ex)
        {
            Debug.LogWarning($"セーブファイルの削除中にI/Oエラーが発生しました: {ex.Message}");
        }
    }
}