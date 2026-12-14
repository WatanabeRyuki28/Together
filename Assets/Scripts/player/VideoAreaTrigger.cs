using UnityEngine;

public class VideoAreaTrigger : MonoBehaviour
{
    [Header("表示する操作説明パネル")]
    [SerializeField] private GameObject guidePanelObject;  // 火キャラ用など
    [SerializeField] private GameObject guidePanelObject2; // 氷キャラ用など

    [Header("表示済みフラグ")]
    [SerializeField] public bool hasExplanation = false;

    [Header("判定対象レイヤー（任意で制限する場合）")]
    [SerializeField] private LayerMask targetLayerFire;
    [SerializeField] private LayerMask targetLayerIce;
    [SerializeField] private bool checkLayerMask = false;

    [Header("ローカルプレイヤーのみ反応させるか")]
    [SerializeField] private bool onlyLocalPlayer = true;

    private Animator animator;
    private Animator animator2;

    private void Start()
    {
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
        if (hasExplanation) return;

        PlayerStatus playerStatus = other.GetComponentInParent<PlayerStatus>();
        if (playerStatus == null) return;

        if (onlyLocalPlayer)
        {
            PlayerController pc = other.GetComponentInParent<PlayerController>();
            if (pc != null && !pc.IsLocalPlayer) return;
        }

        int layer = playerStatus.gameObject.layer;
        Debug.Log($"[VideoAreaTrigger] 当たった: {playerStatus.name} / layer={LayerMask.LayerToName(layer)} / char_index={playerStatus.char_index}");

        if (playerStatus.char_index == 0)
        {
            if (!checkLayerMask || ((1 << layer) & targetLayerFire) != 0)
            {
                ShowGuide();
            }
        }
        else if (playerStatus.char_index == 1)
        {
            if (!checkLayerMask || ((1 << layer) & targetLayerIce) != 0)
            {
                ShowGuide2();
            }
        }
    }

    private void ShowGuide()
    {
        hasExplanation = true;

        if (guidePanelObject != null)
        {
            guidePanelObject.SetActive(true);
        }
    }

    private void ShowGuide2()
    {
        hasExplanation = true;

        if (guidePanelObject2 != null)
        {
            guidePanelObject2.SetActive(true);
        }
    }
}