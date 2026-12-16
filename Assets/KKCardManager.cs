
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class KKCardManager : MonoBehaviour
{
    public enum CardType
    {
        None,
        PointUp,
        Blackout,
        ShrinkMoveArea
    }

    [Header("カード選択画面")]
    [SerializeField] private GameObject cardRoot;

    [Header("カードボタン")]
    [SerializeField] private Button pointUpButton;
    [SerializeField] private Button blackoutButton;
    [SerializeField] private Button shrinkMoveAreaButton;
    [SerializeField] private Button skipButton;

    [Header("移動範囲縮小設定")]
    [Range(0.1f, 1f)]
    [SerializeField] private float moveAreaReductionRate = 0.5f;

    [Header("相手側カード表示（GK画面）")]
    [SerializeField] private GameObject cardEffectPanel;
    [SerializeField] private Image cardImage;
    [SerializeField] private TMP_Text cardName;
    [SerializeField] private TMP_Text cardDescription;

    [Header("カード画像")]
    [SerializeField] private Sprite pointUpSprite;
    [SerializeField] private Sprite blackoutSprite;
    [SerializeField] private Sprite shrinkMoveAreaSprite;

    [Header("カード表示時間")]
    [SerializeField] private float cardDisplayDuration = 8f;

    [Header("1Pのカード所持数")]
    [SerializeField] private int p1PointUp = 1;
    [SerializeField] private int p1Blackout = 1;
    [SerializeField] private int p1ShrinkMoveArea = 1;

    [Header("2Pのカード所持数")]
    [SerializeField] private int p2PointUp = 1;
    [SerializeField] private int p2Blackout = 1;
    [SerializeField] private int p2ShrinkMoveArea = 1;

    private int currentKKPlayer;
    private CardType selectedCard = CardType.None;
    private bool selectionFinished;

    private CardSelectionManager coordinator;
    private Coroutine cardEffectCoroutine;

    public CardType SelectedCard => selectedCard;
    public bool IsConfigured => cardRoot != null;
    public bool HasSelectedCard => selectedCard != CardType.None;
    public float CardDisplayDuration => cardDisplayDuration;

    private void Awake()
    {
        if (pointUpButton != null)
            pointUpButton.onClick.AddListener(SelectPointUp);

        if (blackoutButton != null)
            blackoutButton.onClick.AddListener(SelectBlackout);

        if (shrinkMoveAreaButton != null)
            shrinkMoveAreaButton.onClick.AddListener(SelectShrinkMoveArea);

        if (skipButton != null)
            skipButton.onClick.AddListener(SkipSelection);

        if (cardRoot != null)
            cardRoot.SetActive(false);

        if (cardEffectPanel != null)
            cardEffectPanel.SetActive(false);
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

    private void SelectShrinkMoveArea()
    {
        if (!selectionFinished && HasCard(CardType.ShrinkMoveArea))
            UseCard(CardType.ShrinkMoveArea);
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
                Debug.LogError("BallGKHitDetectorが見つかりません！");
            }
        }

        FinishSelection();
    }

    // GK側の画面に使用カードを表示
    public bool ShowSelectedCardOnGKScreen()
    {
        if (selectedCard == CardType.None)
            return false;

        if (cardEffectPanel == null)
        {
            Debug.LogError("GK側カード表示パネルが設定されていません！");
            return false;
        }

        Sprite sprite = null;
        string displayName = "";
        string description = "";

        switch (selectedCard)
        {
            case CardType.PointUp:
                sprite = pointUpSprite;
                displayName = "Point Up";
                description = "シュート成功時の得点がアップ！";
                break;

            case CardType.Blackout:
                sprite = blackoutSprite;
                displayName = "Blackout";
                description = "一定時間、GK側の画面が暗転する！";
                break;

            case CardType.ShrinkMoveArea:
                sprite = shrinkMoveAreaSprite;
                displayName = "移動範囲縮小";
                description = "GKの移動範囲が50%に縮小！";
                break;

            default:
                return false;
        }

        if (cardImage != null)
        {
            cardImage.sprite = sprite;
            cardImage.enabled = sprite != null;
        }

        if (cardName != null)
            cardName.text = displayName;

        if (cardDescription != null)
            cardDescription.text = description;

        cardEffectPanel.SetActive(true);

        if (cardEffectCoroutine != null)
            StopCoroutine(cardEffectCoroutine);

        cardEffectCoroutine =
            StartCoroutine(HideCardEffectAfterSeconds());

        Debug.Log("表示カード：" + displayName);
        Debug.Log("カード説明：" + description);

        return true;
    }

    private IEnumerator HideCardEffectAfterSeconds()
    {
        yield return new WaitForSeconds(cardDisplayDuration);

        if (cardEffectPanel != null)
            cardEffectPanel.SetActive(false);

        cardEffectCoroutine = null;
    }

    // GK画面のカード表示を終了
    public void HideSelectedCardOnGKScreen()
    {
        if (cardEffectPanel != null)
            cardEffectPanel.SetActive(false);

        if (cardEffectCoroutine != null)
        {
            StopCoroutine(cardEffectCoroutine);
            cardEffectCoroutine = null;
        }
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
            effect.PlayBlackout(2f, timerDuration - 2f);
            Debug.Log("暗転カードを発動しました！");
        }
        else
        {
            Debug.LogError("BlackoutEffectが見つかりません！");
        }
    }

    // 移動範囲縮小カード
    public void ApplyMoveAreaReductionIfSelected(GKMouseBoneDrag gkDrag)
    {
        if (selectedCard != CardType.ShrinkMoveArea)
            return;

        if (gkDrag == null)
        {
            Debug.LogError("GKMouseBoneDragが設定されていません！");
            return;
        }

        gkDrag.SetMoveAreaScale(moveAreaReductionRate);
        Debug.Log("移動範囲縮小カードを発動しました！");
    }

    // GKタイマー終了時に移動範囲を元に戻す
    public void RestoreMoveArea()
    {
        GKMouseBoneDrag gkDrag =
            FindAnyObjectByType<GKMouseBoneDrag>();

        if (gkDrag != null)
        {
            gkDrag.RestoreMoveArea();
            Debug.Log("GKの移動範囲を元に戻しました！");
        }
    }

    private void FinishSelection()
    {
        if (selectionFinished)
            return;

        selectionFinished = true;

        if (selectedCard != CardType.None)
            ChangeCardCount(selectedCard, -1);

        UpdateButtonStates();

        Debug.Log("攻撃側のカード選択が完了しました！");

        if (coordinator != null)
        {
            coordinator.NotifyKKFinished();
        }
        else
        {
            Debug.LogError("CardSelectionManagerが設定されていません！");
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

            if (card == CardType.ShrinkMoveArea)
                return p1ShrinkMoveArea > 0;
        }

        if (currentKKPlayer == 2)
        {
            if (card == CardType.PointUp)
                return p2PointUp > 0;

            if (card == CardType.Blackout)
                return p2Blackout > 0;

            if (card == CardType.ShrinkMoveArea)
                return p2ShrinkMoveArea > 0;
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

            if (card == CardType.ShrinkMoveArea)
                p1ShrinkMoveArea += amount;
        }
        else if (currentKKPlayer == 2)
        {
            if (card == CardType.PointUp)
                p2PointUp += amount;

            if (card == CardType.Blackout)
                p2Blackout += amount;

            if (card == CardType.ShrinkMoveArea)
                p2ShrinkMoveArea += amount;
        }

        UpdateButtonStates();
    }


    private void UpdateButtonStates()
    {
        bool canSelect = !selectionFinished;

        UpdateCardButton(
            pointUpButton,
            canSelect && HasCard(CardType.PointUp)
        );

        UpdateCardButton(
            blackoutButton,
            canSelect && HasCard(CardType.Blackout)
        );

        UpdateCardButton(
            shrinkMoveAreaButton,
            canSelect && HasCard(CardType.ShrinkMoveArea)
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
