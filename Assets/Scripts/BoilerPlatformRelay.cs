using UnityEngine;

public class BoilerPlatformRelay : MonoBehaviour
{
    [SerializeField] private BoilerGimmick gimmick;

    private void Awake()
    {
        if (gimmick == null)
        {
            gimmick = GetComponentInParent<BoilerGimmick>();
        }

        if (gimmick == null)
        {
            Debug.LogError($"[Relay] BoilerGimmick ‚ªŒ©‚Â‚©‚è‚Ü‚¹‚ñ: {gameObject.name}");
        }
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        Debug.Log($"[Relay] Enter ”­‰Î: gimmick={(gimmick != null ? gimmick.name : "NULL")}, other={collision.collider.name}");
        if (gimmick != null)
        {
            gimmick.NotifyBoxCollision(collision);
        }
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        if (gimmick != null)
        {
            gimmick.NotifyBoxCollision(collision);
        }
    }

    private void OnCollisionExit2D(Collision2D collision)
    {
        if (gimmick != null)
        {
            gimmick.NotifyBoxExit(collision);
        }
    }
}