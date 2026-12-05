using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

[RequireComponent(typeof(XRGrabInteractable))]
[RequireComponent(typeof(Rigidbody))]
public class Items : MonoBehaviour
{
    [Header("Item Data (Optional Preset)")]
    public SearchItemData itemData;

    [Header("Item Information")]
    public string itemName;

    [TextArea(2, 4)]
    public string description;

    [Header("Visual Representation")]
    public Sprite shirtIcon;
    public Texture shirtTexture;

    [Header("Gameplay Options")]
    [Tooltip("If true, checks immediately when grabbed. If false (default), the player must bring the item back to the NPC.")]
    public bool checkOnGrab = false;

    [Header("Reference")]
    public RequestorManager requestorManager;

    private XRGrabInteractable grabInteractable;
    private Rigidbody rb;

    public bool IsHeld => grabInteractable != null && grabInteractable.isSelected;

    private void Awake()
    {
        grabInteractable = GetComponent<XRGrabInteractable>();
        rb = GetComponent<Rigidbody>();

        // Shirts start as non-kinematic bodies with gravity off. Shirts in a hanger socket
        // are held by the socket; the others stay put because all constraints are frozen.
        // XRGrabInteractable remembers "not kinematic" when first selected, and
        // forceGravityOnDetach turns gravity on when released, so a dropped shirt falls
        // naturally without touching XRI internals.
        grabInteractable.forceGravityOnDetach = true;
        rb.isKinematic = false;
        rb.useGravity = false;
        rb.constraints = RigidbodyConstraints.FreezeAll;

        // Smooth motion at headset frame rates and no tunnelling through the floor when thrown.
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

        if (itemData != null)
        {
            if (string.IsNullOrEmpty(itemName)) itemName = itemData.itemName;
            if (string.IsNullOrEmpty(description)) description = itemData.description;
            if (shirtIcon == null) shirtIcon = itemData.itemIcon;
            if (shirtTexture == null) shirtTexture = itemData.itemTexture;
        }

        if (requestorManager == null)
        {
            requestorManager = FindFirstObjectByType<RequestorManager>();
        }
    }

    private void OnEnable()
    {
        grabInteractable.selectEntered.AddListener(HandleGrab);
    }

    private void OnDisable()
    {
        grabInteractable.selectEntered.RemoveListener(HandleGrab);
    }

    private void HandleGrab(SelectEnterEventArgs args)
    {
        // Free the shirt from the rack so it can move with the hand and fall when dropped.
        rb.constraints = RigidbodyConstraints.None;

        // Being placed in a hanger socket is not the player grabbing it
        if (args.interactorObject is XRSocketInteractor)
        {
            return;
        }

        if (!checkOnGrab)
        {
            // By default, gameplay requires bringing the shirt to the NPC
            return;
        }

        if (requestorManager == null)
        {
            Debug.LogError(name + ": RequestorManager not found.");
            return;
        }

        requestorManager.CheckItem(this);
    }
}
