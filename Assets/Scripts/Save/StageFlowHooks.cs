using UnityEngine;
using UnityEngine.SceneManagement;

public class StageFlowHooks : MonoBehaviour
{
    [SerializeField] private string stageId = "Stage1";
    [SerializeField] private string clearSceneName = "StageClearScene";
    [SerializeField] private string retireSceneName = "StageSelectScene";

    private void Start()
    {
        StageTimerManager.Instance?.StartStage(stageId);
    }

    // プレイヤー死亡時
    public void OnPlayerDied()
    {
        StageTimerManager.Instance?.AddDeath();
    }

    // ゴール到達時
    public void OnStageCleared()
    {
        StageTimerManager.Instance?.FinishStage();
        SceneManager.LoadScene(clearSceneName);
    }

    // リタイア時（計測データを破棄）
    public void OnRetire()
    {
        StageTimerManager.Instance?.DiscardTimer();
        SceneManager.LoadScene(retireSceneName);
    }
}