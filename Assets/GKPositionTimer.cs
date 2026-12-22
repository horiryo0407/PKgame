
using System.Collections;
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

    [Header("GK操作（IK版）")]
    public GKDirectJointControl gkDirectJointControl;

    [Header("移動範囲カード用（旧コンポーネント）")]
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
    private bool isStarting = false;
    private Coroutine startCoroutine;

    // エイム消しカードの予約
    private bool aimHidePending = false;

    private void Awake()
    {
        HideTimer();
    }

    private void Start()
    {
        // IK操作コンポーネントを自動取得
        if (gkDirectJointControl == null)
        {
            gkDirectJointControl =
                FindAnyObjectByType<GKDirectJointControl>();
        }

        // 最初はGKの編集を無効にする
        if (gkDirectJointControl != null)
        {
            gkDirectJointControl.SetEditing(false);
        }
        else
        {
            Debug.LogError(
                "GKDirectJointControlが見つかりません！"
            );
        }
    }

    private void HideTimer()
    {
        if (timerCanvases != null)
        {
            foreach (var c in timerCanvases)
            {
                if (c != null)
                    c.SetActive(false);
            }
        }

        HideWaitingMessage();
    }

    private void ShowTimer()
    {
        if (timerCanvases != null)
        {
            foreach (var c in timerCanvases)
            {
                if (c != null)
                    c.SetActive(true);
            }
        }
    }

    public void ShowWaitingMessage()
    {
        if (waitingObjects != null)
        {
            foreach (var w in waitingObjects)
            {
                if (w != null)
                    w.SetActive(true);
            }
        }
    }

    public void HideWaitingMessage()
    {
        if (waitingObjects != null)
        {
            foreach (var w in waitingObjects)
            {
                if (w != null)
                    w.SetActive(false);
            }
        }
    }

    public void SetAimHidePending(bool pending)
    {
        aimHidePending = pending;
    }

    // GKタイマー開始
    public void StartTimer()
    {
        // 二重に開始されるのを防ぐ
        if (isStarting || !isFinished)
            return;

        isStarting = true;

        ShowTimer();
        ShowWaitingMessage();

        remainingTime = limitTime;
        UpdateTimerText();

        if (startCoroutine != null)
            StopCoroutine(startCoroutine);

        startCoroutine =
            StartCoroutine(StartTimerSequence());
    }

    // カード表示 → カード効果 → ポーズリセット → タイマー開始
    private IEnumerator StartTimerSequence()
    {
        KKCardManager kkCardManager =
            FindAnyObjectByType<KKCardManager>();

        GKCardManager gkCardManager =
            FindAnyObjectByType<GKCardManager>();

        // KKが選んだカードをGK画面に表示
        bool kkCardShown = false;

        if (kkCardManager != null)
        {
            kkCardShown =
                kkCardManager.ShowSelectedCardOnGKScreen();
        }

        // GKが選んだカードをKK画面に表示
        bool gkCardShown = false;

        if (gkCardManager != null)
        {
            gkCardShown =
                gkCardManager.ShowSelectedCardOnKKScreen();
        }

        // 表示されたカードのうち長い方の時間だけ待つ
        float waitTime = 0f;

        if (kkCardShown && kkCardManager != null)
        {
            waitTime = Mathf.Max(
                waitTime,
                kkCardManager.CardDisplayDuration
            );
        }

        if (gkCardShown && gkCardManager != null)
        {
            waitTime = Mathf.Max(
                waitTime,
                gkCardManager.CardDisplayDuration
            );
        }

        if (waitTime > 0f)
        {
            Debug.Log("カード表示中：" + waitTime + "秒");

            yield return new WaitForSeconds(waitTime);
        }

        // 両方のカード表示を終了
        if (kkCardManager != null)
            kkCardManager.HideSelectedCardOnGKScreen();

        if (gkCardManager != null)
            gkCardManager.HideSelectedCardOnKKScreen();

        Debug.Log("カード表示終了！");

        // KKのカード効果
        if (kkCardManager != null)
        {
            // 暗転カード
            kkCardManager.ApplyBlackoutIfSelected(limitTime);

            // 移動範囲縮小カード
            // 現在の旧コンポーネントを使った処理を維持
            kkCardManager.ApplyMoveAreaReductionIfSelected(
                gkMouseBoneDrag
            );
        }

        // Didaを初期状態に戻す
        if (poseSave != null)
        {
            poseSave.ResetToInitialPose();
        }
        else
        {
            Debug.LogError(
                "DidaのPose Saveが未設定です！"
            );
        }

        // KKdidaを初期状態に戻す
        if (kickerPoseSave != null)
        {
            kickerPoseSave.ResetToInitialPose();
        }
        else
        {
            Debug.LogError(
                "KKdidaのPose Saveが未設定です！"
            );
        }

        // GKSlowDiveの状態をリセット
        GKSlowDive slowDive =
            FindAnyObjectByType<GKSlowDive>();

        if (slowDive != null)
            slowDive.ResetDiveState();

        // キッカー操作は禁止
        BallShooter shooter =
            FindAnyObjectByType<BallShooter>();

        if (shooter != null)
            shooter.SetShooterControl(false);

        // ここから15秒のカウントダウン開始
        remainingTime = limitTime;
        isFinished = false;
        isStarting = false;

        UpdateTimerText();

        // IKによるGK編集を有効化
        if (gkDirectJointControl != null)
        {
            gkDirectJointControl.SetEditing(true);
        }
        else
        {
            Debug.LogError(
                "GKDirectJointControlが未設定です！"
            );
        }

        Debug.Log("GKのポーズ設定タイマー開始！");

        startCoroutine = null;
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
                blackout.StopBlackout();

            // GK移動範囲を通常サイズに戻す
            // 旧コンポーネントが設定されている場合のみ実行
            if (gkMouseBoneDrag != null)
                gkMouseBoneDrag.RestoreMoveArea();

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
                Debug.LogError(
                    "DidaのPose Saveが未設定です！"
                );
            }

            // IK操作を終了
            // 黄色い点・線・移動ハンドルを非表示にする
            if (gkDirectJointControl != null)
            {
                gkDirectJointControl.SetEditing(false);
            }

            // エイム画面にカメラを切り替える
            ShooterCameraRig cameraRig =
                FindAnyObjectByType<ShooterCameraRig>();

            if (cameraRig != null)
            {
                cameraRig.StartAim();

                Debug.Log("キッカーのエイム画面に切り替えました！");
            }
            else
            {
                Debug.LogError(
                    "ShooterCameraRigが見つかりません！"
                );
            }

            // キッカー操作を開始
            BallShooter shooter =
                FindAnyObjectByType<BallShooter>();

            if (shooter != null)
            {
                shooter.SetShooterControl(true);

                // エイム消しカードが使用されていた場合
                if (aimHidePending)
                {
                    shooter.SetAimRingVisible(false);
                }
            }
            else
            {
                Debug.LogError(
                    "BallShooterが見つかりません！"
                );
            }

            Debug.Log(
                "GKのポーズ保存完了！キッカー操作開始！"
            );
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
            Debug.LogError(
                "GKポーズ保存の参照がありません！"
            );

            return;
        }

        kickerPoseSave.CopyPoseFrom(poseSave);

        Debug.Log(
            "KKdidaにポーズを即時反映しました！"
        );
    }

    public void ApplyKickerPoseSmooth(float duration)
    {
        if (poseSave == null || kickerPoseSave == null)
        {
            Debug.LogError(
                "GKポーズ保存の参照がありません！"
            );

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

        if (timerTexts != null)
        {
            foreach (var t in timerTexts)
            {
                if (t != null)
                    t.text = s;
            }
        }

        float f = limitTime > 0f
            ? remainingTime / limitTime
            : 0f;

        if (timerGauges != null)
        {
            foreach (var g in timerGauges)
            {
                if (g != null)
                    g.fillAmount = f;
            }
        }
    }
}
