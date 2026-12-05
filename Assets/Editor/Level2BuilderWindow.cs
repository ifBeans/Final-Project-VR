using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

/// <summary>
/// Tools > Level 2 Builder
///  A) In Level 1: adds a "Level 2" teleport anchor in front of Samhui Restaurant that appears after the win.
///  B) Copies Level 1 into a new scene and turns it into Level 2: Samhui doors open, Dotumal door closed with an
///     invisible wall, shirts removed, NPC moved into the restaurant, food items on tables, player starts outside.
/// </summary>
public class Level2BuilderWindow : EditorWindow
{
    [Serializable]
    public class FoodEntry
    {
        public GameObject prefab;
        public string itemName;
        [TextArea(1, 3)] public string description;
    }

    [SerializeField] SceneAsset level1Scene;
    [SerializeField] string level2ScenePath = "Assets/Scenes/Level2_Samhui.unity";
    [SerializeField] string restaurantName = "SamhuiRestaurant";
    [SerializeField] string closedShopName = "DotumalWomen'sClothing";
    [SerializeField] string nextLevelLabel = "Level 2";

    [SerializeField] float doorOpenAngle = 90f;
    [Tooltip("Turn the NPC by this much if it ends up facing the wrong way (e.g. 180).")]
    [SerializeField] float npcExtraYaw = 0f;

    [SerializeField] List<DefaultAsset> foodFolders = new List<DefaultAsset>();
    [SerializeField] List<FoodEntry> foods = new List<FoodEntry>();
    [Tooltip("Largest side of each food item, in metres.")]
    [SerializeField] float foodSize = 0.25f;
    [SerializeField] int foodsPerTable = 2;
    [Tooltip("Give each food its own socket on the table, like the shirt hangers in Level 1, so it can be put back.")]
    [SerializeField] bool addFoodSockets = true;

    [Tooltip("Tables to use, in turn. Leave empty for simple wooden tables.")]
    [SerializeField] List<GameObject> tablePrefabs = new List<GameObject>();
    [Tooltip("Scale each table so its top is at Table Height (keeps proportions).")]
    [SerializeField] bool normalizeTableHeight = true;
    [SerializeField] float tableHeight = 0.75f;
    [SerializeField] bool addChairs = true;
    [SerializeField] List<GameObject> chairPrefabs = new List<GameObject>();
    [Tooltip("Turn every chair by this much if they face away from the table (e.g. 180).")]
    [SerializeField] float chairYawOffset = 0f;

    Vector2 scroll;

    [MenuItem("Tools/Level 2 Builder")]
    static void Open() => GetWindow<Level2BuilderWindow>("Level 2 Builder");

    void OnEnable()
    {
        if (level1Scene == null)
            level1Scene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/SampleScene.unity");
        if (tablePrefabs.Count == 0 && chairPrefabs.Count == 0) AutoFindFurniture();
    }

    void AutoFindFurniture()
    {
        const string folder = "Assets/Tables and Chairs/Prefabs";
        if (!AssetDatabase.IsValidFolder(folder)) return;
        var prefabs = AssetDatabase.FindAssets("t:Prefab", new[] { folder })
            .Select(guid => AssetDatabase.GUIDToAssetPath(guid))
            .Select(path => AssetDatabase.LoadAssetAtPath<GameObject>(path))
            .Where(p => p != null)
            .OrderBy(p => p.name)
            .ToList();
        tablePrefabs = prefabs.Where(p => p.name.StartsWith("Table")).ToList();
        chairPrefabs = prefabs.Where(p => p.name.StartsWith("Chair")).ToList();
    }

    void OnGUI()
    {
        var so = new SerializedObject(this);
        scroll = EditorGUILayout.BeginScrollView(scroll);

        EditorGUILayout.LabelField("Scenes and buildings", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(so.FindProperty(nameof(level1Scene)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(level2ScenePath)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(restaurantName)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(closedShopName)));

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("A. Level 1: Next Level anchor", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Open Level 1, then press this. A teleport anchor appears in front of the restaurant " +
                                "after the NPC gets the right shirt; teleporting onto it loads Level 2.", MessageType.None);
        EditorGUILayout.PropertyField(so.FindProperty(nameof(nextLevelLabel)));
        if (GUILayout.Button("Add 'Next Level' anchor to the open scene"))
        {
            so.ApplyModifiedProperties();
            AddNextLevelAnchor();
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("B. Create Level 2", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(so.FindProperty(nameof(doorOpenAngle)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(npcExtraYaw)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(foodFolders)), true);
        if (GUILayout.Button("Fill food list from folders"))
        {
            so.ApplyModifiedProperties();
            FillFoodsFromFolder();
            so.Update();
        }
        EditorGUILayout.PropertyField(so.FindProperty(nameof(foods)), true);
        EditorGUILayout.PropertyField(so.FindProperty(nameof(foodSize)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(foodsPerTable)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(addFoodSockets)));

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Tables and chairs", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(so.FindProperty(nameof(tablePrefabs)), true);
        EditorGUILayout.PropertyField(so.FindProperty(nameof(normalizeTableHeight)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(tableHeight)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(addChairs)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(chairPrefabs)), true);
        EditorGUILayout.PropertyField(so.FindProperty(nameof(chairYawOffset)));
        if (GUILayout.Button("Auto-find 'Tables and Chairs' pack")) { AutoFindFurniture(); so.Update(); }

        EditorGUILayout.Space();
        if (GUILayout.Button("Create Level 2 scene", GUILayout.Height(30)))
        {
            so.ApplyModifiedProperties();
            CreateLevel2();
        }

        EditorGUILayout.EndScrollView();
        so.ApplyModifiedProperties();
    }

    // ---------------------------------------------------------------- A. Next Level anchor

    void AddNextLevelAnchor()
    {
        var restaurant = FindRestaurant();
        if (restaurant == null) { Fail($"No '{restaurantName}' with an Open_Door child found in the open scene."); return; }

        var template = FindAnchorTemplate(preferResetAnchor: true);
        if (template == null) { Fail("No Teleportation Anchor found in the open scene to copy."); return; }

        foreach (var old in FindAll<LevelTeleport>().ToList()) Undo.DestroyObjectImmediate(old.gameObject);

        var info = MeasureRestaurant(restaurant);
        var anchor = Instantiate(template, template.transform.parent);
        anchor.name = "Next Level Anchor";
        foreach (var reset in anchor.GetComponentsInChildren<ResetGameOnTeleport>(true)) DestroyImmediate(reset);
        foreach (var lt in anchor.GetComponentsInChildren<LevelTeleport>(true)) DestroyImmediate(lt);

        anchor.transform.SetPositionAndRotation(
            new Vector3(info.doorCenter.x, template.transform.position.y, info.facadeZ + info.dirToStreet * 2f),
            Quaternion.LookRotation(new Vector3(0f, 0f, -info.dirToStreet)));   // face the restaurant after teleporting

        var lvl = anchor.AddComponent<LevelTeleport>();
        lvl.sceneToLoad = Path.GetFileNameWithoutExtension(level2ScenePath);
        lvl.onlyAfterWin = true;
        lvl.requestorManager = FindAll<RequestorManager>().FirstOrDefault();

        foreach (var text in anchor.GetComponentsInChildren<TMP_Text>(true)) text.text = nextLevelLabel;

        Undo.RegisterCreatedObjectUndo(anchor, "Add Next Level Anchor");
        EditorSceneManager.MarkSceneDirty(anchor.scene);
        Selection.activeGameObject = anchor;

        string blockers = string.Join(", ", InvisibleWallsBlocking(info).Select(c => c.name));
        Debug.Log("Level 2 Builder: added 'Next Level Anchor' in front of " + restaurant.name +
                  (blockers.Length > 0 ? $". Check these invisible walls, they may block teleporting there: {blockers}" : "."));
    }

    // ---------------------------------------------------------------- B. Level 2

    void CreateLevel2()
    {
        if (level1Scene == null) { Fail("Assign the Level 1 scene."); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        string src = AssetDatabase.GetAssetPath(level1Scene);
        if (src == level2ScenePath) { Fail("Level 2 path must be different from Level 1."); return; }

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(level2ScenePath) != null)
        {
            if (!EditorUtility.DisplayDialog("Level 2 Builder", $"{level2ScenePath} already exists. Replace it with a fresh copy of Level 1?", "Replace", "Cancel"))
                return;
            AssetDatabase.DeleteAsset(level2ScenePath);
        }
        if (!AssetDatabase.CopyAsset(src, level2ScenePath)) { Fail($"Could not copy {src} to {level2ScenePath}."); return; }

        var scene = EditorSceneManager.OpenScene(level2ScenePath, OpenSceneMode.Single);
        var log = new List<string>();

        var restaurant = FindRestaurant();
        if (restaurant == null) { Fail($"No '{restaurantName}' with an Open_Door child found. Did you save Level 1 after building the street?"); return; }
        var info = MeasureRestaurant(restaurant);

        // No Next Level anchor in Level 2.
        foreach (var lt in FindAll<LevelTeleport>().ToList()) DestroyImmediate(lt.gameObject);

        OpenRestaurantDoors(restaurant, log);
        AddRestaurantColliders(restaurant, log);
        CloseShop(log);
        RemoveLevel1Items(log);

        var manager = FindAll<RequestorManager>().FirstOrDefault();
        if (manager != null) MoveNpc(manager, info, log);
        else log.Add("WARNING: no RequestorManager (NPC) found.");

        var items = PlaceFood(restaurant, info, manager, log);
        if (manager != null)
        {
            manager.availableItems = items;
            EditorUtility.SetDirty(manager);
        }

        AddRestaurantAnchors(info, log);
        MovePlayerStart(info, log);

        foreach (var wall in InvisibleWallsBlocking(info))
        {
            wall.enabled = false;
            log.Add($"Disabled invisible wall '{wall.name}' because it blocked the restaurant entrance. Check it.");
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AddToBuildSettings(src);
        AddToBuildSettings(level2ScenePath);
        log.Add($"Saved {level2ScenePath} and added both levels to the Build Settings scene list.");

        Debug.Log("Level 2 Builder:\n- " + string.Join("\n- ", log));
        EditorUtility.DisplayDialog("Level 2 Builder", "Level 2 created. Details are in the Console.", "OK");
    }

    void OpenRestaurantDoors(GameObject restaurant, List<string> log)
    {
        var openDoor = restaurant.transform.Find("Open_Door");
        int count = 0;
        foreach (Transform leaf in openDoor)
        {
            // R leaves extend +X from their hinge, L leaves -X: these signs swing both inwards.
            float sign = leaf.name.StartsWith("MainDoor_R") ? 1f : leaf.name.StartsWith("MainDoor_L") ? -1f : 0f;
            if (sign == 0f) continue;
            leaf.localRotation = Quaternion.Euler(0f, sign * doorOpenAngle, 0f) * leaf.localRotation;
            count++;
        }
        log.Add($"Opened {count} door leaves of {restaurant.name} by {doorOpenAngle} degrees.");
    }

    void AddRestaurantColliders(GameObject restaurant, List<string> log)
    {
        // Street Builder gave each shop one box collider over the whole building: that would block the entrance.
        foreach (var box in restaurant.GetComponents<BoxCollider>()) DestroyImmediate(box);

        var openDoor = restaurant.transform.Find("Open_Door");
        int added = 0;
        foreach (var mr in restaurant.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (openDoor != null && mr.transform.IsChildOf(openDoor)) continue;   // keep the doorway free
            if (mr.GetComponent<Collider>() != null) continue;
            mr.gameObject.AddComponent<MeshCollider>();
            added++;
        }
        log.Add($"Restaurant: removed the whole-building box collider, added {added} mesh colliders to walls and floor.");
    }

    void CloseShop(List<string> log)
    {
        var shop = AllTransforms().FirstOrDefault(t => t.name == closedShopName);
        if (shop == null) { log.Add($"WARNING: '{closedShopName}' not found, shop not closed."); return; }

        var mainDoor = shop.Find("MainDoor");
        Bounds doorBounds;
        if (mainDoor != null)
        {
            mainDoor.gameObject.SetActive(true);
            foreach (var t in mainDoor.GetComponentsInChildren<Transform>(true)) t.gameObject.SetActive(true);
            if (!TryGetBounds(new[] { mainDoor.gameObject }, out doorBounds))
                doorBounds = new Bounds(mainDoor.position + Vector3.up * 1.1f, new Vector3(1.2f, 2.2f, 0.2f));
        }
        else
        {
            log.Add($"WARNING: '{closedShopName}' has no MainDoor child; invisible wall placed at the shop front centre.");
            TryGetBounds(new[] { shop.gameObject }, out var shopB);
            doorBounds = new Bounds(new Vector3(shopB.center.x, shopB.min.y + 1.1f, shopB.max.z), new Vector3(2f, 2.2f, 0.2f));
        }

        var existingWall = AllTransforms().FirstOrDefault(t => t.name.StartsWith("InvisibleWall"));
        var parent = existingWall != null ? existingWall.parent : null;

        var wall = new GameObject("InvisibleWall (Closed Shop Door)");
        if (existingWall != null) wall.layer = existingWall.gameObject.layer;
        wall.transform.position = doorBounds.center;
        if (parent != null) wall.transform.SetParent(parent, true);
        var col = wall.AddComponent<BoxCollider>();
        var size = new Vector3(Mathf.Max(doorBounds.size.x, 1f) + 0.4f, Mathf.Max(doorBounds.size.y, 2.4f) + 0.2f, Mathf.Max(doorBounds.size.z, 0.1f) + 0.4f);
        var s = wall.transform.lossyScale;
        col.size = new Vector3(size.x / Mathf.Abs(s.x), size.y / Mathf.Abs(s.y), size.z / Mathf.Abs(s.z));

        // Nobody should teleport into the closed shop.
        int hidden = 0;
        if (TryGetBounds(new[] { shop.gameObject }, out var b))
        {
            b.Expand(new Vector3(0f, 2f, 0f));
            foreach (var anchor in FindAll<TeleportationAnchor>())
            {
                if (anchor.GetComponent<ResetGameOnTeleport>() != null) continue;
                if (b.Contains(anchor.transform.position)) { anchor.gameObject.SetActive(false); hidden++; }
            }
        }
        log.Add($"Closed '{closedShopName}': door shown, invisible wall added, {hidden} teleport anchors inside it disabled.");
    }

    void RemoveLevel1Items(List<string> log)
    {
        int removed = 0;
        var roots = AllTransforms()
            .Where(t => t.name.StartsWith("Shirt on Hanger") || t.name.StartsWith("clothes-rack"))
            .Select(t => t.gameObject).ToList();
        foreach (var go in roots) removed += SafeRemove(go);
        foreach (var item in FindAll<Items>().ToList()) removed += SafeRemove(item.gameObject);
        log.Add($"Removed {removed} Level 1 shirts, hangers and racks.");
    }

    void MoveNpc(RequestorManager manager, RestaurantInfo info, List<string> log)
    {
        var npc = manager.transform;
        float z = Mathf.Lerp(info.backZ, info.facadeZ, 0.25f);    // near the back wall
        npc.position = new Vector3(info.bounds.center.x, npc.position.y, z);
        float yaw = (info.dirToStreet > 0f ? 0f : 180f) + npcExtraYaw;   // face the door
        npc.rotation = Quaternion.Euler(0f, yaw, 0f);
        log.Add($"Moved {npc.name} into the restaurant (set NPC Extra Yaw to 180 and rebuild if it faces the wall).");
    }

    List<Items> PlaceFood(GameObject restaurant, RestaurantInfo info, RequestorManager manager, List<string> log)
    {
        var created = new List<Items>();
        var list = foods.Where(f => f != null && f.prefab != null).ToList();
        if (list.Count == 0) { log.Add("WARNING: food list is empty, no items placed. Fill it and create Level 2 again."); return created; }

        var parent = new GameObject("Level 2 Food & Tables").transform;
        int perTable = Mathf.Max(1, foodsPerTable);
        int tableCount = Mathf.CeilToInt(list.Count / (float)perTable);
        int rows = tableCount > 4 ? 2 : 1;
        int perRow = Mathf.CeilToInt(tableCount / (float)rows);

        float xMin = info.bounds.min.x + 1.2f, xMax = info.bounds.max.x - 1.2f;
        var woodMat = WoodMaterial();
        int foodIndex = 0;

        for (int t = 0; t < tableCount; t++)
        {
            int row = t / perRow, col = t % perRow;
            float x = perRow == 1 ? (xMin + xMax) * 0.5f : Mathf.Lerp(xMin, xMax, col / (float)(perRow - 1));
            float depth = rows == 1 ? 0.6f : (row == 0 ? 0.5f : 0.72f);
            float z = Mathf.Lerp(info.backZ, info.facadeZ, depth);
            var table = CreateTable(parent, new Vector3(x, info.floorY, z), t, woodMat, out float tableScale);
            table.name = $"Table {t + 1}";
            TryGetBounds(new[] { table }, out var tb);
            bool longAlongX = tb.size.x >= tb.size.z;

            if (addChairs) AddChairs(table.transform, tb, longAlongX, tableScale, t);

            // Spread the food along the long side of the tabletop.
            float halfLong = (longAlongX ? tb.extents.x : tb.extents.z) * 0.5f;
            for (int k = 0; k < perTable && foodIndex < list.Count; k++, foodIndex++)
            {
                float offset = perTable == 1 ? 0f : Mathf.Lerp(-halfLong, halfLong, k / (float)(perTable - 1));
                var spot = longAlongX
                    ? new Vector3(tb.center.x + offset, tb.max.y, tb.center.z)
                    : new Vector3(tb.center.x, tb.max.y, tb.center.z + offset);
                created.Add(CreateFoodItem(list[foodIndex], parent, spot, manager));
            }
        }
        log.Add($"Placed {created.Count} food items on {tableCount} tables.");
        return created;
    }

    Items CreateFoodItem(FoodEntry entry, Transform parent, Vector3 topCenter, RequestorManager manager)
    {
        var food = (GameObject)PrefabUtility.InstantiatePrefab(entry.prefab, parent);
        food.transform.SetPositionAndRotation(Vector3.zero, entry.prefab.transform.rotation);

        if (TryGetBounds(new[] { food }, out var b0))
        {
            float largest = Mathf.Max(b0.size.x, b0.size.y, b0.size.z);
            if (largest > 0.0001f) food.transform.localScale = entry.prefab.transform.localScale * (foodSize / largest);
        }
        if (TryGetBounds(new[] { food }, out var b))
        {
            food.transform.position += new Vector3(topCenter.x - b.center.x, topCenter.y + 0.005f - b.min.y, topCenter.z - b.center.z);
            b.center += new Vector3(topCenter.x - b.center.x, topCenter.y + 0.005f - b.min.y, topCenter.z - b.center.z);
        }

        // Grabbable needs colliders; mesh colliders on a moving Rigidbody must be convex.
        foreach (var mc in food.GetComponentsInChildren<MeshCollider>(true)) mc.convex = true;
        if (food.GetComponentInChildren<Collider>() == null)
        {
            var box = food.AddComponent<BoxCollider>();
            box.center = food.transform.InverseTransformPoint(b.center);
            var s = food.transform.lossyScale;
            box.size = new Vector3(b.size.x / Mathf.Abs(s.x), b.size.y / Mathf.Abs(s.y), b.size.z / Mathf.Abs(s.z));
        }

        var item = food.GetComponent<Items>();
        if (item == null) item = food.AddComponent<Items>();   // also adds XRGrabInteractable and Rigidbody
        var grab = food.GetComponent<XRGrabInteractable>();
        grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
        grab.throwOnDetach = true;

        string itemName = string.IsNullOrWhiteSpace(entry.itemName) ? Pretty(entry.prefab.name) : entry.itemName;
        item.itemName = itemName;
        item.description = string.IsNullOrWhiteSpace(entry.description) ? "a " + itemName.ToLower() : entry.description;
        item.requestorManager = manager;
        food.name = itemName;

        if (addFoodSockets) AddFoodSocket(food, grab, b, parent, itemName);
        return item;
    }

    /// <summary>
    /// A socket at the food's spot on the table that holds it from the start (like the hangers in Level 1).
    /// The socket sits exactly at the food's pivot, so the food snaps back to the same place when returned.
    /// </summary>
    void AddFoodSocket(GameObject food, XRGrabInteractable grab, Bounds foodBounds, Transform parent, string itemName)
    {
        var socketGo = new GameObject($"{itemName} Socket");
        socketGo.transform.SetParent(parent, false);
        socketGo.transform.SetPositionAndRotation(food.transform.position, food.transform.rotation);

        var trigger = socketGo.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.center = socketGo.transform.InverseTransformPoint(foodBounds.center);
        trigger.radius = Mathf.Max(foodSize * 0.6f, 0.12f);

        var socket = socketGo.AddComponent<XRSocketInteractor>();
        socket.startingSelectedInteractable = grab;
        socket.showInteractableHoverMeshes = true;   // ghost preview when you bring the food back
        socket.recycleDelayTime = 1f;                 // same as the hangers: no instant re-snap after grabbing
    }

    GameObject CreateTable(Transform parent, Vector3 floorPos, int index, Material wood, out float scale)
    {
        scale = 1f;
        var prefabs = tablePrefabs.Where(p => p != null).ToList();
        if (prefabs.Count > 0)
        {
            var prefab = prefabs[index % prefabs.Count];
            var t = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            t.transform.SetPositionAndRotation(floorPos, prefab.transform.rotation);

            if (TryGetBounds(new[] { t }, out var b0) && normalizeTableHeight && b0.size.y > 0.01f)
            {
                scale = tableHeight / b0.size.y;
                t.transform.localScale = prefab.transform.localScale * scale;
            }
            // Stand the table on the floor.
            if (TryGetBounds(new[] { t }, out var b))
                t.transform.position += Vector3.up * (floorPos.y - b.min.y);

            // Colliders so dropped food lands on the table instead of falling through.
            foreach (var mr in t.GetComponentsInChildren<MeshRenderer>(true))
                if (mr.GetComponent<Collider>() == null) mr.gameObject.AddComponent<MeshCollider>();

            GameObjectUtility.SetStaticEditorFlags(t, StaticEditorFlags.BatchingStatic);
            return t;
        }

        var root = new GameObject("Table");
        root.transform.SetParent(parent, false);
        root.transform.position = floorPos;
        AddCube(root.transform, "Top", new Vector3(0f, 0.74f, 0f), new Vector3(1.1f, 0.05f, 0.7f), wood);
        foreach (var x in new[] { -0.5f, 0.5f })
            foreach (var z in new[] { -0.3f, 0.3f })
                AddCube(root.transform, "Leg", new Vector3(x, 0.36f, z), new Vector3(0.06f, 0.72f, 0.06f), wood);
        GameObjectUtility.SetStaticEditorFlags(root, StaticEditorFlags.BatchingStatic);
        return root;
    }

    /// <summary>One chair on each long side of the table, facing it.</summary>
    void AddChairs(Transform table, Bounds tb, bool longAlongX, float scale, int index)
    {
        var prefabs = chairPrefabs.Where(p => p != null).ToList();
        if (prefabs.Count == 0) return;
        var prefab = prefabs[index % prefabs.Count];

        foreach (float side in new[] { -1f, 1f })
        {
            var chair = (GameObject)PrefabUtility.InstantiatePrefab(prefab, table.parent);
            chair.name = $"{table.name} Chair";
            chair.transform.localScale = prefab.transform.localScale * scale;

            var toTable = longAlongX ? new Vector3(0f, 0f, -side) : new Vector3(-side, 0f, 0f);
            chair.transform.rotation = Quaternion.LookRotation(toTable) * Quaternion.Euler(0f, chairYawOffset, 0f) * prefab.transform.rotation;
            chair.transform.position = Vector3.zero;

            TryGetBounds(new[] { chair }, out var cb);
            float chairDepth = longAlongX ? cb.size.z : cb.size.x;
            float tableHalf = longAlongX ? tb.extents.z : tb.extents.x;
            float distance = tableHalf + chairDepth * 0.5f + 0.1f;
            var target = tb.center + (longAlongX ? new Vector3(0f, 0f, side * distance) : new Vector3(side * distance, 0f, 0f));
            chair.transform.position += new Vector3(target.x - cb.center.x, tb.min.y - cb.min.y, target.z - cb.center.z);

            foreach (var mr in chair.GetComponentsInChildren<MeshRenderer>(true))
                if (mr.GetComponent<Collider>() == null) mr.gameObject.AddComponent<MeshCollider>();
            GameObjectUtility.SetStaticEditorFlags(chair, StaticEditorFlags.BatchingStatic);
        }
    }

    static void AddCube(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
    {
        var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
        c.name = name;
        c.transform.SetParent(parent, false);
        c.transform.localPosition = localPos;
        c.transform.localScale = scale;
        c.GetComponent<Renderer>().sharedMaterial = mat;
        GameObjectUtility.SetStaticEditorFlags(c, StaticEditorFlags.BatchingStatic);
    }

    void AddRestaurantAnchors(RestaurantInfo info, List<string> log)
    {
        var template = FindAnchorTemplate(preferResetAnchor: false);
        if (template == null) { log.Add("WARNING: no plain teleport anchor to copy; add anchors in the restaurant by hand."); return; }

        var facing = Quaternion.LookRotation(new Vector3(0f, 0f, -info.dirToStreet));
        float y = template.transform.position.y;

        var inside = Instantiate(template, template.transform.parent);
        inside.name = "Teleport Anchor (Samhui Inside)";
        inside.SetActive(true);
        inside.transform.SetPositionAndRotation(new Vector3(info.doorCenter.x, y, Mathf.Lerp(info.backZ, info.facadeZ, 0.88f)), facing);

        var front = Instantiate(template, template.transform.parent);
        front.name = "Teleport Anchor (Samhui Front)";
        front.SetActive(true);
        front.transform.SetPositionAndRotation(new Vector3(info.doorCenter.x, y, info.facadeZ + info.dirToStreet * 2f), facing);

        log.Add("Added teleport anchors just inside and in front of the restaurant door.");
    }

    void MovePlayerStart(RestaurantInfo info, List<string> log)
    {
        var origin = FindAll<XROrigin>().FirstOrDefault();
        if (origin == null) { log.Add("WARNING: no XR Origin found."); return; }
        var t = origin.transform;
        t.SetPositionAndRotation(
            new Vector3(info.doorCenter.x, t.position.y, info.facadeZ + info.dirToStreet * 3f),
            Quaternion.LookRotation(new Vector3(0f, 0f, -info.dirToStreet)));
        log.Add("Player now starts on the street, facing the restaurant door.");
    }

    // ---------------------------------------------------------------- measuring & helpers

    struct RestaurantInfo
    {
        public Bounds bounds;
        public Vector3 doorCenter;
        public float dirToStreet;   // +1 / -1 along Z
        public float facadeZ, backZ, floorY;
    }

    RestaurantInfo MeasureRestaurant(GameObject restaurant)
    {
        var info = new RestaurantInfo();
        TryGetBounds(new[] { restaurant }, out info.bounds);
        var openDoor = restaurant.transform.Find("Open_Door");
        info.doorCenter = openDoor != null && TryGetBounds(new[] { openDoor.gameObject }, out var db) ? db.center : info.bounds.center;
        info.dirToStreet = info.doorCenter.z >= info.bounds.center.z ? 1f : -1f;
        info.facadeZ = info.dirToStreet > 0f ? info.bounds.max.z : info.bounds.min.z;
        info.backZ = info.dirToStreet > 0f ? info.bounds.min.z : info.bounds.max.z;
        info.floorY = info.bounds.min.y;
        return info;
    }

    GameObject FindRestaurant()
    {
        var candidates = AllTransforms()
            .Where(t => t.name.StartsWith(restaurantName) && !t.name.Contains("Diorama") && t.Find("Open_Door") != null)
            .Select(t => t.gameObject).ToList();
        if (candidates.Count == 0) return null;
        var origin = FindAll<XROrigin>().FirstOrDefault();
        var p = origin != null ? origin.transform.position : Vector3.zero;
        return candidates.OrderBy(c => (c.transform.position - p).sqrMagnitude).First();
    }

    static GameObject FindAnchorTemplate(bool preferResetAnchor)
    {
        var anchors = FindAll<TeleportationAnchor>().ToList();
        if (preferResetAnchor)
        {
            var reset = anchors.FirstOrDefault(a => a.GetComponent<ResetGameOnTeleport>() != null);
            if (reset != null) return reset.gameObject;
        }
        var plain = anchors.FirstOrDefault(a => a.GetComponent<ResetGameOnTeleport>() == null &&
                                                a.GetComponent<LevelTeleport>() == null && a.gameObject.activeInHierarchy);
        return plain != null ? plain.gameObject : anchors.FirstOrDefault()?.gameObject;
    }

    IEnumerable<Collider> InvisibleWallsBlocking(RestaurantInfo info)
    {
        var approach = new Bounds(
            new Vector3(info.doorCenter.x, info.floorY + 1f, info.facadeZ + info.dirToStreet * 1.5f),
            new Vector3(1.5f, 2f, 3f));
        return AllTransforms()
            .Where(t => t.name.StartsWith("InvisibleWall") && t.name != "InvisibleWall (Closed Shop Door)")
            .SelectMany(t => t.GetComponents<Collider>())
            .Where(c => c.enabled && c.bounds.Intersects(approach))
            .ToList();
    }

    static int SafeRemove(GameObject go)
    {
        if (go == null) return 0;
        // Children of a prefab instance can't be deleted in a scene: hide them instead.
        if (PrefabUtility.IsPartOfPrefabInstance(go) && !PrefabUtility.IsOutermostPrefabInstanceRoot(go))
        {
            go.SetActive(false);
            return 1;
        }
        DestroyImmediate(go);
        return 1;
    }

    void FillFoodsFromFolder()
    {
        var folders = foodFolders.Where(f => f != null).Select(f => AssetDatabase.GetAssetPath(f))
            .Where(path => AssetDatabase.IsValidFolder(path)).ToArray();
        if (folders.Length == 0) { Fail("Drag one or more food prefab folders into Food Folders first."); return; }
        var prefabs = AssetDatabase.FindAssets("t:Prefab", folders)
            .Select(guid => AssetDatabase.GUIDToAssetPath(guid))
            .Select(path => AssetDatabase.LoadAssetAtPath<GameObject>(path))
            .Where(p => p != null)
            .ToList();
        foreach (var p in prefabs)
        {
            if (foods.Any(f => f.prefab == p)) continue;
            foods.Add(new FoodEntry { prefab = p, itemName = Pretty(p.name), description = "" });
        }
    }

    static string Pretty(string name)
    {
        name = Regex.Replace(name, @"^(SM_|Prefab_|PF_)", "");
        name = name.Replace('_', ' ').Replace('-', ' ');
        name = Regex.Replace(name, "([a-z])([A-Z])", "$1 $2");
        name = Regex.Replace(name, @"\s+\d+$", "");
        return Regex.Replace(name, @"\s+", " ").Trim();
    }

    static Material WoodMaterial()
    {
        const string folder = "Assets/Materials/Street";
        string path = folder + "/Table_Wood.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Materials", "Street");
        mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Table_Wood" };
        mat.SetColor("_BaseColor", new Color(0.45f, 0.28f, 0.16f));
        mat.SetFloat("_Smoothness", 0.25f);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    static void AddToBuildSettings(string path)
    {
        var scenes = EditorBuildSettings.scenes.ToList();
        if (scenes.Any(s => s.path == path)) return;
        scenes.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    static IEnumerable<Transform> AllTransforms() =>
        SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true));

    static IEnumerable<T> FindAll<T>() where T : Component =>
        SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true));

    static bool TryGetBounds(IEnumerable<GameObject> gos, out Bounds bounds)
    {
        bounds = default;
        bool any = false;
        foreach (var go in gos)
        {
            if (go == null) continue;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r is ParticleSystemRenderer) continue;
                if (!any) { bounds = r.bounds; any = true; }
                else bounds.Encapsulate(r.bounds);
            }
        }
        return any;
    }

    static void Fail(string message)
    {
        Debug.LogError("Level 2 Builder: " + message);
        EditorUtility.DisplayDialog("Level 2 Builder", message, "OK");
    }
}
