
using UnityEngine;

public class CardSelectionManager : MonoBehaviour
{
    [Header("カード管理")]
    [SerializeField] private GKCardManager gkCardManager;
    [SerializeField] private KKCardManager kkCardManager;

    [Header("GK準備タイマー")]
    [SerializeField] private GKPositionTimer gkTimer;

    private bool gkFinished;
    private bool kkFinished;
    private bool timerStarted;

    private void Awake()
    {
        if (gkCardManager == null)
            gkCardManager = FindAnyObjectByType<GKCardManager>();

        if (kkCardManager == null)
            kkCardManager = FindAnyObjectByType<KKCardManager>();

        if (gkTimer == null)
            gkTimer = FindAnyObjectByType<GKPositionTimer>();

        if (gkCardManager != null)
            gkCardManager.SetCoordinator(this);

        if (kkCardManager != null)
            kkCardManager.SetCoordinator(this);
    }

    public void BeginBothSelections(
        int kickerPlayerNumber,
        int gkPlayerNumber)
    {
        if (timerStarted)
            timerStarted = false;

        gkFinished = false;
        kkFinished = false;

        if (gkCardManager == null ||
            kkCardManager == null ||
            gkTimer == null)
        {
            Debug.LogError(
                "カード管理またはGKタイマーが設定されていません！"
            );
            return;
        }

        if (!gkCardManager.IsConfigured ||
            !kkCardManager.IsConfigured)
        {
            Debug.LogError(
                "カード選択画面の設定が不足しています！"
            );
            return;
        }

        gkCardManager.SetCoordinator(this);
        kkCardManager.SetCoordinator(this);

        // 2画面のカード選択を同時に開始
        gkCardManager.BeginSelection(gkPlayerNumber);
        kkCardManager.BeginSelection(kickerPlayerNumber);

        Debug.Log(
            "カード選択開始：攻撃側P" + kickerPlayerNumber +
            " / 守備側P" + gkPlayerNumber
        );
    }

    public void NotifyGKFinished()
    {
        if (gkFinished)
            return;

        gkFinished = true;

        Debug.Log("GK側の選択完了。攻撃側を待っています。");

        CheckBothFinished();
    }

    public void NotifyKKFinished()
    {
        if (kkFinished)
            return;

        kkFinished = true;

        Debug.Log("攻撃側の選択完了。GK側を待っています。");

        CheckBothFinished();
    }

    private void CheckBothFinished()
    {
        if (!gkFinished || !kkFinished || timerStarted)
            return;

        timerStarted = true;

        // 両方のカード画面を閉じる
        gkCardManager.HideSelection();
        kkCardManager.HideSelection();

        Debug.Log("両者のカード選択完了！GKタイマーを開始します。");

        gkTimer.StartTimer();
    }
}
