using System.Collections.Generic;

[System.Serializable]
public class StageResultData
{
    public string stageId;
    public bool isCleared = false;
    public float bestClearTime = 0f; // ベストクリアタイム（秒）
    public int bestStars = 0;        // ベスト星数（0〜3）
    public int bestDeathCount = 0;   // 最小死亡回数（任意：表示したい場合）
}

[System.Serializable]
public class SaveData
{
    public List<string> obtainedItemIds = new List<string>();
    public int stageClearCount = 0;
    public int totalDeathCount = 0; // 累計死亡回数（総合結果用）
    public List<StageResultData> stageResults = new List<StageResultData>();
}