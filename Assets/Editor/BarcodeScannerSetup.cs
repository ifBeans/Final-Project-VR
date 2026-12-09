using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Tools > Create Barcode Scanner
/// Adds a ready-to-use handheld barcode scanner on a small stand (with a socket) next to the NPC
/// in the open scene. The model is made of simple shapes; you can swap it for a nicer model later.
/// Ctrl+Z removes it.
/// </summary>
public static class BarcodeScannerSetup
{
    const string MaterialFolder = "Assets/Materials/Scanner";

    [MenuItem("Tools/Create Barcode Scanner")]
    static void Create()
    {
        // Place it next to the NPC, or at the Scene view's centre if there is no NPC.
        var npc = Object.FindFirstObjectByType<RequestorManager>();
        Vector3 basePos;
        Quaternion baseRot;
        if (npc != null)
        {
            basePos = npc.transform.position + npc.transform.right * 1.0f;
            baseRot = Quaternion.Euler(0f, npc.transform.eulerAngles.y, 0f);
        }
        else
        {
            var view = SceneView.lastActiveSceneView;
            basePos = view != null ? view.pivot : Vector3.zero;
            baseRot = Quaternion.identity;
        }

        var bodyMat = GetMaterial("Scanner_Body", "Universal Render Pipeline/Lit", new Color(0.98f, 0.70f, 0.20f));
        var gripMat = GetMaterial("Scanner_Grip", "Universal Render Pipeline/Lit", new Color(0.12f, 0.12f, 0.13f));
        var windowMat = GetMaterial("Scanner_Window", "Universal Render Pipeline/Unlit", new Color(1f, 0.15f, 0.15f));
        var laserMat = GetMaterial("Scanner_Laser", "Universal Render Pipeline/Unlit", new Color(1f, 0.1f, 0.1f));
        var standMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Street/Table_Wood.mat")
                       ?? GetMaterial("Scanner_Stand", "Universal Render Pipeline/Lit", new Color(0.45f, 0.28f, 0.16f));

        // ---- Stand with a socket on top
        var stand = new GameObject("Barcode Scanner Stand");
        stand.transform.SetPositionAndRotation(basePos, baseRot);
        AddCube(stand.transform, "Pillar", new Vector3(0f, 0.45f, 0f), new Vector3(0.3f, 0.9f, 0.3f), Quaternion.identity, standMat, keepCollider: true);

        var socketGo = new GameObject("Scanner Socket");
        socketGo.transform.SetParent(stand.transform, false);
        socketGo.transform.localPosition = new Vector3(0f, 0.97f, 0f);
        var trigger = socketGo.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 0.15f;

        // ---- Scanner
        var scanner = new GameObject("Barcode Scanner");
        scanner.transform.SetPositionAndRotation(socketGo.transform.position, socketGo.transform.rotation);

        var model = new GameObject("Model");
        model.transform.SetParent(scanner.transform, false);
        AddCube(model.transform, "Handle", Vector3.zero, new Vector3(0.035f, 0.11f, 0.045f), Quaternion.Euler(-15f, 0f, 0f), gripMat);
        AddCube(model.transform, "Head", new Vector3(0f, 0.07f, 0.035f), new Vector3(0.06f, 0.05f, 0.12f), Quaternion.identity, bodyMat);
        AddCube(model.transform, "Window", new Vector3(0f, 0.07f, 0.096f), new Vector3(0.05f, 0.035f, 0.004f), Quaternion.identity, windowMat);
        AddCube(model.transform, "Trigger", new Vector3(0f, 0.035f, 0.04f), new Vector3(0.012f, 0.025f, 0.012f), Quaternion.identity, gripMat);

        // Two simple colliders: handle and head.
        var handleCol = scanner.AddComponent<BoxCollider>();
        handleCol.center = Vector3.zero;
        handleCol.size = new Vector3(0.04f, 0.11f, 0.05f);
        var headCol = scanner.AddComponent<BoxCollider>();
        headCol.center = new Vector3(0f, 0.07f, 0.035f);
        headCol.size = new Vector3(0.06f, 0.05f, 0.12f);

        // Where the hand holds it, and where the laser starts.
        var gripAttach = new GameObject("Grip Attach");
        gripAttach.transform.SetParent(scanner.transform, false);

        var laserOrigin = new GameObject("Laser Origin");
        laserOrigin.transform.SetParent(scanner.transform, false);
        laserOrigin.transform.localPosition = new Vector3(0f, 0.07f, 0.1f);

        var line = laserOrigin.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.positionCount = 2;
        line.widthMultiplier = 0.004f;
        line.sharedMaterial = laserMat;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.enabled = false;

        var rb = scanner.AddComponent<Rigidbody>();
        rb.mass = 0.3f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

        var grab = scanner.AddComponent<XRGrabInteractable>();
        grab.attachTransform = gripAttach.transform;
        grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
        grab.throwOnDetach = true;
        grab.useDynamicAttach = false;

        var audio = scanner.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.spatialBlend = 1f;   // 3D sound
        audio.minDistance = 0.5f;
        audio.maxDistance = 10f;

        var bs = scanner.AddComponent<BarcodeScanner>();
        bs.laserOrigin = laserOrigin.transform;
        bs.laser = line;
        bs.audioSource = audio;
        bs.beepClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Course Library/Audio/FX/SFX_UI_Quick_1.ogg");
        bs.hoverClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/VRTemplateAssets/Audio/Button_14_hover.wav");
        bs.grabClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/VRTemplateAssets/Audio/Button_22_click.wav");

        // Socket holds the scanner from the start; bring it back near the stand to put it away.
        var socket = socketGo.AddComponent<XRSocketInteractor>();
        socket.startingSelectedInteractable = grab;
        socket.showInteractableHoverMeshes = true;
        socket.recycleDelayTime = 1f;

        Undo.RegisterCreatedObjectUndo(stand, "Create Barcode Scanner");
        Undo.RegisterCreatedObjectUndo(scanner, "Create Barcode Scanner");
        EditorSceneManager.MarkSceneDirty(scanner.scene);
        Selection.activeGameObject = scanner;
        Debug.Log("Barcode Scanner created next to the NPC. Move the stand where you want it and save the scene.");
    }

    static void AddCube(Transform parent, string name, Vector3 localPos, Vector3 scale, Quaternion localRot, Material mat, bool keepCollider = false)
    {
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = name;
        if (!keepCollider) Object.DestroyImmediate(cube.GetComponent<Collider>());
        cube.transform.SetParent(parent, false);
        cube.transform.localPosition = localPos;
        cube.transform.localRotation = localRot;
        cube.transform.localScale = scale;
        cube.GetComponent<Renderer>().sharedMaterial = mat;
    }

    static Material GetMaterial(string name, string shaderName, Color color)
    {
        string path = $"{MaterialFolder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder("Assets/Materials", "Scanner");
        mat = new Material(Shader.Find(shaderName) ?? Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }
}
