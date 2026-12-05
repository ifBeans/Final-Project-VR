using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

/// <summary>
/// Put on a Teleportation Anchor: teleporting onto it loads another scene (the next level).
/// With "Only After Win", the anchor stays hidden until the NPC has received the right item.
/// </summary>
[RequireComponent(typeof(TeleportationAnchor))]
public class LevelTeleport : MonoBehaviour
{
    [Tooltip("Name of the scene to load. It must be in File > Build Profiles > Scene List.")]
    public string sceneToLoad = "Level2_Samhui";

    [Tooltip("Hide this anchor until the NPC has received the requested item.")]
    public bool onlyAfterWin = true;

    public RequestorManager requestorManager;

    [Min(0f)]
    public float loadDelay = 0.5f;

    private TeleportationAnchor anchor;
    private bool loading;

    private void Awake()
    {
        anchor = GetComponent<TeleportationAnchor>();

        if (requestorManager == null)
        {
            requestorManager = FindFirstObjectByType<RequestorManager>();
        }

        // Subscribe here (not in OnEnable) so the anchor can still be shown after Start hides it.
        if (onlyAfterWin && requestorManager != null)
        {
            requestorManager.onDeliveryCompleted.AddListener(Show);
        }
    }

    private void Start()
    {
        if (onlyAfterWin && requestorManager != null && !requestorManager.IsGameWon)
        {
            gameObject.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        if (requestorManager != null)
        {
            requestorManager.onDeliveryCompleted.RemoveListener(Show);
        }
    }

    private void OnEnable()
    {
        anchor.teleporting.AddListener(OnTeleporting);
    }

    private void OnDisable()
    {
        anchor.teleporting.RemoveListener(OnTeleporting);
    }

    private void Show()
    {
        gameObject.SetActive(true);
    }

    private void OnTeleporting(TeleportingEventArgs args)
    {
        if (loading)
            return;

        loading = true;
        StartCoroutine(LoadNextLevel());
    }

    private IEnumerator LoadNextLevel()
    {
        yield return new WaitForSeconds(loadDelay);
        SceneManager.LoadScene(sceneToLoad);
    }
}
