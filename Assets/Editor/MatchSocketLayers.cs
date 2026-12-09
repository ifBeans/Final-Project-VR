using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Tools > Match Socket Layers To Their Items
/// Every socket that accepts "Everything" and holds an item from the start gets the same interaction
/// layer as that item (e.g. food sockets -> Food). Then a socket only accepts its own kind of item,
/// so the barcode scanner (Default layer) can no longer snap into a food socket. Ctrl+Z undoes it.
/// </summary>
public static class MatchSocketLayers
{
    [MenuItem("Tools/Match Socket Layers To Their Items")]
    static void Match()
    {
        var scene = SceneManager.GetActiveScene();
        var sockets = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<XRSocketInteractor>(true)).ToList();
        int changed = 0;
        foreach (var socket in sockets)
        {
            var held = socket.startingSelectedInteractable;
            if (held == null) continue;
            if (socket.interactionLayers.value != -1) continue;          // only sockets set to Everything
            if (held.interactionLayers.value == -1) continue;            // item itself is Everything: nothing to match

            Undo.RecordObject(socket, "Match Socket Layers");
            socket.interactionLayers = held.interactionLayers;
            EditorUtility.SetDirty(socket);
            changed++;
        }
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"Match Socket Layers: {changed} socket(s) in {scene.name} now use their item's interaction layer. Save the scene (Ctrl+S).");
    }
}
