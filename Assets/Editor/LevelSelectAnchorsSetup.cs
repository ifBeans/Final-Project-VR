using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Tools > Setup Level Select Anchors (run once in Level1 and once in Level2).
///   "Teleport Anchor"     -> loads Level1   label: "Reset Level" in Level1, "Clothes Level" in Level2
///   "Teleport Anchor (4)" -> loads Level2   label: "Food Level" in Level1,  "Reset Level" in Level2
/// Both are always available. The old "Next Level Anchor" is removed. Undo with Ctrl+Z.
/// </summary>
public static class LevelSelectAnchorsSetup
{
    const string Level1 = "Level1";
    const string Level2 = "Level2";

    [MenuItem("Tools/Setup Level Select Anchors")]
    static void Setup()
    {
        var scene = SceneManager.GetActiveScene();
        bool inLevel1 = scene.name == Level1;
        bool inLevel2 = scene.name == Level2;
        if (!inLevel1 && !inLevel2)
        {
            EditorUtility.DisplayDialog("Level Select Anchors", $"Open the {Level1} or {Level2} scene first.", "OK");
            return;
        }

        var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
        var toLevel1 = all.FirstOrDefault(t => t.name == "Teleport Anchor");
        var toLevel2 = all.FirstOrDefault(t => t.name == "Teleport Anchor (4)");
        if (toLevel1 == null || toLevel2 == null)
        {
            EditorUtility.DisplayDialog("Level Select Anchors", "Could not find 'Teleport Anchor' and 'Teleport Anchor (4)' in this scene.", "OK");
            return;
        }

        // The "Reset Game" label on Teleport Anchor is copied to Teleport Anchor (4) if it has none.
        var labelTemplate = toLevel1.GetComponentInChildren<Canvas>(true);

        SetupAnchor(toLevel1, Level1, inLevel1 ? "Reset Level" : "Clothes Level", null);
        SetupAnchor(toLevel2, Level2, inLevel1 ? "Food Level" : "Reset Level", labelTemplate);

        foreach (var old in all.Where(t => t != null && t.name == "Next Level Anchor").ToList())
            Undo.DestroyObjectImmediate(old.gameObject);

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"Level Select Anchors set up in {scene.name}. Save the scene (Ctrl+S).");
    }

    static void SetupAnchor(Transform anchor, string sceneToLoad, string label, Canvas labelTemplate)
    {
        // Loading the scene you are in works as a reset, so the old reset script is not needed.
        foreach (var reset in anchor.GetComponents<ResetGameOnTeleport>())
            Undo.DestroyObjectImmediate(reset);

        var teleport = anchor.GetComponent<LevelTeleport>();
        if (teleport == null) teleport = Undo.AddComponent<LevelTeleport>(anchor.gameObject);
        Undo.RecordObject(teleport, "Setup Level Teleport");
        teleport.sceneToLoad = sceneToLoad;
        teleport.onlyAfterWin = false;      // always available
        EditorUtility.SetDirty(teleport);

        var texts = anchor.GetComponentsInChildren<TMP_Text>(true);
        if (texts.Length == 0 && labelTemplate != null)
        {
            var copy = Object.Instantiate(labelTemplate.gameObject, anchor, false);   // same spot above the anchor
            copy.name = labelTemplate.gameObject.name;
            Undo.RegisterCreatedObjectUndo(copy, "Add Anchor Label");
            texts = copy.GetComponentsInChildren<TMP_Text>(true);
        }
        foreach (var text in texts)
        {
            Undo.RecordObject(text, "Set Anchor Label");
            text.text = $"<b>{label}</b>";
            EditorUtility.SetDirty(text);
        }
    }
}
