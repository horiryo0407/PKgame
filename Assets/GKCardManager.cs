
using UnityEngine;
using UnityEngine.UI;

public class GKCardManager : MonoBehaviour
{
    public enum CardType
    {
        None,
        PointDown,
        Nullify,
        AimHide
    }

    [Header("カード選択画面")]
    [SerializeField] private GameObject cardRoot;

    [Header("カードボタン")]
    [SerializeField] private Button pointDownButton;
    [SerializeField] private Button MukoukaButton;
    [SerializeField] private Button aimHideButton;
    [SerializeField] private Button skipButton;

    [Header("GK準備タイマー")]
    [SerializeField] private GKPositionTimer gkTimer;

    [Header("カード効果")]
    [SerializeField] private BallGKHitDetector hitDetector;
    [SerializeField] private BallShooter ballShooter;

    [Header("1Pのカード所持数")]
    [SerializeField] private int p1PointDown = 1;
    [SerializeField] private int p1Nullify = 1;
    [SerializeField] private int p1AimHide = 1;

    [Header("2Pのカード所持数")]
    [SerializeField] private int p2PointDown = 1;
    [SerializeField] private int p2Nullify = 1;
    [SerializeField] private int p2AimHide = 1;

    // 今回GKを担当するプレイヤー
    private int currentGKPlayer;

    // 今回選択されたカード
    private CardType selectedCard = CardType.None;

    // 選択終了済みか
    private bool selectionFinished = false;

    public CardType SelectedCard => selectedCard;

    private void Awake()
    {
        if (pointDownButton != null)
            pointDownButton.onClick.AddListener(SelectPointDown);

        if (MukoukaButton != null)
            MukoukaButton.onClick.AddListener(SelectNullify);

        if (aimHideButton != null)
            aimHideButton.onClick.AddListener(SelectAimHide);

        if (skipButton != null)
            skipButton.onClick.AddListener(SkipSelection);

        if (cardRoot != null)
            cardRoot.SetActive(false);
    }

    // カード選択画面を開始
    public void BeginSelection(int gkPlayerNumber)
    {
        currentGKPlayer = gkPlayerNumber;
        selectedCard = CardType.None;
        selectionFinished = false;

        if (cardRoot == null)
        {
            Debug.LogError("カード選択画面が設定されていません！");
            return;
        }

        if (gkTimer == null)
        {
            Debug.LogError("GKPositionTimerが設定されていません！");
            return;
        }

        // 前のシュートのカード効果を解除
        if (hitDetector != null)
            hitDetector.ResetCardEffects();

        // エイムリングを表示状態に戻す
        if (ballShooter != null)
            ballShooter.SetAimRingVisible(true);

        // エイム消し予約を解除
        gkTimer.SetAimHidePending(false);

        UpdateButtonStates();

        // カード選択前からGK準備中を表示
        gkTimer.ShowWaitingMessage();

        // カード選択画面を表示
        cardRoot.SetActive(true);

        Debug.Log(
            "プレイヤー" + currentGKPlayer +
            "のカード選択を開始しました！"
        );
    }

    // ポイントダウンを選択
    private void SelectPointDown()
    {
        if (selectionFinished)
            return;

        if (!HasCard(CardType.PointDown))
            return;

        UseCard(CardType.PointDown);
    }

    // 無効化を選択
    private void SelectNullify()
    {
        if (selectionFinished)
            return;

        if (!HasCard(CardType.Nullify))
            return;

        UseCard(CardType.Nullify);
    }

    // エイム消しを選択
    private void SelectAimHide()
    {
        if (selectionFinished)
            return;

        if (!HasCard(CardType.AimHide))
            return;

        UseCard(CardType.AimHide);
    }

    // カードを使わずにスキップ
    private void SkipSelection()
    {
        if (selectionFinished)
            return;

        selectedCard = CardType.None;

        Debug.Log("カードを使用せずにスキップしました！");

        FinishSelection();
    }

    // カードを仮選択
    private void UseCard(CardType card)
    {
        if (selectionFinished)
            return;

        selectedCard = card;

        Debug.Log(
            "プレイヤー" + currentGKPlayer +
            "が " + card + " を選択しました！"
        );

        FinishSelection();
    }

    // カード選択終了・タイマー開始
    private void FinishSelection()
    {
        if (selectionFinished)
            return;

        selectionFinished = true;

        // 選択画面を閉じる
        cardRoot.SetActive(false);

        // エイム消しはタイマー終了まで予約
        gkTimer.SetAimHidePending(
            selectedCard == CardType.AimHide
        );

        // タイマー開始
        gkTimer.StartTimer();

        // 選択したカードの効果を設定
        switch (selectedCard)
        {
            case CardType.PointDown:

                if (hitDetector != null)
                {
                    hitDetector.ActivatePointDown();
                }
                else
                {
                    Debug.LogError(
                        "BallGKHitDetectorが設定されていません！"
                    );
                }

                break;

            case CardType.Nullify:

                if (hitDetector != null)
                {
                    hitDetector.ActivateNullify();
                }
                else
                {
                    Debug.LogError(
                        "BallGKHitDetectorが設定されていません！"
                    );
                }

                break;

            case CardType.AimHide:

                Debug.Log("エイム消しカードを予約しました！");
                break;
        }

        // カードを選択した場合だけ1枚消費
        if (selectedCard != CardType.None)
        {
            ChangeCardCount(selectedCard, -1);

            Debug.Log(
                "プレイヤー" + currentGKPlayer +
                "の " + selectedCard +
                " を1枚消費しました！"
            );
        }

        Debug.Log("GK準備タイマーを開始しました！");
    }

    // カードを持っているか確認
    private bool HasCard(CardType card)
    {
        if (currentGKPlayer == 1)
        {
            if (card == CardType.PointDown)
                return p1PointDown > 0;

            if (card == CardType.Nullify)
                return p1Nullify > 0;

            if (card == CardType.AimHide)
                return p1AimHide > 0;
        }
        else if (currentGKPlayer == 2)
        {
            if (card == CardType.PointDown)
                return p2PointDown > 0;

            if (card == CardType.Nullify)
                return p2Nullify > 0;

            if (card == CardType.AimHide)
                return p2AimHide > 0;
        }

        return false;
    }

    // カード所持数を変更
    private void ChangeCardCount(CardType card, int amount)
    {
        if (currentGKPlayer == 1)
        {
            if (card == CardType.PointDown)
                p1PointDown += amount;

            if (card == CardType.Nullify)
                p1Nullify += amount;

            if (card == CardType.AimHide)
                p1AimHide += amount;
        }
        else if (currentGKPlayer == 2)
        {
            if (card == CardType.PointDown)
                p2PointDown += amount;

            if (card == CardType.Nullify)
                p2Nullify += amount;

            if (card == CardType.AimHide)
                p2AimHide += amount;
        }

        UpdateButtonStates();
    }

    // 残り枚数に応じてボタンを有効・無効にする
    private void UpdateButtonStates()
    {
        if (pointDownButton != null)
            pointDownButton.interactable =
                HasCard(CardType.PointDown);

        if (MukoukaButton != null)
            MukoukaButton.interactable =
                HasCard(CardType.Nullify);

        if (aimHideButton != null)
            aimHideButton.interactable =
                HasCard(CardType.AimHide);
    }
}
