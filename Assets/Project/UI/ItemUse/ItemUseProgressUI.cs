using UnityEngine;
using UnityEngine.UI;

public class ItemUseProgressUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerItemUser playerItemUser;
    [SerializeField] private Image progressImage;
    [SerializeField] private GameObject progressObject;

    private void Awake()
    {
        HideProgress();
    }

    private void OnEnable()
    {
        if (playerItemUser == null)
            return;

        playerItemUser.UseProgressChanged += UpdateProgress;
        playerItemUser.UseStarted += OnUseStarted;
        playerItemUser.UseCompleted += OnUseCompleted;
        playerItemUser.UseFailed += OnUseFailed;
    }

    private void OnDisable()
    {
        if (playerItemUser == null)
            return;

        playerItemUser.UseProgressChanged -= UpdateProgress;
        playerItemUser.UseStarted -= OnUseStarted;
        playerItemUser.UseCompleted -= OnUseCompleted;
        playerItemUser.UseFailed -= OnUseFailed;
    }

    private void OnUseStarted(UsableItemDefinition item)
    {
        if (progressObject != null)
            progressObject.SetActive(true);
    }

    private void UpdateProgress(float progress)
    {
        if (progressImage != null)
            progressImage.fillAmount = progress;
    }

    private void OnUseCompleted(UsableItemDefinition item)
    {
        HideProgress();
    }

    private void OnUseFailed(UsableItemDefinition item, string reason)
    {
        HideProgress();
    }

    private void HideProgress()
    {
        if (progressImage != null)
            progressImage.fillAmount = 0f;

        if (progressObject != null)
            progressObject.SetActive(false);
    }
}