using System.Collections.Generic;
using System.IO;
using UnityEngine;

public class SaveManager : MonoBehaviour
{
    public static SaveManager Instance { get; private set; }

    public SaveData CurrentSaveData { get; private set; } = new SaveData();

    private string filePath;

    public struct TotalStageStats
    {
        public int totalStars;
        public float totalBestTime;
        public int totalDeathCount;
    }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);

            filePath = Path.Combine(Application.persistentDataPath, "save.json");
            LoadGame();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void SaveGame()
    {
        EnsureListsInitialized();
        string json = JsonUtility.ToJson(CurrentSaveData, true);
        File.WriteAllText(filePath, json);
        Debug.Log($"ゲームデータを保存しました: {filePath}");
    }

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
            isNewBestTime = true;
            isNewBestStars = true;
        }
        else
        {
            if (!data.isCleared)
            {
                data.isCleared = true;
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

        CurrentSaveData.totalDeathCount += safeDeaths;
        SaveGame();
    }

    public void AddTotalDeaths(int deaths, bool saveImmediately = true)
    {
        if (deaths <= 0) return;
        EnsureListsInitialized();
        CurrentSaveData.totalDeathCount += deaths;
        if (saveImmediately) SaveGame();
    }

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
            stats.totalStars += Mathf.Clamp(data.bestStars, 0, 3);
            if (data.bestClearTime > 0f) stats.totalBestTime += data.bestClearTime;
        }

        return stats;
    }

    public bool HasItem(string itemId)
    {
        EnsureListsInitialized();
        return CurrentSaveData.obtainedItemIds.Contains(itemId);
    }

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