using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using TMPro;
using TMP_Ruby;

public class Explanation : MonoBehaviour
{
    [Serializable]
    public struct PageData
    {
        [TextArea] public string titleText;       // タイトル
        public float titleFontSize;               // 0以下なら変更しない

        [TextArea(3, 6)] public string descriptionText; // 説明文
        public bool fixedLineHeight;              // このページで行間を固定するか

        public string pageLabel;                  // ページ表記
        public Sprite previewSprite;              // 画像を使う場合
        public VideoClip previewVideo;            // 動画を使う場合
    }

    [Header("ルビ対応テキスト参照（TextMeshProRuby）")]
    [SerializeField] private TextMeshProRuby titleRuby;
    [SerializeField] private TextMeshProRuby descriptionRuby;

    [Header("通常TMP参照（ルビ不要な項目やフォールバック用）")]
    [SerializeField] private TMP_Text pageLabelTMP;

    [Header("メディア参照")]
    /*[SerializeField] private Image previewImage;*/
    [SerializeField] private VideoPlayer videoPlayer;

    [Header("ページデータ一覧")]
    [SerializeField] private PageData[] pages;

    [Header("ページ移動の挙動")]
    [SerializeField] private bool loopPages = true; // true: 端でループ / false: 端で止める

    private CommunicationUI controls;
    private int currentPageIndex = 0;

    private void Awake()
    {
        controls = new CommunicationUI();
    }

    private void OnEnable()
    {
        if (controls != null)
        {
            controls.Explanation.Enable();
        }

        currentPageIndex = 0;
        RefreshPageUI();
    }

    private void OnDisable()
    {
        if (controls != null)
        {
            controls.Explanation.Disable();
        }
    }

    private void Update()
    {
        if (controls == null || !controls.Explanation.enabled) return;

        // 次のページ（After / RB）
        if (controls.Explanation.After.triggered)
        {
            NextPage();
        }

        // 前のページ（Previous / LB）
        if (controls.Explanation.Previous.triggered)
        {
            PreviousPage();
        }

        // 閉じる（Submit / ボタンサウス）
        if (controls.Explanation.Submit.triggered)
        {
            Debug.Log("[Explanation] Submit triggered -> CloseExplanation()");
            if (StageMenuManager.Instance != null)
            {
                StageMenuManager.Instance.CloseExplanation();
            }
        }
    }

    public void NextPage()
    {
        if (pages == null || pages.Length == 0) return;

        if (currentPageIndex + 1 < pages.Length)
        {
            currentPageIndex++;
        }
        else if (loopPages)
        {
            currentPageIndex = 0;
        }

        RefreshPageUI();
    }

    public void PreviousPage()
    {
        if (pages == null || pages.Length == 0) return;

        if (currentPageIndex - 1 >= 0)
        {
            currentPageIndex--;
        }
        else if (loopPages)
        {
            currentPageIndex = pages.Length - 1;
        }

        RefreshPageUI();
    }

    private void RefreshPageUI()
    {
        if (pages == null || pages.Length == 0) return;

        currentPageIndex = Mathf.Clamp(currentPageIndex, 0, pages.Length - 1);
        PageData data = pages[currentPageIndex];

        // タイトル更新
        if (titleRuby != null)
        {
            TMP_Text rubyTmp = titleRuby.GetComponent<TMP_Text>();
            if (rubyTmp != null && data.titleFontSize > 0f)
            {
                rubyTmp.fontSize = data.titleFontSize;
            }
            titleRuby.Text = data.titleText;
        }

        // 説明文更新
        if (descriptionRuby != null)
        {
            descriptionRuby.FixedLineHeight = data.fixedLineHeight;
            descriptionRuby.Text = data.descriptionText;
        }


        // ページ番号更新
        if (pageLabelTMP != null)
        {
            pageLabelTMP.text = !string.IsNullOrEmpty(data.pageLabel)
                ? data.pageLabel
                : $"{currentPageIndex + 1}/{pages.Length}";
        }
        /*
        // 画像更新
        if (previewImage != null && data.previewSprite != null)
        {
            previewImage.sprite = data.previewSprite;
        }*/

        // 動画更新
        if (videoPlayer != null && data.previewVideo != null)
        {
            videoPlayer.Stop();
            videoPlayer.clip = data.previewVideo;
            videoPlayer.Play();
        }
    }
}