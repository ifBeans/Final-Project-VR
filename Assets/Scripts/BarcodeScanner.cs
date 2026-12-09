using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Handheld barcode scanner (activation event).
/// Hold it and press the trigger: a laser comes out. Point it at an item (shirt or food):
/// it beeps, the controller vibrates, and a label with the item's name pops up above that item.
/// </summary>
[RequireComponent(typeof(XRGrabInteractable))]
public class BarcodeScanner : MonoBehaviour
{
    [Header("Laser")]
    public Transform laserOrigin;
    public LineRenderer laser;
    [Min(0.1f)] public float maxDistance = 3f;
    [Tooltip("Laser thickness in metres.")]
    [Min(0.001f)] public float laserWidth = 0.01f;
    public LayerMask scanMask = ~0;
    public Color laserColor = new Color(1f, 0.1f, 0.1f);
    public Color laserHitColor = new Color(0.2f, 1f, 0.3f);

    [Header("Audio (3D)")]
    public AudioSource audioSource;
    public AudioClip beepClip;
    public AudioClip hoverClip;
    public AudioClip grabClip;

    [Header("Haptics on scan")]
    [Range(0f, 1f)] public float scanHapticAmplitude = 0.6f;
    public float scanHapticDuration = 0.1f;

    [Header("Info label")]
    public float labelSeconds = 3f;
    public float labelHeightAboveItem = 0.12f;
    [Tooltip("Seconds before the same item can be scanned again.")]
    public float rescanCooldown = 1f;

    private XRGrabInteractable grab;
    private HapticImpulsePlayer holderHaptics;
    private bool scanning;
    private Items lastScanned;   // item under the laser right now
    private Items lastLabeled;   // item whose label was shown last
    private float lastScanTime = -10f;
    private ScanInfoLabel label;
    private MaterialPropertyBlock laserBlock;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        if (laserOrigin == null) laserOrigin = transform;
        if (laser != null)
        {
            laser.enabled = false;
            laser.widthMultiplier = laserWidth;
            laser.useWorldSpace = true;
            laser.positionCount = 2;
        }
        laserBlock = new MaterialPropertyBlock();
    }

    private void OnEnable()
    {
        grab.activated.AddListener(OnActivated);
        grab.deactivated.AddListener(OnDeactivated);
        grab.hoverEntered.AddListener(OnHoverEntered);
        grab.selectEntered.AddListener(OnSelectEntered);
        grab.selectExited.AddListener(OnSelectExited);
    }

    private void OnDisable()
    {
        grab.activated.RemoveListener(OnActivated);
        grab.deactivated.RemoveListener(OnDeactivated);
        grab.hoverEntered.RemoveListener(OnHoverEntered);
        grab.selectEntered.RemoveListener(OnSelectEntered);
        grab.selectExited.RemoveListener(OnSelectExited);
        StopScanning();
    }

    // Audio feedback when a hand points at / picks up the scanner (not when the stand's socket holds it).
    private void OnHoverEntered(HoverEnterEventArgs args)
    {
        if (args.interactorObject is XRSocketInteractor) return;
        Play(hoverClip);
    }

    private void OnSelectEntered(SelectEnterEventArgs args)
    {
        if (args.interactorObject is XRSocketInteractor) return;
        Play(grabClip);
    }

    private void OnSelectExited(SelectExitEventArgs args)
    {
        StopScanning();
    }

    private void OnActivated(ActivateEventArgs args)
    {
        // Haptics of the controller holding the scanner.
        holderHaptics = args.interactorObject.transform.GetComponentInParent<HapticImpulsePlayer>();
        scanning = true;
        lastScanned = null;
        if (laser != null) laser.enabled = true;
        Debug.Log("[BarcodeScanner] Trigger pressed: laser on.");
        if (laser == null) Debug.LogWarning("[BarcodeScanner] No Line Renderer assigned to 'Laser', so no laser can be drawn.");
    }

    private void OnDeactivated(DeactivateEventArgs args)
    {
        StopScanning();
    }

    private void StopScanning()
    {
        scanning = false;
        if (laser != null) laser.enabled = false;
    }

    private void Update()
    {
        if (!scanning) return;

        Vector3 origin = laserOrigin.position;
        Vector3 direction = laserOrigin.forward;
        float distance = maxDistance;
        Items hitItem = null;

        var hits = Physics.RaycastAll(origin, direction, maxDistance, scanMask, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var hit in hits)
        {
            if (hit.collider.transform.IsChildOf(transform)) continue;   // ignore the scanner itself
            distance = hit.distance;
            hitItem = hit.collider.GetComponentInParent<Items>();
            break;
        }

        if (laser != null)
        {
            laser.positionCount = 2;
            laser.SetPosition(0, origin);
            laser.SetPosition(1, origin + direction * distance);
            laser.GetPropertyBlock(laserBlock);
            laserBlock.SetColor(BaseColorId, hitItem != null ? laserHitColor : laserColor);
            laser.SetPropertyBlock(laserBlock);
        }

        if (hitItem == null)
        {
            lastScanned = null;
            return;
        }

        if (hitItem == lastScanned) return;          // laser is still on the same item
        lastScanned = hitItem;
        if (hitItem == lastLabeled && Time.time - lastScanTime < rescanCooldown) return;
        Scan(hitItem);
    }

    private void Scan(Items item)
    {
        lastLabeled = item;
        lastScanTime = Time.time;

        Play(beepClip);
        if (holderHaptics != null) holderHaptics.SendHapticImpulse(scanHapticAmplitude, scanHapticDuration);

        if (label == null) label = ScanInfoLabel.Create();
        label.Show(item, labelSeconds, labelHeightAboveItem);
    }

    private void Play(AudioClip clip)
    {
        if (audioSource != null && clip != null) audioSource.PlayOneShot(clip);
    }
}
