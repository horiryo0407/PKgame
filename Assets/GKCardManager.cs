
using UnityEngine;
using UnityEngine.UI;
using TMPro;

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

    [Header("KK側のカード表示")]
    [SerializeField] private GameObject opponentCardPanel;
    [SerializeField] private TMP_Text opponentUseText;
    [SerializeField] private Image opponentCardImage;

    [Header("GKカード画像")]
    [SerializeField] private Sprite pointDownSprite;
    [SerializeField] private Sprite nullifySprite;
    [SerializeField] private Sprite aimHideSprite;

    [Header("カード表示時間")]
    [SerializeField] private float cardDisplayDuration = 8f;

    private int currentGKPlayer;
    private CardType selectedCard = CardType.None;
    private bool selectionFinished = false;

    private CardSelectionManager coordinator;

    public CardType SelectedCard => selectedCard;

    public float CardDisplayDuration => cardDisplayDuration;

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

        if (opponentCardPanel != null)
            opponentCardPanel.SetActive(false);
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

        gkTimer.SetAimHidePending(
            selectedCard == CardType.AimHide
        );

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

        if (selectedCard != CardType.None)
            ChangeCardCount(selectedCard, -1);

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

    // KK画面にGKの使用カードを表示
    public bool ShowSelectedCardOnKKScreen()
    {
        if (selectedCard == CardType.None)
            return false;

        if (opponentCardPanel == null ||
            opponentUseText == null ||
            opponentCardImage == null)
        {
            Debug.LogError("GKカード表示の設定が不足しています！");
            return false;
        }

        Sprite sprite = null;

        switch (selectedCard)
        {
            case CardType.PointDown:
                sprite = pointDownSprite;
                break;

            case CardType.Nullify:
                sprite = nullifySprite;
                break;

            case CardType.AimHide:
                sprite = aimHideSprite;
                break;
        }

        if (sprite == null)
        {
            Debug.LogError("GKカードの画像が設定されていません！");
            return false;
        }

        opponentUseText.text = "相手がカードを使用した！";

        opponentCardImage.sprite = sprite;
        opponentCardImage.enabled = true;

        opponentCardPanel.SetActive(true);

        Debug.Log("KK画面にGKの使用カードを表示しました！");

        return true;
    }

    // KK画面のカード表示を終了
    public void HideSelectedCardOnKKScreen()
    {
        if (opponentCardPanel != null)
            opponentCardPanel.SetActive(false);
    }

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

        UpdateCardButton(
            pointDownButton,
            canSelect && HasCard(CardType.PointDown)
        );

        UpdateCardButton(
            MukoukaButton,
            canSelect && HasCard(CardType.Nullify)
        );

        UpdateCardButton(
            aimHideButton,
            canSelect && HasCard(CardType.AimHide)
        );

        if (skipButton != null)
            skipButton.interactable = canSelect;
    }

    // カードの使用可否と画像の透明度を変更
    private void UpdateCardButton(Button button, bool canUse)
    {
        if (button == null)
            return;

        button.interactable = canUse;

        Image image = button.GetComponent<Image>();

        if (image != null)
        {
            Color color = image.color;
            color.a = canUse ? 1f : 0.35f;
            image.color = color;
        }
    }

}
