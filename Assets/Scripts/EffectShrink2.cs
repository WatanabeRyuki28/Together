using UnityEngine;

public class EffectShrink2 : MonoBehaviour
{
    private float duration = 1.5f; // エフェクトが消えるまでの時間（StarItem側のDestroy時間と合わせる）
    private Vector3 startScale;
    private float elapsed = 0f;

    void Start()
    {
        // 生成されたときの大きさを基準にする
        startScale = transform.localScale;
    }

    void Update()
    {
        elapsed += Time.deltaTime;
        float t = elapsed / duration;

        
        if (elapsed > duration) Destroy(gameObject);
    }
}
