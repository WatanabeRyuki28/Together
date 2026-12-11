using UnityEngine;

public class VideoAreaTrigger : MonoBehaviour
{
    [Header("表示する操作説明パネル")]
    [SerializeField] private GameObject guidePanelObject;
    [SerializeField] private GameObject guidePanelObject2;

    [Header("表示済みフラグ")]
    [SerializeField] public bool hasExplanation = false;

    [Header("判定対象レイヤー")]
    [SerializeField] private LayerMask targetLayerFire;
    [SerializeField] private LayerMask targetLayerIce;

    private Animator animator;
    private Animator animator2;

    private void Start()
    {
        // 起動時は両方のパネルを非表示にする
        if (guidePanelObject != null)
        {
            guidePanelObject.SetActive(false);
            animator = guidePanelObject.GetComponent<Animator>();
        }

        if (guidePanelObject2 != null)
        {
            guidePanelObject2.SetActive(false);
            animator2 = guidePanelObject2.GetComponent<Animator>();
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        // すでに表示済みなら何もしない
        if (hasExplanation) return;

        PlayerStatus playerStatus = other.GetComponent<PlayerStatus>();
        if (playerStatus == null) return;

        Debug.Log($"当たった: {other.name} / char_index={playerStatus.char_index}");

        bool isCorrectPlayer = false;

        if (playerStatus.char_index == 0)
        {
            // 火キャラ：相手のレイヤーが targetLayerFire に含まれるか判定
            if (((1 << other.gameObject.layer) & targetLayerFire) != 0)
            {
                isCorrectPlayer = true;
                Debug.Log("レイヤー判定一致: 炎プレイヤー");
            }
        }
        else
        {
            // 氷キャラ：相手のレイヤーが targetLayerIce に含まれるか判定
            if (((1 << other.gameObject.layer) & targetLayerIce) != 0)
            {
                isCorrectPlayer = true; // ← ここを false から true に修正
                Debug.Log("レイヤー判定一致: 氷プレイヤー");
            }
        }

        if (isCorrectPlayer)
        {
            ShowGuide();
        }
        else
        {
            ShowGuide2();
        }
    }

    private void ShowGuide()
    {
        hasExplanation = true;

        if (guidePanelObject != null)
        {
            guidePanelObject.SetActive(true);
        }

        // アニメーションを使う場合は有効化
        // if (animator != null) animator.SetBool("pushStart", true);
    }

    private void ShowGuide2()
    {
        hasExplanation = true;

        if (guidePanelObject2 != null)
        {
            guidePanelObject2.SetActive(true);
        }

        // アニメーションを使う場合は有効化
        // if (animator2 != null) animator2.SetBool("pushStart", true);
    }
}