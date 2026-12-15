
using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class GKPositionTimer : MonoBehaviour
{
    [Header("時間設定")]
    public float limitTime = 15f;

    [Header("時間表示")]
    public TMP_Text[] timerTexts;
    public Image[] timerGauges;

    [Header("GK操作")]
    public GKMouseBoneDrag gkMouseBoneDrag;

    [Header("GKポーズ保存")]
    public GKBonePoseSave poseSave;

    [Header("キッカー側GKポーズ保存")]
    public GKBonePoseSave kickerPoseSave;

    [Header("タイマーのCanvas")]
    public GameObject[] timerCanvases;

    [Header("キーパー準備中の表示")]
    public GameObject[] waitingObjects;

    private float remainingTime;
    private bool isFinished = true;

    // エイム消しカードの予約
    private bool aimHidePending = false;

    private void Awake()
    {
        HideTimer();
    }

    private void HideTimer()
    {
        foreach (var c in timerCanvases)
        {
            if (c != null)
                c.SetActive(false);
        }

        HideWaitingMessage();
    }

    private void ShowTimer()
    {
        foreach (var c in timerCanvases)
        {
            if (c != null)
                c.SetActive(true);
        }
    }

    public void ShowWaitingMessage()
    {
        foreach (var w in waitingObjects)
        {
            if (w != null)
                w.SetActive(true);
        }
    }

    public void HideWaitingMessage()
    {
        foreach (var w in waitingObjects)
        {
            if (w != null)
                w.SetActive(false);
        }
    }

    public void SetAimHidePending(bool pending)
    {
        aimHidePending = pending;
    }

    // GKタイマー開始
    public void StartTimer()
    {
        remainingTime = limitTime;
        isFinished = false;

        ShowTimer();
        ShowWaitingMessage();

        // KKの暗転カードを確認
        KKCardManager kkCardManager =
            FindAnyObjectByType<KKCardManager>();

        if (kkCardManager != null)
        {
            kkCardManager.ApplyBlackoutIfSelected(limitTime);
        }

        // Didaを初期状態に戻す
        if (poseSave != null)
        {
            poseSave.ResetToInitialPose();
        }
        else
        {
            Debug.LogError("DidaのPose Saveが未設定です！");
        }

        // KKdidaを初期状態に戻す
        if (kickerPoseSave != null)
        {
            kickerPoseSave.ResetToInitialPose();
        }
        else
        {
            Debug.LogError("KKdidaのPose Saveが未設定です！");
        }

        // GKSlowDiveの状態をリセット
        GKSlowDive slowDive =
            FindAnyObjectByType<GKSlowDive>();

        if (slowDive != null)
        {
            slowDive.ResetDiveState();
        }

        UpdateTimerText();

        // GKの操作を有効化
        if (gkMouseBoneDrag != null)
        {
            gkMouseBoneDrag.SetEditing(true);
        }
        else
        {
            Debug.LogError("DidaのGKMouseBoneDragが未設定です！");
        }

        // キッカー操作は禁止
        BallShooter shooter =
            FindAnyObjectByType<BallShooter>();

        if (shooter != null)
        {
            shooter.SetShooterControl(false);
        }

        Debug.Log("GKのポーズ設定タイマー開始！");
    }

    private void Update()
    {
        if (isFinished)
            return;

        remainingTime -= Time.deltaTime;

        if (remainingTime <= 0f)
        {
            remainingTime = 0f;
            isFinished = true;

            // 暗転を解除
            BlackoutEffect blackout =
                FindAnyObjectByType<BlackoutEffect>();

            if (blackout != null)
            {
                blackout.StopBlackout();
            }

            // タイマーとWaitingTextを非表示
            HideTimer();

            UpdateTimerText();

            // GKポーズを保存
            if (poseSave != null)
            {
                poseSave.SavePose();
            }
            else
            {
                Debug.LogError("DidaのPose Saveが未設定です！");
                return;
            }

            // GK操作を終了
            if (gkMouseBoneDrag != null)
            {
                gkMouseBoneDrag.SetEditing(false);
            }

            // キッカー操作を開始
            BallShooter shooter =
                FindAnyObjectByType<BallShooter>();

            if (shooter != null)
            {
                shooter.SetShooterControl(true);

                if (aimHidePending)
                {
                    shooter.SetAimRingVisible(false);
                }
            }

            Debug.Log("GKのポーズ保存完了！キッカー操作開始！");
        }
        else
        {
            UpdateTimerText();
        }
    }

    public void ApplyKickerPose()
    {
        if (poseSave == null || kickerPoseSave == null)
        {
            Debug.LogError("GKポーズ保存の参照がありません！");
            return;
        }

        kickerPoseSave.CopyPoseFrom(poseSave);

        Debug.Log("KKdidaにポーズを即時反映しました！");
    }

    public void ApplyKickerPoseSmooth(float duration)
    {
        if (poseSave == null || kickerPoseSave == null)
        {
            Debug.LogError("GKポーズ保存の参照がありません！");
            return;
        }

        kickerPoseSave.SmoothCopyPoseFrom(
            poseSave,
            duration
        );

        Debug.Log(
            "KKdidaのポーズを" + duration +
            "秒かけて変更します！"
        );
    }

    private void UpdateTimerText()
    {
        string s =
            Mathf.CeilToInt(remainingTime).ToString();

        foreach (var t in timerTexts)
        {
            if (t != null)
                t.text = s;
        }

        float f = limitTime > 0f
            ? remainingTime / limitTime
            : 0f;

        foreach (var g in timerGauges)
        {
            if (g != null)
                g.fillAmount = f;
        }
    }
}
