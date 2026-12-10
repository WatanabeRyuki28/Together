using UnityEngine;
using static UnityEngine.Rendering.DebugUI;

public class VideoAreaTrigger : MonoBehaviour
{
    [Header("表示する操作説明パネル")]
    [SerializeField] public GameObject guidePanelObject;
    [SerializeField] public GameObject guidePanelObject2;


    [Header("表示or非表示")]

    [SerializeField]public bool hasExplanation = false;

    private string cha = "";

    [SerializeField] private LayerMask targetLayerFire;
    [SerializeField] private LayerMask targetLayerIce;

    private CommunicationUI controls;

    private Animator animator;
    private Animator animator2;


    int count = 0;

    private void Start()
    {
        // 起動時はパネルを非表示
        if (guidePanelObject != null) guidePanelObject.SetActive(false);

        controls = new CommunicationUI();
        animator = guidePanelObject.GetComponent<Animator>();
        animator2 = guidePanelObject2.GetComponent<Animator>();

        count = 0;  

    }

    void Update()
    {
#if UNITY_EDITOR


#endif
    }
    private void OnTriggerEnter2D(Collider2D other)
    {

        PlayerStatus playerStatus = other.GetComponent<PlayerStatus>();
        if (playerStatus == null) return; // プレイヤーでなければ何もしない


        Debug.Log("当たった");

        bool isCorrectPlayer = false;

        if (playerStatus.char_index == 0)
        {
            // 火のキャラの場合、相手のレイヤーが 「Player_Fire」 レイヤーに含まれているか判定
            if (((1 << other.gameObject.layer) & targetLayerFire) != 0)
            {
                isCorrectPlayer = true;
                Debug.Log("レイヤー判定一致: 炎プレイヤー");
            }
        }
        else
        {
            // 氷のキャラの場合、相手のレイヤーが 「Player_Ice」 レイヤーに含まれているか判定
            if (((1 << other.gameObject.layer) & targetLayerIce) != 0)
            {
                isCorrectPlayer = false;
                Debug.Log("レイヤー判定一致: 氷プレイヤー");
            }
        }

        // 正しいプレイヤーであればガイドを表示
        if (isCorrectPlayer)
        {
            // すでに表示済みなら何もしない


            ShowGuide();

            if (hasExplanation) return;
        }
        else
        {

            ShowGuide2();

            if (hasExplanation) return;
        }


    }

    private void ShowGuide()
    {
      
       if (count == 0)
       { 
            hasExplanation = true;


            // パネルを表示
            if (guidePanelObject != null) guidePanelObject.SetActive(true);

           // animator.SetBool("pushStart",true);
        }


        count++;

    }

    private void ShowGuide2()
    {

        if (count == 0)
        {
            hasExplanation = true;


            // パネルを表示
            if (guidePanelObject != null) guidePanelObject2.SetActive(true);

            // animator.SetBool("pushStart",true);
        }


        count++;

    }


}




