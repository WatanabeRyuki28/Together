using UnityEngine;

public class StageTimerManager : MonoBehaviour
{
    public static StageTimerManager Instance { get; private set; }

    public string CurrentStageId { get; private set; } = "";
    public float ElapsedTime { get; private set; } = 0f;
    public int DeathCount { get; private set; } = 0;
    public bool IsRunning { get; private set; } = false;

    public void StartStage(string stageId)
    {
        CurrentStageId = stageId;
        ElapsedTime = 0f;
        DeathCount = 0;
        IsRunning = true;
    }

    /// <summary>
    /// ƒvƒŒƒCƒ„[‚ª€–S‚µ‚½‚Æ‚«‚ÉŒÄ‚Ô
    /// </summary>
    public void AddDeath()
    {
        DeathCount++;
    }

    public float FinishStage()
    {
        IsRunning = false;
        return ElapsedTime;
    }

    public void DiscardTimer()
    {
        IsRunning = false;
        ElapsedTime = 0f;
        DeathCount = 0;
        CurrentStageId = "";
    }
}