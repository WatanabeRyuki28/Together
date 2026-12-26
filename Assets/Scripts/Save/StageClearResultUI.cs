using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class StageClearResultUI : MonoBehaviour
{
    [Header("今回の結果")]
    [SerializeField] private Text currentTimeText;
    [SerializeField] private Text currentStarsText;
    [SerializeField] private Text currentDeathsText;

    [Header("総合結果（最後に表示）")]
    [SerializeField] private GameObject totalSummaryPanel;
    [SerializeField] private Text totalSummaryText;
    [SerializeField] private float summaryDelaySeconds = 1.0f;
    [SerializeField] private int maxPossibleStars = 15;

    [Header("星判定の基準（秒）")]
    [SerializeField] private float threeStarTime = 30f;
    [SerializeField] private float twoStarTime = 60f;

    [Header("遷移先シーン名")]
    [SerializeField] private string nextSceneName = "StageSelectScene";

    private string lastStageId = "";

    private void Start()
    {
        if (totalSummaryPanel != null)
            totalSummaryPanel.SetActive(false);

        var timer = StageTimerManager.Instance;
        if (timer == null || string.IsNullOrEmpty(timer.CurrentStageId))
        {
            Debug.LogWarning("StageTimerManager に計測データがありません。");
            return;
        }

        lastStageId = timer.CurrentStageId;
        float clearTime = timer.ElapsedTime;
        int deaths = timer.DeathCount;
        int stars = CalculateStars(clearTime, deaths);

        bool newTime = false;
        bool newStars = false;

        if (SaveManager.Instance != null)
        {
            SaveManager.Instance.RecordStageResult(
                lastStageId,
                clearTime,
                stars,
                deaths,
                out newTime,
                out newStars
            );
        }

        if (currentTimeText != null)
            currentTimeText.text = $"クリアタイム: {FormatTime(clearTime)}" + (newTime ? " NEW!" : "");
        if (currentStarsText != null)
            currentStarsText.text = $"獲得星数: ★{stars}" + (newStars ? " NEW!" : "");
        if (currentDeathsText != null)
            currentDeathsText.text = $"死んだ回数: {deaths}回";

        Invoke(nameof(ShowTotalSummary), summaryDelaySeconds);
    }

    public void ShowTotalSummary()
    {
        if (SaveManager.Instance == null) return;

        var total = SaveManager.Instance.GetTotalStats();

        if (totalSummaryPanel != null)
            totalSummaryPanel.SetActive(true);

        if (totalSummaryText != null)
        {
            totalSummaryText.text =
                $"【総合結果】\n" +
                $"クリア数: {total.clearedStageCount}\n" +
                $"累計ベストタイム: {FormatTime(total.totalBestTime)}\n" +
                $"累計獲得星数: ★{total.totalStars} / {maxPossibleStars}\n" +
                $"累計死んだ回数: {total.totalDeathCount}回";
        }
    }

    public void OnNextButtonClicked()
    {
        StageTimerManager.Instance?.DiscardTimer();
        SceneManager.LoadScene(nextSceneName);
    }

    public void OnRetryButtonClicked()
    {
        if (string.IsNullOrEmpty(lastStageId))
        {
            OnNextButtonClicked();
            return;
        }

        StageTimerManager.Instance?.StartStage(lastStageId);
        SceneManager.LoadScene(lastStageId);
    }

    private int CalculateStars(float time, int deaths)
    {
        if (deaths == 0 && time <= threeStarTime) return 3;
        if (time <= twoStarTime) return 2;
        return 1;
    }

    private string FormatTime(float seconds)
    {
        int minutes = Mathf.FloorToInt(seconds / 60f);
        float sec = seconds % 60f;
        return $"{minutes:00}:{sec:00.00}";
    }
}