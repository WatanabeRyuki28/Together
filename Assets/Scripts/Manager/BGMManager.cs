using UnityEngine;
using UnityEngine.SceneManagement;

public class BGMManager : MonoBehaviour
{
    public static BGMManager Instance { get; private set; }

    [SerializeField] private AudioSource audioSource;

    [Header("BGM素材")]
    [SerializeField] private AudioClip titleBgm; // TitleBGMをセット
    [SerializeField] private AudioClip gameBgm;  // GameBGMをセット

    [Header("TitleBGMを鳴らすシーン名")]
    [SerializeField] private string[] titleBgmScenes = { "SecondScene", "CharacterSelectScene", "StageSelectScene" };

    private string lastSceneName = "";

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            if (audioSource != null)
            {
                audioSource.Stop();
            }
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
        }

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void Start()
    {
        string activeScene = SceneManager.GetActiveScene().name;
        lastSceneName = activeScene;
        TryPlayBGM(activeScene, forceRestart: false);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // 同じシーン名で重複発火するのを防ぎつつ、シーン切り替わり時は一度音を止める
        bool isNewScene = scene.name != lastSceneName;
        lastSceneName = scene.name;
        TryPlayBGM(scene.name, forceRestart: isNewScene);
    }

    private void TryPlayBGM(string sceneName, bool forceRestart)
    {
        if (IsTitleBgmScene(sceneName))
        {
            PlayClip(titleBgm, forceRestart);
        }
        else
        {
            PlayClip(gameBgm, forceRestart);
        }
    }

    private void PlayClip(AudioClip clip, bool forceRestart)
    {
        if (clip == null || audioSource == null) return;

        // シーンが変わったタイミングで毎回一度音を止める
        if (forceRestart)
        {
            audioSource.Stop();
        }
        else if (audioSource.isPlaying && audioSource.clip == clip)
        {
            return;
        }

        audioSource.clip = clip;
        audioSource.loop = true;
        audioSource.Play();
    }

    private bool IsTitleBgmScene(string sceneName)
    {
        foreach (string name in titleBgmScenes)
        {
            if (sceneName == name) return true;
        }
        return false;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }
    }
}