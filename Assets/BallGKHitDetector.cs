
using UnityEngine;

public class BallGKHitDetector : MonoBehaviour
{
    private bool scoredThisShot = false;

    // ポイントダウンカードの発動状態
    private bool pointDownActive = false;

    // ポイントダウンカードを発動
    public void ActivatePointDown()
    {
        pointDownActive = true;
        Debug.Log("ポイントダウンカード発動！");
    }

    // カード効果を解除
    public void DeactivatePointDown()
    {
        pointDownActive = false;
        Debug.Log("ポイントダウンカード解除！");
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (scoredThisShot)
            return;

        GKHitPoint hitPoint =
            collision.collider.GetComponentInParent<GKHitPoint>();

        if (hitPoint == null)
            return;

        if (ScoreManager.Instance == null)
        {
            Debug.LogError("ScoreManagerが見つかりません！");
            return;
        }

        // 通常の得点
        int point = hitPoint.Point;

        // ポイントダウン発動中かつ胴体に当たった場合
        if (pointDownActive &&
            collision.collider.name == "BodyCollider")
        {
            point = -point;
            Debug.Log("ポイントダウン！胴体ヒット：" + point + "点");
        }

        // 得点を加算
        ScoreManager.Instance.AddScore(point);

        scoredThisShot = true;

        // HeadColliderに当たった場合
        if (collision.collider.name == "HeadCollider")
        {
            GKHeadFly headFly = FindObjectOfType<GKHeadFly>();

            if (headFly != null)
            {
                headFly.Fly(collision.relativeVelocity);
            }
            else
            {
                Debug.LogError("GKHeadFlyが見つかりません！");
            }
        }
    }

    // 次のシュートを始めるときに呼び出す
    public void ResetForNextShot()
    {
        scoredThisShot = false;
    }
}
