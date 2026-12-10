using UnityEngine;

public class BallHold : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [SerializeField] private Transform ball;
    [SerializeField] private HumanBodyBones handBone = HumanBodyBones.RightHand;
    [SerializeField] private Vector3 offset = new Vector3(0f, 0.05f, 0.1f);

    private Transform hand;
    private Rigidbody ballRb;
    private bool holding = false;

    void Awake()
    {
        hand = animator.GetBoneTransform(handBone);

        ballRb = ball.GetComponentInParent<Rigidbody>();

        if (ballRb != null)
        {
            ball = ballRb.transform;
        }
        else
        {
            Debug.LogError("ボールのRigidbodyが見つかりません！");
        }
    }

    void LateUpdate()
    {
        if (!holding || hand == null)
            return;

        ball.position = hand.TransformPoint(offset);
    }

    public void StartHold()
    {
        holding = true;

        if (ballRb != null)
        {
            ballRb.linearVelocity = Vector3.zero;
            ballRb.angularVelocity = Vector3.zero;
            ballRb.isKinematic = true;
        }
    }

    public void Release()
    {
        Debug.Log("ボールを離しました！");

        holding = false;

        if (ballRb != null)
        {
            ballRb.isKinematic = false;
        }
    }
}