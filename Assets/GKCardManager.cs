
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

    private int currentGKPlayer;
    private CardType selectedCard = CardType.None;
    private bool selectionFinished = false;

    private CardSelectionManager coordinator;

    public CardType SelectedCard => selectedCard;

    public bool IsConfigured =>
        cardRoot != null && gkTimer != null;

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

    public void SetCoordinator(CardSelectionManager manager)
    {
        coordinator = manager;
    }

    public void BeginSelection(int gkPlayerNumber)
    {
        if (!IsConfigured)
        {
            Debug.LogError("GKCardManagerの設定が不足しています！");
            return;
        }

        currentGKPlayer = gkPlayerNumber;
        selectedCard = CardType.None;
        selectionFinished = false;

        if (currentGKPlayer != 1 && currentGKPlayer != 2)
        {
            Debug.LogError("GKプレイヤー番号が不正です！");
            return;
        }

        if (hitDetector != null)
            hitDetector.ResetCardEffects();

        if (ballShooter != null)
            ballShooter.SetAimRingVisible(true);

        gkTimer.SetAimHidePending(false);

        UpdateButtonStates();

        //gkTimer.ShowWaitingMessage();

        cardRoot.SetActive(true);

        Debug.Log(
            "プレイヤー" + currentGKPlayer +
            "のGKカード選択を開始しました！"
        );
    }

    private void SelectPointDown()
    {
        if (selectionFinished || !HasCard(CardType.PointDown))
            return;

        UseCard(CardType.PointDown);
    }

    private void SelectNullify()
    {
        if (selectionFinished || !HasCard(CardType.Nullify))
            return;

        UseCard(CardType.Nullify);
    }

    private void SelectAimHide()
    {
        if (selectionFinished || !HasCard(CardType.AimHide))
            return;

        UseCard(CardType.AimHide);
    }

    private void SkipSelection()
    {
        if (selectionFinished)
            return;

        selectedCard = CardType.None;

        Debug.Log("GK側はカードをスキップしました！");

        FinishSelection();
    }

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

    private void FinishSelection()
    {
        if (selectionFinished)
            return;

        selectionFinished = true;

        // エイム消しはタイマー終了まで予約
        gkTimer.SetAimHidePending(
            selectedCard == CardType.AimHide
        );

        // 選択したカードの効果を設定
        switch (selectedCard)
        {
            case CardType.PointDown:
                if (hitDetector != null)
                    hitDetector.ActivatePointDown();
                else
                    Debug.LogError("BallGKHitDetectorがありません！");
                break;

            case CardType.Nullify:
                if (hitDetector != null)
                    hitDetector.ActivateNullify();
                else
                    Debug.LogError("BallGKHitDetectorがありません！");
                break;

            case CardType.AimHide:
                Debug.Log("エイム消しカードを予約しました！");
                break;
        }

        // 選択したカードだけ消費
        if (selectedCard != CardType.None)
        {
            ChangeCardCount(selectedCard, -1);
        }

        // 自分の選択が終わったので操作を無効化
        UpdateButtonStates();

        Debug.Log("GK側のカード選択が完了しました！");

        if (coordinator != null)
        {
            coordinator.NotifyGKFinished();
        }
        else
        {
            Debug.LogError(
                "CardSelectionManagerが設定されていません！"
            );
        }
    }

    // 両者の選択が終わった後に呼ばれる
    public void HideSelection()
    {
        if (cardRoot != null)
            cardRoot.SetActive(false);
    }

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

        if (currentGKPlayer == 2)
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

    private void UpdateButtonStates()
    {
        bool canSelect = !selectionFinished;

        if (pointDownButton != null)
            pointDownButton.interactable =
                canSelect && HasCard(CardType.PointDown);

        if (MukoukaButton != null)
            MukoukaButton.interactable =
                canSelect && HasCard(CardType.Nullify);

        if (aimHideButton != null)
            aimHideButton.interactable =
                canSelect && HasCard(CardType.AimHide);

        if (skipButton != null)
            skipButton.interactable = canSelect;
    }
}
