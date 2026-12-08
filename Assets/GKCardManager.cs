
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

        UpdateButtonStates();

        cardRoot.SetActive(true);

        Debug.Log(
            "プレイヤー" + currentGKPlayer +
            "のカード選択を開始しました！"
        );
    }

    // ポイントダウンを選択
    private void SelectPointDown()
    {
        if (!HasCard(CardType.PointDown))
            return;

        UseCard(CardType.PointDown);
    }

    // 無効化を選択
    private void SelectNullify()
    {
        if (!HasCard(CardType.Nullify))
            return;

        UseCard(CardType.Nullify);
    }

    // エイム消しを選択
    private void SelectAimHide()
    {
        if (!HasCard(CardType.AimHide))
            return;

        UseCard(CardType.AimHide);
    }

    // カードを使わずにスキップ
    private void SkipSelection()
    {
        selectedCard = CardType.None;

        Debug.Log("カードを使用せずにスキップしました！");
        FinishSelection();
    }

    // カードを消費して選択終了
    private void UseCard(CardType card)
    {
        selectedCard = card;

        ChangeCardCount(card, -1);

        Debug.Log(
            "プレイヤー" + currentGKPlayer +
            "が " + card + " を選択しました！"
        );

        FinishSelection();
    }

    // カード選択終了後、GKタイマーを開始
    private void FinishSelection()
    {
        cardRoot.SetActive(false);

        gkTimer.StartTimer();

        Debug.Log("カード選択終了！GK準備タイマーを開始します！");
    }

    // カードを持っているか確認
    private bool HasCard(CardType card)
    {
        if (currentGKPlayer == 1)
        {
            if (card == CardType.PointDown) return p1PointDown > 0;
            if (card == CardType.Nullify) return p1Nullify > 0;
            if (card == CardType.AimHide) return p1AimHide > 0;
        }
        else if (currentGKPlayer == 2)
        {
            if (card == CardType.PointDown) return p2PointDown > 0;
            if (card == CardType.Nullify) return p2Nullify > 0;
            if (card == CardType.AimHide) return p2AimHide > 0;
        }

        return false;
    }

    // カード所持数を変更
    private void ChangeCardCount(CardType card, int amount)
    {
        if (currentGKPlayer == 1)
        {
            if (card == CardType.PointDown) p1PointDown += amount;
            if (card == CardType.Nullify) p1Nullify += amount;
            if (card == CardType.AimHide) p1AimHide += amount;
        }
        else if (currentGKPlayer == 2)
        {
            if (card == CardType.PointDown) p2PointDown += amount;
            if (card == CardType.Nullify) p2Nullify += amount;
            if (card == CardType.AimHide) p2AimHide += amount;
        }

        UpdateButtonStates();
    }

    // 残り枚数に応じてボタンを有効・無効にする
    private void UpdateButtonStates()
    {
        if (pointDownButton != null)
            pointDownButton.interactable = HasCard(CardType.PointDown);

        if (MukoukaButton != null)
            MukoukaButton.interactable = HasCard(CardType.Nullify);

        if (aimHideButton != null)
            aimHideButton.interactable = HasCard(CardType.AimHide);
    }
}
