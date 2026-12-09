using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Floating world-space label that follows a scanned item and faces the player.
/// Pops in and out with DOTween. Created at runtime by BarcodeScanner, no prefab needed.
/// </summary>
public class ScanInfoLabel : MonoBehaviour
{
    private const float CanvasScale = 0.001f;   // 1 canvas unit = 1 mm

    private TMP_Text text;
    private Transform target;
    private float heightAboveTarget;
    private Tween hideTimer;

    public static ScanInfoLabel Create()
    {
        var go = new GameObject("Scan Info Label");
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        var rect = go.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(320f, 110f);
        go.transform.localScale = Vector3.one * CanvasScale;

        var background = new GameObject("Background", typeof(RectTransform), typeof(Image));
        background.transform.SetParent(go.transform, false);
        Stretch(background.GetComponent<RectTransform>(), 0f);
        background.GetComponent<Image>().color = new Color(0.08f, 0.08f, 0.1f, 0.88f);

        var textGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        textGo.transform.SetParent(go.transform, false);
        Stretch(textGo.GetComponent<RectTransform>(), 12f);
        var tmp = textGo.GetComponent<TextMeshProUGUI>();
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 16f;
        tmp.fontSizeMax = 40f;
        tmp.raycastTarget = false;

        var label = go.AddComponent<ScanInfoLabel>();
        label.text = tmp;
        go.SetActive(false);
        return label;
    }

    private static void Stretch(RectTransform rect, float padding)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(padding, padding);
        rect.offsetMax = new Vector2(-padding, -padding);
    }

    public void Show(Items item, float seconds, float heightAboveItem)
    {
        target = item.transform;

        // Sit just above the top of the item.
        float top = target.position.y;
        foreach (var r in item.GetComponentsInChildren<Renderer>())
            top = Mathf.Max(top, r.bounds.max.y);
        heightAboveTarget = top - target.position.y + heightAboveItem;

        string itemName = string.IsNullOrEmpty(item.itemName) ? item.name : item.itemName;
        text.text = $"<size=60%><color=#7CFF8A>SCANNED</color></size>\n<b>{itemName}</b>";

        gameObject.SetActive(true);
        FollowTarget();

        transform.DOKill();
        hideTimer?.Kill();
        transform.localScale = Vector3.zero;
        transform.DOScale(CanvasScale, 0.25f).SetEase(Ease.OutBack);
        hideTimer = DOVirtual.DelayedCall(seconds, Hide);
    }

    private void Hide()
    {
        transform.DOKill();
        transform.DOScale(0f, 0.2f).SetEase(Ease.InBack).OnComplete(() => gameObject.SetActive(false));
    }

    private void LateUpdate()
    {
        if (target == null)
        {
            gameObject.SetActive(false);
            return;
        }
        FollowTarget();
    }

    private void FollowTarget()
    {
        transform.position = target.position + Vector3.up * heightAboveTarget;
        var cam = Camera.main;
        if (cam != null)
            transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position, Vector3.up);
    }

    private void OnDestroy()
    {
        transform.DOKill();
        hideTimer?.Kill();
    }
}
