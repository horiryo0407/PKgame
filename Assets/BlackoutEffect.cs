
using System.Collections;
using UnityEngine;

public class BlackoutEffect : MonoBehaviour
{
    [SerializeField] private GameObject blackoutPanel;

    private Coroutine blackoutCoroutine;

    private void Awake()
    {
        if (blackoutPanel != null)
        {
            blackoutPanel.SetActive(false);
        }
    }

    public void PlayBlackout(float delay, float duration)
    {
        if (blackoutPanel == null)
        {
            Debug.LogError("BlackoutPanelが設定されていません！");
            return;
        }

        if (blackoutCoroutine != null)
        {
            StopCoroutine(blackoutCoroutine);
        }

        blackoutCoroutine = StartCoroutine(
            BlackoutCoroutine(delay, duration)
        );
    }

    private IEnumerator BlackoutCoroutine(float delay, float duration)
    {
        blackoutPanel.SetActive(false);

        yield return new WaitForSeconds(delay);

        blackoutPanel.SetActive(true);

        yield return new WaitForSeconds(duration);

        blackoutPanel.SetActive(false);
        blackoutCoroutine = null;
    }

    public void StopBlackout()
    {
        if (blackoutCoroutine != null)
        {
            StopCoroutine(blackoutCoroutine);
            blackoutCoroutine = null;
        }

        if (blackoutPanel != null)
        {
            blackoutPanel.SetActive(false);
        }
    }
}
