using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Street Builder
/// Builds a second row of shops across the street (facing the existing row),
/// optional street lamps, and a dark "tunnel" wall at both ends of the street.
/// Everything goes under one root object, so Clear (or Ctrl+Z) removes it all.
/// Assumes the street runs along the X axis, like the current scene.
/// </summary>
public class StreetBuilderWindow : EditorWindow
{
    const string RootName = "Generated Street (Street Builder)";
    const string MaterialFolder = "Assets/Materials/Street";

    static readonly string[] DefaultExistingNames =
    {
        "JeonbyeongwonTailor", "GungjeonBakery", "Dong-A_Silk", "DotumalWomen'sClothing"
    };

    [SerializeField] List<GameObject> existingBuildings = new List<GameObject>();
    [SerializeField] Transform streetFloorRoot;
    [SerializeField] Transform teleportAnchorsRoot;

    [SerializeField] List<GameObject> newShopPrefabs = new List<GameObject>();
    [SerializeField] float shopScale = 0.85f;
    [SerializeField] float gapBetweenShops = 0.3f;
    [SerializeField] bool repeatShopsToFillStreet = true;
    [SerializeField] bool addCollidersToShops = true;

    [SerializeField] float streetWidth = 8f;
    [SerializeField] bool mirrorStreetFloor = true;

    [SerializeField] GameObject streetLampPrefab;
    [SerializeField] float lampSpacing = 7f;
    [SerializeField] float lampOffsetFromShops = 1f;

    [Tooltip("0 = wall face exactly at the end of the street floor. Negative = wall overlaps the road a little, so no gap shows.")]
    [SerializeField] float wallOffsetFromStreetEnd = -0.05f;
    [SerializeField] Color wallColor = new Color(0.08f, 0.08f, 0.09f);
    [SerializeField] Color archFrameColor = new Color(0.2f, 0.2f, 0.21f);
    [Tooltip("Tunnel opening width as a fraction of the street width.")]
    [SerializeField, Range(0.4f, 1f)] float tunnelWidthOfStreet = 0.85f;
    [Tooltip("Height of the straight side walls before the round roof starts.")]
    [SerializeField] float tunnelStraightHeight = 2.2f;
    [SerializeField] float tunnelDepth = 10f;
    [SerializeField] float archFrameThickness = 0.45f;
    [SerializeField] float archFrameDepth = 0.3f;

    [SerializeField] bool fillGapsWithPlants = true;
    [SerializeField] List<GameObject> treePrefabs = new List<GameObject>();
    [SerializeField] List<GameObject> bushPrefabs = new List<GameObject>();
    [SerializeField] float minGapToFill = 0.8f;
    [SerializeField] float treeSpacing = 2.5f;
    [SerializeField] float bushSpacing = 1.1f;
    [SerializeField] int plantSeed = 12345;

    [SerializeField] int androidMaxTextureSize = 1024;

    Vector2 scroll;
    string analysis = "Press Analyze to measure the current street.";

    [MenuItem("Tools/Street Builder")]
    static void Open() => GetWindow<StreetBuilderWindow>("Street Builder");

    void OnEnable()
    {
        if (existingBuildings.Count == 0) AutoFind();
        if (treePrefabs.Count == 0 && bushPrefabs.Count == 0) AutoFindPlants();
    }

    void AutoFindPlants()
    {
        const string folder = "Assets/Gwangju_3D asset/Common_Assets";
        if (!AssetDatabase.IsValidFolder(folder)) return;
        var prefabs = AssetDatabase.FindAssets("t:Prefab", new[] { folder })
            .Select(guid => AssetDatabase.GUIDToAssetPath(guid))
            .Select(path => AssetDatabase.LoadAssetAtPath<GameObject>(path))
            .Where(p => p != null)
            .ToList();
        treePrefabs = prefabs.Where(p => p.name.ToLower().Contains("tree")).ToList();
        bushPrefabs = prefabs.Where(p => p.name.ToLower().Contains("bush")).ToList();
    }

    void AutoFind()
    {
        existingBuildings = DefaultExistingNames
            .Select(GameObject.Find)
            .Where(go => go != null)
            .ToList();
        var street = GameObject.Find("Street");
        if (street != null) streetFloorRoot = street.transform;
        var anchors = GameObject.Find("Teleport Anchors");
        if (anchors != null) teleportAnchorsRoot = anchors.transform;
        if (existingBuildings.Count > 0)
            shopScale = existingBuildings.Average(b => b.transform.lossyScale.x);
    }

    void OnGUI()
    {
        var so = new SerializedObject(this);
        scroll = EditorGUILayout.BeginScrollView(scroll);

        EditorGUILayout.LabelField("1. Current street", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(so.FindProperty(nameof(existingBuildings)), true);
        EditorGUILayout.PropertyField(so.FindProperty(nameof(streetFloorRoot)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(teleportAnchorsRoot)));
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Auto-find")) { AutoFind(); so.Update(); }
            if (GUILayout.Button("Analyze")) { so.ApplyModifiedProperties(); Analyze(true); so.Update(); }
        }
        EditorGUILayout.HelpBox(analysis, MessageType.None);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("2. New shops (across the street)", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(so.FindProperty(nameof(newShopPrefabs)), true);
        EditorGUILayout.PropertyField(so.FindProperty(nameof(shopScale)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(gapBetweenShops)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(repeatShopsToFillStreet)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(addCollidersToShops)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(streetWidth)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(mirrorStreetFloor)));

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("3. Street lamps (optional)", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(so.FindProperty(nameof(streetLampPrefab)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(lampSpacing)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(lampOffsetFromShops)));

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("4. Tunnel walls at both ends", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(so.FindProperty(nameof(wallOffsetFromStreetEnd)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(wallColor)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(archFrameColor)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(tunnelWidthOfStreet)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(tunnelStraightHeight)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(tunnelDepth)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(archFrameThickness)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(archFrameDepth)));

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("5. Trees and bushes in empty spots", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(so.FindProperty(nameof(fillGapsWithPlants)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(treePrefabs)), true);
        EditorGUILayout.PropertyField(so.FindProperty(nameof(bushPrefabs)), true);
        if (GUILayout.Button("Auto-find Gwangju trees and bushes")) { AutoFindPlants(); so.Update(); }
        EditorGUILayout.PropertyField(so.FindProperty(nameof(minGapToFill)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(treeSpacing)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(bushSpacing)));
        EditorGUILayout.PropertyField(so.FindProperty(nameof(plantSeed)));

        EditorGUILayout.Space();
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Build", GUILayout.Height(30))) { so.ApplyModifiedProperties(); Build(); }
            if (GUILayout.Button("Clear", GUILayout.Height(30))) Clear();
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("6. Quest performance", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(so.FindProperty(nameof(androidMaxTextureSize)));
        if (GUILayout.Button("Cap Android texture size for new shop prefabs"))
        {
            so.ApplyModifiedProperties();
            CapAndroidTextures();
        }

        EditorGUILayout.EndScrollView();
        so.ApplyModifiedProperties();
    }

    // ---------- measuring ----------

    struct Layout
    {
        public Bounds row;          // existing row of shops
        public float dir;           // +1 if the street is on the +Z side of the existing row
        public float facadeZ;       // front line of the existing row
        public float oppositeFacadeZ;
        public float streetMidZ;
        public float minX, maxX;    // street length
        public float groundY;
    }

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

    bool Analyze(bool updateStreetWidth, out Layout layout)
    {
        layout = default;
        var buildings = existingBuildings.Where(b => b != null).ToList();
        if (!TryGetBounds(buildings, out layout.row))
        {
            analysis = "No existing buildings with renderers found. Drag your current shops into the list.";
            return false;
        }

        // Where is the street? Use the teleport anchors if there are any.
        float streetZ;
        if (teleportAnchorsRoot != null && teleportAnchorsRoot.childCount > 0)
            streetZ = teleportAnchorsRoot.Cast<Transform>().Average(t => t.position.z);
        else
            streetZ = layout.row.max.z + 4f;

        layout.dir = streetZ >= layout.row.center.z ? 1f : -1f;
        layout.facadeZ = layout.dir > 0 ? layout.row.max.z : layout.row.min.z;

        if (updateStreetWidth)
            streetWidth = Mathf.Max(6f, 2f * Mathf.Abs(streetZ - layout.facadeZ));

        layout.oppositeFacadeZ = layout.facadeZ + layout.dir * streetWidth;
        layout.streetMidZ = (layout.facadeZ + layout.oppositeFacadeZ) * 0.5f;

        // Ground height: typical bottom of the existing buildings.
        var bottoms = buildings
            .Select(b => TryGetBounds(new[] { b }, out var bb) ? bb.min.y : 0f)
            .OrderBy(y => y).ToList();
        layout.groundY = bottoms[bottoms.Count / 2];

        // Street length: the street floor if assigned, otherwise the existing row.
        Bounds lengthBounds = layout.row;
        if (streetFloorRoot != null && TryGetBounds(new[] { streetFloorRoot.gameObject }, out var floorBounds))
            lengthBounds = floorBounds;
        layout.minX = lengthBounds.min.x;
        layout.maxX = lengthBounds.max.x;

        analysis =
            $"Existing row front at Z = {layout.facadeZ:0.00}, street on the {(layout.dir > 0 ? "+Z" : "-Z")} side.\n" +
            $"Street runs from X = {layout.minX:0.00} to {layout.maxX:0.00} ({layout.maxX - layout.minX:0.0} m).\n" +
            $"Street width {streetWidth:0.0} m, so the new row's front will be at Z = {layout.oppositeFacadeZ:0.00}.\n" +
            $"Ground height Y = {layout.groundY:0.00}.";
        return true;
    }

    void Analyze(bool updateStreetWidth) => Analyze(updateStreetWidth, out _);

    // ---------- building ----------

    void Build()
    {
        if (!Analyze(false, out var layout)) return;

        Clear();
        var root = new GameObject(RootName);
        var shopsParent = NewChild(root, "Opposite Shops");

        // New row faces the existing row: rotate 180 degrees around Y.
        var rotation = Quaternion.Euler(0f, 180f, 0f);
        var placedShops = new List<GameObject>();
        var prefabs = newShopPrefabs.Where(p => p != null).ToList();

        if (prefabs.Count > 0)
        {
            float cursorX = layout.minX;
            for (int i = 0; i < 200; i++)
            {
                if (!repeatShopsToFillStreet && i >= prefabs.Count) break;
                var prefab = prefabs[i % prefabs.Count];
                var shop = (GameObject)PrefabUtility.InstantiatePrefab(prefab, shopsParent.transform);
                shop.transform.SetPositionAndRotation(Vector3.zero, rotation);
                shop.transform.localScale = Vector3.one * shopScale;

                if (!TryGetBounds(new[] { shop }, out var b))
                {
                    Debug.LogWarning($"Street Builder: {prefab.name} has no renderers, skipped.");
                    DestroyImmediate(shop);
                    if (i >= prefabs.Count) break;
                    continue;
                }

                // Stop when the next shop would stick out past the end of the street.
                if (cursorX + b.size.x > layout.maxX + 0.01f && placedShops.Count > 0)
                {
                    DestroyImmediate(shop);
                    break;
                }

                // Front of the new shop (the side towards the street) on the opposite facade line.
                float frontZ = layout.dir > 0 ? b.min.z : b.max.z;
                var offset = new Vector3(cursorX - b.min.x, layout.groundY - b.min.y, layout.oppositeFacadeZ - frontZ);
                shop.transform.position += offset;
                b.center += offset;

                if (addCollidersToShops && shop.GetComponentInChildren<Collider>() == null)
                {
                    var col = shop.AddComponent<BoxCollider>();
                    col.center = shop.transform.InverseTransformPoint(b.center);
                    var s = shop.transform.lossyScale;
                    col.size = new Vector3(b.size.x / Mathf.Abs(s.x), b.size.y / Mathf.Abs(s.y), b.size.z / Mathf.Abs(s.z));
                }

                GameObjectUtility.SetStaticEditorFlags(shop,
                    StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);

                placedShops.Add(shop);
                cursorX = b.max.x + gapBetweenShops;
            }
        }

        if (mirrorStreetFloor && streetFloorRoot != null)
        {
            var floorParent = NewChild(root, "Mirrored Street Floor");
            foreach (Transform piece in streetFloorRoot)
            {
                var copy = Duplicate(piece.gameObject, floorParent.transform);
                var p = piece.position;
                copy.transform.SetPositionAndRotation(
                    new Vector3(p.x, p.y - 0.01f, 2f * layout.streetMidZ - p.z),   // 1 cm lower to avoid flicker where floors overlap
                    Quaternion.Euler(0f, 180f, 0f) * piece.rotation);
                copy.transform.localScale = piece.lossyScale;
            }
        }

        if (streetLampPrefab != null && lampSpacing > 0.5f)
        {
            var lampParent = NewChild(root, "Street Lamps");
            float nearZ = layout.facadeZ + layout.dir * lampOffsetFromShops;
            float farZ = layout.oppositeFacadeZ - layout.dir * lampOffsetFromShops;
            for (float x = layout.minX + lampSpacing * 0.5f; x < layout.maxX; x += lampSpacing)
            {
                PlaceLamp(lampParent.transform, new Vector3(x, layout.groundY, nearZ), layout.dir > 0 ? 0f : 180f);
                PlaceLamp(lampParent.transform, new Vector3(x, layout.groundY, farZ), layout.dir > 0 ? 180f : 0f);
            }
        }

        BuildTunnelWalls(root, layout, placedShops);

        if (fillGapsWithPlants && (treePrefabs.Any(p => p != null) || bushPrefabs.Any(p => p != null)))
        {
            var plantsParent = NewChild(root, "Plants");
            var rng = new System.Random(plantSeed);
            // Existing row: plants go from its front line away from the street.
            FillRowGaps(plantsParent.transform, layout, existingBuildings, layout.facadeZ, -layout.dir, rng);
            // New row: same, on the other side of the street.
            if (placedShops.Count > 0)
                FillRowGaps(plantsParent.transform, layout, placedShops, layout.oppositeFacadeZ, layout.dir, rng);
        }

        Undo.RegisterCreatedObjectUndo(root, "Build Street");
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        Debug.Log($"Street Builder: placed {placedShops.Count} shops across the street and tunnel walls at both ends.");
    }

    void PlaceLamp(Transform parent, Vector3 position, float yaw)
    {
        var lamp = (GameObject)PrefabUtility.InstantiatePrefab(streetLampPrefab, parent);
        lamp.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
    }

    void BuildTunnelWalls(GameObject root, Layout layout, List<GameObject> placedShops)
    {
        var wallsParent = NewChild(root, "Tunnels");

        Bounds all = layout.row;
        if (TryGetBounds(placedShops, out var opposite)) all.Encapsulate(opposite);

        float zMin = Mathf.Min(all.min.z, layout.oppositeFacadeZ) - 1f;
        float zMax = Mathf.Max(all.max.z, layout.oppositeFacadeZ) + 1f;

        float radius = Mathf.Max(1.5f, streetWidth * tunnelWidthOfStreet * 0.5f);
        float straight = Mathf.Max(0.5f, tunnelStraightHeight);
        float frame = Mathf.Max(0f, archFrameThickness);
        float height = Mathf.Max(all.max.y - layout.groundY + 1f, straight + radius + frame + 1.5f);

        var wallMat = GetOrCreateMaterial("TunnelWall_Concrete", "Universal Render Pipeline/Lit", wallColor, true);
        var frameMat = GetOrCreateMaterial("TunnelArch_Frame", "Universal Render Pipeline/Lit", archFrameColor, true);
        var insideMat = GetOrCreateTunnelInsideMaterial(wallColor);
        var voidMat = GetOrCreateMaterial("TunnelOpening_Black", "Universal Render Pipeline/Unlit", Color.black, false);

        foreach (float side in new[] { -1f, 1f })
        {
            float faceX = side < 0 ? layout.minX - wallOffsetFromStreetEnd : layout.maxX + wallOffsetFromStreetEnd;

            // Local space: +X goes into the tunnel (away from the street), Z across the street, Y up.
            var tunnel = new GameObject(side < 0 ? "Tunnel (West)" : "Tunnel (East)");
            tunnel.transform.SetParent(wallsParent.transform, false);
            tunnel.transform.SetPositionAndRotation(
                new Vector3(faceX, layout.groundY, layout.streetMidZ),
                side < 0 ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity);

            // Wall span in local Z (flipped for the west tunnel because it is rotated 180 degrees).
            float lo = side < 0 ? layout.streetMidZ - zMax : zMin - layout.streetMidZ;
            float hi = side < 0 ? layout.streetMidZ - zMin : zMax - layout.streetMidZ;

            AddMeshChild(tunnel, "Wall", ArchMesh.WallWithArchHole(lo, hi, height, radius, straight), wallMat);
            if (frame > 0f)
                AddMeshChild(tunnel, "Arch Frame", ArchMesh.Frame(radius, straight, frame, archFrameDepth), frameMat);
            AddMeshChild(tunnel, "Tunnel Inside", ArchMesh.Tube(radius, straight, -archFrameDepth, tunnelDepth), insideMat);
            AddMeshChild(tunnel, "Tunnel Floor", ArchMesh.Floor(radius, -archFrameDepth, tunnelDepth), insideMat);
            AddMeshChild(tunnel, "Tunnel End", ArchMesh.ArchCap(radius, straight, tunnelDepth), voidMat);

            // Invisible blocker so the player cannot teleport or walk into the tunnel.
            var blocker = new GameObject("Blocker");
            blocker.transform.SetParent(tunnel.transform, false);
            var box = blocker.AddComponent<BoxCollider>();
            box.center = new Vector3((1f - archFrameDepth) * 0.5f, height * 0.5f, (lo + hi) * 0.5f);
            box.size = new Vector3(1f + archFrameDepth, height, hi - lo);
        }
    }

    static void AddMeshChild(GameObject parent, string name, Mesh mesh, Material material)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        mesh.name = parent.name + " " + name;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = material;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
    }

    /// <summary>Unlit material that fades from concrete grey at the entrance to black deeper in.</summary>
    static Material GetOrCreateTunnelInsideMaterial(Color entranceColor)
    {
        string texPath = $"{MaterialFolder}/TunnelFade.asset";
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        if (tex == null)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
            if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder("Assets/Materials", "Street");
            tex = new Texture2D(64, 1, TextureFormat.RGBA32, false) { name = "TunnelFade", wrapMode = TextureWrapMode.Clamp };
            AssetDatabase.CreateAsset(tex, texPath);
        }
        var start = entranceColor * 2.2f; start.a = 1f;
        for (int x = 0; x < tex.width; x++)
        {
            float t = x / (float)(tex.width - 1);
            float k = Mathf.Clamp01(t / 0.6f);           // fully black from 60% of the depth onwards
            tex.SetPixel(x, 0, Color.Lerp(start, Color.black, Mathf.SmoothStep(0f, 1f, k)));
        }
        tex.Apply();
        EditorUtility.SetDirty(tex);

        var mat = GetOrCreateMaterial("TunnelInside_Fade", "Universal Render Pipeline/Unlit", Color.white, false);
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);   // draw both sides
        mat.doubleSidedGI = true;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ---------- plants ----------

    /// <summary>
    /// Finds the stretches along a row where there is no building (including the ends next to
    /// the tunnel walls) and fills them with a line of bushes at the front and trees behind.
    /// awayFromStreet: +1 or -1, the Z direction from the row's front line into the row.
    /// </summary>
    void FillRowGaps(Transform parent, Layout layout, IEnumerable<GameObject> buildings,
                     float frontZ, float awayFromStreet, System.Random rng)
    {
        // Occupied X ranges of the buildings, merged.
        var ranges = new List<Vector2>();
        foreach (var b in buildings)
            if (b != null && TryGetBounds(new[] { b }, out var bb))
                ranges.Add(new Vector2(bb.min.x, bb.max.x));
        ranges.Sort((a, b) => a.x.CompareTo(b.x));

        var gaps = new List<Vector2>();
        float cursor = layout.minX;
        foreach (var r in ranges)
        {
            if (r.x - cursor >= minGapToFill) gaps.Add(new Vector2(cursor, Mathf.Min(r.x, layout.maxX)));
            cursor = Mathf.Max(cursor, r.y);
        }
        if (layout.maxX - cursor >= minGapToFill) gaps.Add(new Vector2(cursor, layout.maxX));

        var trees = treePrefabs.Where(p => p != null).ToList();
        var bushes = bushPrefabs.Where(p => p != null).ToList();

        foreach (var gap in gaps)
        {
            float width = gap.y - gap.x;
            if (width <= 0f) continue;

            if (bushes.Count > 0)
            {
                int count = Mathf.Max(1, Mathf.FloorToInt(width / bushSpacing));
                float step = width / count;
                for (int i = 0; i < count; i++)
                {
                    float x = gap.x + step * (i + 0.5f);
                    PlacePlant(parent, bushes[rng.Next(bushes.Count)], layout,
                        new Vector3(x, 0f, frontZ + awayFromStreet * 0.6f), rng);
                }
            }

            if (trees.Count > 0)
            {
                int count = Mathf.Max(1, Mathf.FloorToInt(width / treeSpacing));
                float step = width / count;
                for (int i = 0; i < count; i++)
                {
                    float x = gap.x + step * (i + 0.5f);
                    // Two staggered lines of trees so the space behind looks full.
                    PlacePlant(parent, trees[rng.Next(trees.Count)], layout,
                        new Vector3(x, 0f, frontZ + awayFromStreet * 2f), rng);
                    if (width >= treeSpacing)
                        PlacePlant(parent, trees[rng.Next(trees.Count)], layout,
                            new Vector3(x + step * 0.5f * (i % 2 == 0 ? 1f : -1f), 0f, frontZ + awayFromStreet * 4.5f), rng);
                }
            }
        }
    }

    static void PlacePlant(Transform parent, GameObject prefab, Layout layout, Vector3 position, System.Random rng)
    {
        var plant = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        float yaw = (float)rng.NextDouble() * 360f;
        float scale = 0.85f + (float)rng.NextDouble() * 0.3f;
        plant.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f) * prefab.transform.rotation);
        plant.transform.localScale = prefab.transform.localScale * scale;

        // Sit the plant on the ground.
        if (TryGetBounds(new[] { plant }, out var b))
            plant.transform.position += Vector3.up * (layout.groundY - b.min.y);

        GameObjectUtility.SetStaticEditorFlags(plant, StaticEditorFlags.BatchingStatic);
    }

    // ---------- helpers ----------

    static GameObject NewChild(GameObject parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        return go;
    }

    static GameObject Duplicate(GameObject source, Transform parent)
    {
        var prefabAsset = PrefabUtility.GetCorrespondingObjectFromOriginalSource(source);
        if (prefabAsset != null && PrefabUtility.IsAnyPrefabInstanceRoot(source))
            return (GameObject)PrefabUtility.InstantiatePrefab(prefabAsset, parent);
        var copy = Instantiate(source, parent);
        copy.name = source.name;
        return copy;
    }

    static Material GetOrCreateMaterial(string name, string shaderName, Color color, bool lit)
    {
        string path = $"{MaterialFolder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
            if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder("Assets/Materials", "Street");
            var shader = Shader.Find(shaderName) ?? Shader.Find("Universal Render Pipeline/Lit");
            mat = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(mat, path);
        }
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (lit && mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.1f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    void Clear()
    {
        var existing = GameObject.Find(RootName);
        if (existing != null) Undo.DestroyObjectImmediate(existing);
    }

    void CapAndroidTextures()
    {
        var texturePaths = newShopPrefabs
            .Where(p => p != null)
            .SelectMany(p => AssetDatabase.GetDependencies(AssetDatabase.GetAssetPath(p), true))
            .Distinct()
            .Where(path => AssetImporter.GetAtPath(path) is TextureImporter)
            .ToList();

        int changed = 0;
        try
        {
            AssetDatabase.StartAssetEditing();
            foreach (var path in texturePaths)
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                var android = importer.GetPlatformTextureSettings("Android");
                if (android.overridden && android.maxTextureSize <= androidMaxTextureSize) continue;
                android.overridden = true;
                android.maxTextureSize = androidMaxTextureSize;
                importer.SetPlatformTextureSettings(android);
                importer.SaveAndReimport();
                changed++;
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }
        Debug.Log($"Street Builder: capped {changed} of {texturePaths.Count} textures at {androidMaxTextureSize}px for Android.");
    }
}

/// <summary>
/// Builds the tunnel meshes. Local space: +X goes into the tunnel, Z across the opening, Y up.
/// The opening is straight side walls of height "straight" with a half-circle roof of "radius".
/// </summary>
static class ArchMesh
{
    const int ArcSegments = 32;   // multiple of 4, so the 45 degree corners line up

    class Builder
    {
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<int> tri = new List<int>();

        // a, b, c, d go around the quad; triangles are wound so the face points along "facing".
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d,
                         Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Vector3 facing)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            uv.Add(ua); uv.Add(ub); uv.Add(uc); uv.Add(ud);
            var n = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(n, facing) >= 0f) tri.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            else tri.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
        }

        // Flat quad on a plane of constant X, UVs from world size (1 unit = 1 m / 2 tiling).
        public void FlatX(float x, float z0, float y0, float z1, float y1, Vector3 facing)
        {
            Quad(new Vector3(x, y0, z0), new Vector3(x, y1, z0), new Vector3(x, y1, z1), new Vector3(x, y0, z1),
                 new Vector2(z0, y0) * 0.5f, new Vector2(z0, y1) * 0.5f, new Vector2(z1, y1) * 0.5f, new Vector2(z1, y0) * 0.5f,
                 facing);
        }

        public Mesh Build()
        {
            var m = new Mesh();
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetTriangles(tri, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }

    /// <summary>Opening outline: up the left wall, over the round roof, down the right wall. (z, y) points.</summary>
    static List<Vector2> Profile(float radius, float straight)
    {
        var pts = new List<Vector2> { new Vector2(-radius, 0f) };
        for (int i = 0; i <= ArcSegments; i++)
        {
            float a = Mathf.PI - Mathf.PI * i / ArcSegments;          // 180 -> 0 degrees
            pts.Add(new Vector2(Mathf.Cos(a) * radius, straight + Mathf.Sin(a) * radius));
        }
        pts.Add(new Vector2(radius, 0f));
        return pts;
    }

    static readonly Vector3 TowardStreet = Vector3.left;   // -X

    public static Mesh WallWithArchHole(float lo, float hi, float height, float radius, float straight)
    {
        var b = new Builder();
        float top = straight + radius;
        b.FlatX(0f, lo, 0f, -radius, height, TowardStreet);          // left of the opening
        b.FlatX(0f, radius, 0f, hi, height, TowardStreet);           // right of the opening
        b.FlatX(0f, -radius, top, radius, height, TowardStreet);     // above the arch

        // Corners between the round roof and the square around it.
        for (int i = 0; i < ArcSegments; i++)
        {
            float a0 = Mathf.PI * i / ArcSegments, a1 = Mathf.PI * (i + 1) / ArcSegments;
            Vector2 arc0 = ArcPoint(a0, radius, straight), arc1 = ArcPoint(a1, radius, straight);
            Vector2 sq0 = SquarePoint(a0, radius, straight), sq1 = SquarePoint(a1, radius, straight);
            b.Quad(V(0f, arc0), V(0f, sq0), V(0f, sq1), V(0f, arc1),
                   arc0 * 0.5f, sq0 * 0.5f, sq1 * 0.5f, arc1 * 0.5f, TowardStreet);
        }
        return b.Build();
    }

    /// <summary>Raised stone band around the opening, sticking out "depth" towards the street.</summary>
    public static Mesh Frame(float radius, float straight, float thickness, float depth)
    {
        var b = new Builder();
        var inner = Profile(radius, straight);
        var outer = Profile(radius + thickness, straight);
        float front = -depth;
        for (int i = 0; i < inner.Count - 1; i++)
        {
            // Front face of the band.
            b.Quad(V(front, inner[i]), V(front, outer[i]), V(front, outer[i + 1]), V(front, inner[i + 1]),
                   inner[i] * 0.5f, outer[i] * 0.5f, outer[i + 1] * 0.5f, inner[i + 1] * 0.5f, TowardStreet);
            // Outer side of the band, back to the wall.
            Vector2 mid = (outer[i] + outer[i + 1]) * 0.5f;
            Vector3 outward = new Vector3(0f, mid.y - Mathf.Min(mid.y, straight), mid.x).normalized;
            float s0 = i, s1 = i + 1;
            b.Quad(V(front, outer[i]), V(0f, outer[i]), V(0f, outer[i + 1]), V(front, outer[i + 1]),
                   new Vector2(0f, s0 * 0.2f), new Vector2(depth, s0 * 0.2f), new Vector2(depth, s1 * 0.2f), new Vector2(0f, s1 * 0.2f),
                   outward);
        }
        return b.Build();
    }

    /// <summary>Inside of the tunnel: side walls and round roof from x0 to x1. U = depth (0..1) for the fade.</summary>
    public static Mesh Tube(float radius, float straight, float x0, float x1)
    {
        var b = new Builder();
        var p = Profile(radius, straight);
        float total = 0f;
        var dist = new List<float> { 0f };
        for (int i = 1; i < p.Count; i++) { total += Vector2.Distance(p[i - 1], p[i]); dist.Add(total); }

        for (int i = 0; i < p.Count - 1; i++)
        {
            Vector2 mid = (p[i] + p[i + 1]) * 0.5f;
            Vector3 inward = new Vector3(0f, Mathf.Min(mid.y, straight) - mid.y, -mid.x).normalized;
            float v0 = dist[i] / total, v1 = dist[i + 1] / total;
            b.Quad(V(x0, p[i]), V(x1, p[i]), V(x1, p[i + 1]), V(x0, p[i + 1]),
                   new Vector2(0f, v0), new Vector2(1f, v0), new Vector2(1f, v1), new Vector2(0f, v1),
                   inward);
        }
        return b.Build();
    }

    public static Mesh Floor(float radius, float x0, float x1)
    {
        var b = new Builder();
        const float y = 0.005f;
        b.Quad(new Vector3(x0, y, -radius), new Vector3(x1, y, -radius), new Vector3(x1, y, radius), new Vector3(x0, y, radius),
               new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f), Vector3.up);
        return b.Build();
    }

    /// <summary>Flat arch-shaped cap at the far end of the tunnel.</summary>
    public static Mesh ArchCap(float radius, float straight, float x)
    {
        var b = new Builder();
        b.FlatX(x, -radius, 0f, radius, straight, TowardStreet);
        var c = new Vector2(0f, straight);
        for (int i = 0; i < ArcSegments; i++)
        {
            Vector2 a0 = ArcPoint(Mathf.PI * i / ArcSegments, radius, straight);
            Vector2 a1 = ArcPoint(Mathf.PI * (i + 1) / ArcSegments, radius, straight);
            b.Quad(V(x, c), V(x, a0), V(x, a1), V(x, c),
                   Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, TowardStreet);
        }
        return b.Build();
    }

    static Vector2 ArcPoint(float angle, float radius, float straight) =>
        new Vector2(Mathf.Cos(angle) * radius, straight + Mathf.Sin(angle) * radius);

    // Where a ray from the arch centre hits the square [-r, r] x [straight, straight + r].
    static Vector2 SquarePoint(float angle, float radius, float straight)
    {
        float cx = Mathf.Cos(angle), sy = Mathf.Sin(angle);
        float tx = Mathf.Abs(cx) > 1e-5f ? radius / Mathf.Abs(cx) : float.MaxValue;
        float ty = sy > 1e-5f ? radius / sy : float.MaxValue;
        float t = Mathf.Min(tx, ty);
        return new Vector2(cx * t, straight + sy * t);
    }

    static Vector3 V(float x, Vector2 zy) => new Vector3(x, zy.y, zy.x);
}
