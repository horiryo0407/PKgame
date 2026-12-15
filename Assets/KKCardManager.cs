
using UnityEngine;
using UnityEngine.UI;

public class KKCardManager : MonoBehaviour
{
    public enum CardType
    {
        None,
        PointUp,
        Blackout,
        ReverseControls
    }

    [Header("カード選択画面")]
    [SerializeField] private GameObject cardRoot;

    [Header("カードボタン")]
    [SerializeField] private Button pointUpButton;
    [SerializeField] private Button blackoutButton;
    [SerializeField] private Button reverseControlsButton;
    [SerializeField] private Button skipButton;

    [Header("1Pのカード所持数")]
    [SerializeField] private int p1PointUp = 1;
    [SerializeField] private int p1Blackout = 1;
    [SerializeField] private int p1ReverseControls = 1;

    [Header("2Pのカード所持数")]
    [SerializeField] private int p2PointUp = 1;
    [SerializeField] private int p2Blackout = 1;
    [SerializeField] private int p2ReverseControls = 1;

    private int currentKKPlayer;
    private CardType selectedCard = CardType.None;
    private bool selectionFinished;

    private CardSelectionManager coordinator;

    public CardType SelectedCard => selectedCard;
    public bool IsConfigured => cardRoot != null;

    private void Awake()
    {
        if (pointUpButton != null)
            pointUpButton.onClick.AddListener(SelectPointUp);

        if (blackoutButton != null)
            blackoutButton.onClick.AddListener(SelectBlackout);

        if (reverseControlsButton != null)
            reverseControlsButton.onClick.AddListener(SelectReverseControls);

        if (skipButton != null)
            skipButton.onClick.AddListener(SkipSelection);

        if (cardRoot != null)
            cardRoot.SetActive(false);
    }

    public void SetCoordinator(CardSelectionManager manager)
    {
        coordinator = manager;
    }

    public void BeginSelection(int playerNumber)
    {
        if (!IsConfigured)
        {
            Debug.LogError("KKカード画面が設定されていません！");
            return;
        }

        if (playerNumber != 1 && playerNumber != 2)
        {
            Debug.LogError("攻撃側プレイヤー番号が不正です！");
            return;
        }

        currentKKPlayer = playerNumber;
        selectedCard = CardType.None;
        selectionFinished = false;

        UpdateButtonStates();
        cardRoot.SetActive(true);

        Debug.Log(
            "プレイヤー" + currentKKPlayer +
            "の攻撃カード選択を開始しました！"
        );
    }

    private void SelectPointUp()
    {
        if (!selectionFinished && HasCard(CardType.PointUp))
            UseCard(CardType.PointUp);
    }

    private void SelectBlackout()
    {
        if (!selectionFinished && HasCard(CardType.Blackout))
            UseCard(CardType.Blackout);
    }

    private void SelectReverseControls()
    {
        if (!selectionFinished && HasCard(CardType.ReverseControls))
            UseCard(CardType.ReverseControls);
    }

    private void SkipSelection()
    {
        if (selectionFinished)
            return;

        selectedCard = CardType.None;

        Debug.Log("攻撃側はカードをスキップしました！");

        FinishSelection();
    }

    private void UseCard(CardType card)
    {
        if (selectionFinished)
            return;

        selectedCard = card;

        Debug.Log(
            "プレイヤー" + currentKKPlayer +
            "が " + card + " を選択しました！"
        );

        // ポイントアップ発動
        if (card == CardType.PointUp)
        {
            BallGKHitDetector hitDetector =
                FindAnyObjectByType<BallGKHitDetector>();

            if (hitDetector != null)
            {
                hitDetector.ActivatePointUp();
                Debug.Log("ポイントアップ効果を有効にしました！");
            }
            else
            {
                Debug.LogError(
                    "BallGKHitDetectorが見つかりません！"
                );
            }
        }

        FinishSelection();
    }

    // 暗転カードが選択されている場合に暗転を開始
    public void ApplyBlackoutIfSelected(float timerDuration)
    {
        if (selectedCard != CardType.Blackout)
            return;

        if (timerDuration <= 2f)
        {
            Debug.LogWarning("タイマーが2秒以下なので暗転しません。");
            return;
        }

        BlackoutEffect effect =
            FindAnyObjectByType<BlackoutEffect>();

        if (effect != null)
        {
            // 2秒後に暗転し、タイマー終了まで維持
            effect.PlayBlackout(2f, timerDuration - 2f);

            Debug.Log("暗転カードを発動しました！");
        }
        else
        {
            Debug.LogError("BlackoutEffectが見つかりません！");
        }
    }

    private void FinishSelection()
    {
        if (selectionFinished)
            return;

        selectionFinished = true;

        if (selectedCard != CardType.None)
        {
            ChangeCardCount(selectedCard, -1);
        }

        UpdateButtonStates();

        Debug.Log("攻撃側のカード選択が完了しました！");

        if (coordinator != null)
        {
            coordinator.NotifyKKFinished();
        }
        else
        {
            Debug.LogError(
                "CardSelectionManagerが設定されていません！"
            );
        }
    }

    public void HideSelection()
    {
        if (cardRoot != null)
            cardRoot.SetActive(false);
    }

    private bool HasCard(CardType card)
    {
        if (currentKKPlayer == 1)
        {
            if (card == CardType.PointUp)
                return p1PointUp > 0;

            if (card == CardType.Blackout)
                return p1Blackout > 0;

            if (card == CardType.ReverseControls)
                return p1ReverseControls > 0;
        }

        if (currentKKPlayer == 2)
        {
            if (card == CardType.PointUp)
                return p2PointUp > 0;

            if (card == CardType.Blackout)
                return p2Blackout > 0;

            if (card == CardType.ReverseControls)
                return p2ReverseControls > 0;
        }

        return false;
    }

    private void ChangeCardCount(CardType card, int amount)
    {
        if (currentKKPlayer == 1)
        {
            if (card == CardType.PointUp)
                p1PointUp += amount;

            if (card == CardType.Blackout)
                p1Blackout += amount;

            if (card == CardType.ReverseControls)
                p1ReverseControls += amount;
        }
        else if (currentKKPlayer == 2)
        {
            if (card == CardType.PointUp)
                p2PointUp += amount;

            if (card == CardType.Blackout)
                p2Blackout += amount;

            if (card == CardType.ReverseControls)
                p2ReverseControls += amount;
        }

        UpdateButtonStates();
    }

    private void UpdateButtonStates()
    {
        bool canSelect = !selectionFinished;

        if (pointUpButton != null)
            pointUpButton.interactable =
                canSelect && HasCard(CardType.PointUp);

        if (blackoutButton != null)
            blackoutButton.interactable =
                canSelect && HasCard(CardType.Blackout);

        if (reverseControlsButton != null)
            reverseControlsButton.interactable =
                canSelect && HasCard(CardType.ReverseControls);

        if (skipButton != null)
            skipButton.interactable = canSelect;
    }
}
