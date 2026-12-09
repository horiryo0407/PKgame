using UnityEngine;

public class ShooterKick : MonoBehaviour
{
    [SerializeField] private Animator animator;

    private bool hasKicked = false;

    void Reset()
    {
        animator = GetComponentInChildren<Animator>();
    }

    void OnEnable()
    {
        hasKicked = false;
    }

    public void TriggerKick()
    {
        if (hasKicked) return;

        hasKicked = true;

        if (animator != null)
        {
            animator.SetTrigger("Kick");
        }
    }

    public void ResetKick()
    {
        hasKicked = false;

        if (animator != null)
        {
            animator.ResetTrigger("Kick");
        }
    }
}