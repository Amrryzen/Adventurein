using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class Stage1MapSetup
{
    private const string ConfiguredKey = "Adventurein.Stage1MapSetup.v1";
    private static readonly string[] GameplayObjects =
    {
        "Gerbang Bioma",
        "Point Light",
        "Paku",
        "Wall_kiri"
    };

    static Stage1MapSetup()
    {
        EditorApplication.delayCall += ConfigureStage1Once;
    }

    private static void ConfigureStage1Once()
    {
        if (EditorPrefs.GetBool(ConfiguredKey, false) ||
            EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || scene.name != "Stage1")
            return;

        if (Configure(scene))
            EditorPrefs.SetBool(ConfiguredKey, true);
    }

    private static bool Configure(Scene scene)
    {
        GameObject map = GameObject.Find("STAGE1");
        GameObject environment = GameObject.Find("Env");
        int groundLayer = LayerMask.NameToLayer("Ground");

        if (map == null || environment == null)
        {
            Debug.LogError("Stage1 map setup needs both STAGE1 and Env in the active scene.");
            return false;
        }

        if (groundLayer < 0)
        {
            Debug.LogError("The Ground layer is not configured.");
            return false;
        }

        if (IsConfigured(map.transform, environment.transform, groundLayer))
        {
            bool gateChanged;
            if (!AlignGate(environment.transform, out gateChanged))
                return false;

            if (gateChanged)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene))
                {
                    Debug.LogError("Stage1 gate was aligned but the scene could not be saved.");
                    return false;
                }
            }

            return true;
        }

        RestoreGameplayObjects(map.transform, environment.transform);
        if (!AlignGate(environment.transform, out _))
            return false;

        List<Renderer> oldRenderers = GetOldEnvironmentRenderers(environment.transform);
        List<Renderer> mapRenderers = GetRenderers(map.transform);
        if (oldRenderers.Count == 0 || mapRenderers.Count == 0)
        {
            Debug.LogError("Stage1 map bounds could not be calculated; the scene was not changed.");
            return false;
        }

        Bounds oldBounds = CombineBounds(oldRenderers);
        Bounds mapBounds = CombineBounds(mapRenderers);
        Undo.RecordObject(map.transform, "Align Stage1 map");
        map.transform.position += oldBounds.center - mapBounds.center;
        PrefabUtility.RecordPrefabInstancePropertyModifications(map.transform);

        DisableOldEnvironmentVisuals(environment.transform);
        SetLayerRecursively(map.transform, groundLayer);

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
        {
            Debug.LogError("Stage1 map was configured but the scene could not be saved.");
            return false;
        }

        Debug.Log("Stage1 map aligned, old environment geometry disabled, and new colliders assigned to Ground.");
        return true;
    }

    private static bool AlignGate(Transform environment, out bool changed)
    {
        changed = false;
        Transform gate = environment.Find("Gerbang Bioma");
        Transform model = gate != null ? gate.Find("Model Gerbang") : null;
        BoxCollider trigger = gate != null ? gate.GetComponent<BoxCollider>() : null;

        if (gate == null || model == null || trigger == null)
        {
            Debug.LogError("Stage1 gate, model, or trigger collider is missing.");
            return false;
        }

        float targetY = model.position.y;
        if (Mathf.Approximately(gate.position.y, targetY) &&
            Mathf.Approximately(model.localPosition.y, 0f))
            return true;

        Undo.RecordObject(gate, "Align Stage1 gate trigger");
        Undo.RecordObject(model, "Align Stage1 gate model");
        Vector3 gatePosition = gate.position;
        gatePosition.y = targetY;
        gate.position = gatePosition;

        Vector3 modelPosition = model.localPosition;
        modelPosition.y = 0f;
        model.localPosition = modelPosition;

        PrefabUtility.RecordPrefabInstancePropertyModifications(gate);
        PrefabUtility.RecordPrefabInstancePropertyModifications(model);
        changed = true;
        return true;
    }

    private static bool IsConfigured(Transform map, Transform environment, int groundLayer)
    {
        foreach (Transform child in environment)
        {
            if (IsOldEnvironmentVisual(child.name) && child.gameObject.activeSelf)
                return false;
        }

        foreach (Transform child in map.GetComponentsInChildren<Transform>(true))
        {
            if (child.gameObject.layer != groundLayer)
                return false;
        }

        return true;
    }

    private static void RestoreGameplayObjects(Transform map, Transform environment)
    {
        List<Transform> children = new List<Transform>();
        foreach (Transform child in map)
            children.Add(child);

        foreach (Transform child in children)
        {
            if (!Contains(GameplayObjects, child.name))
                continue;

            Undo.SetTransformParent(child, environment, "Restore Stage1 gameplay object");
        }
    }

    private static List<Renderer> GetOldEnvironmentRenderers(Transform environment)
    {
        List<Renderer> renderers = new List<Renderer>();
        foreach (Transform child in environment)
        {
            if (IsOldEnvironmentVisual(child.name))
                renderers.AddRange(child.GetComponentsInChildren<Renderer>(true));
        }
        return renderers;
    }

    private static List<Renderer> GetRenderers(Transform root)
    {
        return new List<Renderer>(root.GetComponentsInChildren<Renderer>(true));
    }

    private static Bounds CombineBounds(List<Renderer> renderers)
    {
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Count; i++)
            bounds.Encapsulate(renderers[i].bounds);
        return bounds;
    }

    private static void DisableOldEnvironmentVisuals(Transform environment)
    {
        foreach (Transform child in environment)
        {
            if (!IsOldEnvironmentVisual(child.name) || !child.gameObject.activeSelf)
                continue;

            Undo.RecordObject(child.gameObject, "Disable old Stage1 environment geometry");
            child.gameObject.SetActive(false);
        }
    }

    private static void SetLayerRecursively(Transform root, int layer)
    {
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child.gameObject.layer == layer)
                continue;

            Undo.RecordObject(child.gameObject, "Set Stage1 map Ground layer");
            child.gameObject.layer = layer;
            PrefabUtility.RecordPrefabInstancePropertyModifications(child.gameObject);
        }
    }

    private static bool IsOldEnvironmentVisual(string name)
    {
        return name.StartsWith("Lantai") ||
               name == "Atap" ||
               name == "Background" ||
               name == "Wall_kiri";
    }

    private static bool Contains(string[] values, string value)
    {
        for (int i = 0; i < values.Length; i++)
        {
            if (values[i] == value)
                return true;
        }
        return false;
    }
}
