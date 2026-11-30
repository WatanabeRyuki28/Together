using UnityEngine;

public class FireBarBall : MonoBehaviour
{
    [Header("自転設定")]
    [Tooltip("火の玉自身の回転速度（度/秒、マイナスで逆回転）")]
    [SerializeField] private float selfRotationSpeed = 180f;

    private int damage = 999;

    public void Initialize(int damageAmount)
    {
        damage = damageAmount;
    }

    private void Update()
    {
        // 火の玉自体をZ軸中心に回転させる
        transform.Rotate(0f, 0f, selfRotationSpeed * Time.deltaTime);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        HandleHit(collision);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        HandleHit(collision.collider);
    }

    private void HandleHit(Collider2D col)
    {
        PlayerController player = col.GetComponent<PlayerController>();
        if (player != null)
        {
            player.TakeDamage(damage);
            return;
        }

        PushableBox box = col.GetComponent<PushableBox>();
        if (box != null)
        {
            box.SetStatus(StatusCondition.Burning);
        }
    }
}