
using UnityEngine;

public class BallGKHitDetector : MonoBehaviour
{
    private bool scoredThisShot = false;

    // カード効果の状態
    private bool pointDownActive = false;
    private bool nullifyActive = false;
    private bool pointUpActive = false;

    // 攻撃側：ポイントアップ発動
    public void ActivatePointUp()
    {
        pointUpActive = true;
        Debug.Log("ポイントアップ発動！");
    }

    // 守備側：ポイントダウン発動
    public void ActivatePointDown()
    {
        pointDownActive = true;
        nullifyActive = false;
    }

    // 守備側：無効化発動
    public void ActivateNullify()
    {
        nullifyActive = true;
        pointDownActive = false;
    }

    // カード効果を解除
    public void ResetCardEffects()
    {
        pointDownActive = false;
        nullifyActive = false;
        pointUpActive = false;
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

        // 部位ごとの通常得点
        int point = hitPoint.Point;

        // 攻撃側：ポイントアップ
        if (pointUpActive)
        {
            point *= 2;
        }

        // 守備側：無効化は胴体だけに適用
        if (nullifyActive &&
            collision.collider.name == "BodyCollider")
        {
            point = 0;
        }
        // 守備側：ポイントダウンはGK全身に適用
        else if (pointDownActive)
        {
            point = -point;
        }

        // 得点を加算
        ScoreManager.Instance.AddScore(point);

        scoredThisShot = true;

        Debug.Log("今回の得点：" + point);

        // HeadColliderに当たった場合
        if (collision.collider.name == "HeadCollider")
        {
            GKHeadFly headFly =
                FindObjectOfType<GKHeadFly>();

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

        // 前のシュートのカード効果を解除
        ResetCardEffects();
    }
}
