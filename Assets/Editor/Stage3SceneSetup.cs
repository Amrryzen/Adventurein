using System;
using System.Collections.Generic;
using System.Linq;
using Photon.Pun;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class Stage3SceneSetup
{
    private const string SetupKey = "Adventurein.Stage3SceneSetup.v8";
    private const string WoodpeckerAnimationSetupKey = "Adventurein.Stage3WoodpeckerAnimation.v3";
    private const string SilkInteractionSetupKey = "Adventurein.Stage3SilkInteraction.v4";
    private const string StageModelPath = "Assets/Scenes/Aset Game Scene/Model/stage3.fbx";
    private const string Stage3ScenePath = "Assets/Scenes/Stage3.unity";
    private const string WhiteChickenPath = "Assets/Scenes/Aset Game Scene/Model/Ayam_Putih.fbx";
    private const string YellowChickenPath = "Assets/Scenes/Aset Game Scene/Model/Ayam_Kuning.fbx";
    private const string WoodpeckerModelPath = "Assets/Scenes/Aset Game Scene/Model/Burung_Dara.fbx";
    private const string WoodpeckerControllerPath = "Assets/Scenes/Aset Game Scene/Animasi/BurungPelatuk.controller";
    private const string DamageVfxPath = "Assets/Scenes/Aset Game Scene/VFX_Exports/VFX_Damage.fbx";
    private const string SilkVfxPath = "Assets/Scenes/Aset Game Scene/VFX_Exports/VFX_Silk.fbx";
    private const string WindVfxPath = "Assets/Scenes/Aset Game Scene/VFX_Exports/VFX_Wind.fbx";

    static Stage3SceneSetup()
    {
        EditorApplication.delayCall += TryAutomaticSetup;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredEditMode)
            EditorApplication.delayCall += TryAutomaticSetup;
    }

    [MenuItem("Tools/Adventurein/Setup Stage 3")]
    private static void Setup()
    {
        Configure();
    }

    [MenuItem("Tools/Adventurein/Setup Stage 3 Bird Animation")]
    private static void SetupBirdAnimation()
    {
        Scene scene = EditorSceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || scene.name != "Stage3")
        {
            Debug.LogError("Open the Stage3 scene before configuring the woodpecker animation.");
            return;
        }

        BurungPelatuk woodpecker = UnityEngine.Object.FindObjectsByType<BurungPelatuk>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None).FirstOrDefault(item => item.gameObject.scene == scene);
        if (woodpecker == null || !ConfigureWoodpeckerAnimation(woodpecker))
            return;

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
        {
            Debug.LogError("The woodpecker animation was configured but Stage3 could not be saved.");
            return;
        }

        AssetDatabase.SaveAssets();
    }

    [MenuItem("Tools/Adventurein/Setup Stage 3 Silk Interactions")]
    public static void SetupSilkInteractions()
    {
        Scene scene = EditorSceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || scene.name != "Stage3")
            scene = EditorSceneManager.OpenScene(Stage3ScenePath, OpenSceneMode.Single);

        if (ConfigureSilkInteractions(scene))
            EditorPrefs.SetBool(SilkInteractionSetupKey, true);
    }

    private static void TryAutomaticSetup()
    {
        Scene scene = EditorSceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode ||
            !scene.IsValid() ||
            !scene.isLoaded ||
            scene.name != "Stage3")
        {
            return;
        }

        if (!EditorPrefs.GetBool(WoodpeckerAnimationSetupKey, false))
        {
            BurungPelatuk woodpecker = UnityEngine.Object.FindObjectsByType<BurungPelatuk>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None).FirstOrDefault(item => item.gameObject.scene == scene);
            if (woodpecker == null)
            {
                Debug.LogError("Stage3 is missing its woodpecker object.");
                return;
            }

            if (!ConfigureWoodpeckerAnimation(woodpecker))
                return;

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
            {
                Debug.LogError("The woodpecker animation was configured but Stage3 could not be saved.");
                return;
            }

            AssetDatabase.SaveAssets();
            EditorPrefs.SetBool(WoodpeckerAnimationSetupKey, true);
        }

        if (!EditorPrefs.GetBool(SilkInteractionSetupKey, false))
        {
            if (!ConfigureSilkInteractions(scene))
                return;

            EditorPrefs.SetBool(SilkInteractionSetupKey, true);
        }

        if (EditorPrefs.GetBool(SetupKey, false))
            return;

        if (Configure())
            EditorPrefs.SetBool(SetupKey, true);
    }

    private static bool Configure()
    {
        Scene scene = EditorSceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || scene.name != "Stage3")
        {
            Debug.LogError("Open the Stage3 scene before running its setup.");
            return false;
        }

        GameObject stageAsset = LoadRequired<GameObject>(StageModelPath);
        GameObject whiteChicken = LoadRequired<GameObject>(WhiteChickenPath);
        GameObject yellowChicken = LoadRequired<GameObject>(YellowChickenPath);
        GameObject woodpeckerModel = LoadRequired<GameObject>(WoodpeckerModelPath);
        GameObject damageVfx = LoadRequired<GameObject>(DamageVfxPath);
        GameObject silkVfx = LoadRequired<GameObject>(SilkVfxPath);
        GameObject windVfx = LoadRequired<GameObject>(WindVfxPath);
        if (stageAsset == null || whiteChicken == null || yellowChicken == null ||
            woodpeckerModel == null || damageVfx == null || silkVfx == null || windVfx == null)
        {
            return false;
        }

        Transform environment = GameObject.Find("Env")?.transform;
        if (environment == null)
        {
            Debug.LogError("Stage3 requires an Env root object.");
            return false;
        }

        int groundLayer = LayerMask.NameToLayer("Ground");
        if (groundLayer < 0 || !TagExists("Ground") || !TagExists("Breakable"))
        {
            Debug.LogError("Stage3 setup requires the Ground layer and Ground/Breakable tags.");
            return false;
        }

        GameObject stage = FindChild(environment, "STAGE3");
        GameObject oldStage = FindChild(environment, "STAGE2");
        if (stage == null)
        {
            stage = PrefabUtility.InstantiatePrefab(stageAsset, scene) as GameObject;
            if (stage == null)
            {
                Debug.LogError("Could not instantiate the Stage 3 model.");
                return false;
            }

            Undo.RegisterCreatedObjectUndo(stage, "Add Stage 3 model");
            stage.name = "STAGE3";
            Undo.SetTransformParent(stage.transform, environment, "Parent Stage 3 model");
            stage.transform.localPosition = oldStage != null ? oldStage.transform.localPosition : Vector3.zero;
            stage.transform.localRotation = oldStage != null ? oldStage.transform.localRotation : Quaternion.identity;
            stage.transform.localScale = oldStage != null ? oldStage.transform.localScale : Vector3.one;
        }

        Transform[] nests = stage.GetComponentsInChildren<Transform>(true)
            .Where(item => item.name == "S3_BirdNest_01" ||
                           item.name == "S3_BirdNest_02" ||
                           item.name == "S3_BirdNest_03")
            .OrderBy(item => item.name, StringComparer.Ordinal)
            .ToArray();

        if (nests.Length != 3)
        {
            Debug.LogError($"Stage 3 model must contain three named bird nests; found {nests.Length}.");
            return false;
        }

        DisableOldTerrain(environment, stage, oldStage);
        List<MeshCollider> walkableMeshes = AddWalkableColliders(stage.transform, groundLayer);
        if (walkableMeshes.Count == 0)
        {
            Debug.LogError("Stage 3 model has no recognized trunk, stump, rock, or nest meshes.");
            return false;
        }

        if (!PlaceChicken(stage.transform, nests[0], whiteChicken, "NPC Ayam Putih") ||
            !PlaceChicken(stage.transform, nests[1], yellowChicken, "NPC Ayam Kuning"))
        {
            return false;
        }

        if (!SetupWoodpecker(stage.transform, nests, woodpeckerModel))
            return false;

        Bounds levelBounds = CombineBounds(walkableMeshes.Select(item => item.bounds));
        SetupWind(environment, levelBounds, walkableMeshes, windVfx);
        if (!SetupBreakableRock(environment, stage.transform, damageVfx) ||
            !SetupAudio(damageVfx, silkVfx) ||
            !SetupEarlierStageEffects(damageVfx, windVfx) ||
            !SetupProgression())
        {
            return false;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
        {
            Debug.LogError("Stage 3 objects were configured but the scene could not be saved.");
            return false;
        }

        AssetDatabase.SaveAssets();
        EditorPrefs.SetBool(WoodpeckerAnimationSetupKey, true);
        Debug.Log($"Stage 3 setup complete: {walkableMeshes.Count} walkable meshes, 2 chicken NPCs, woodpecker, wind, breakable rock, all skills, audio and VFX.");
        return true;
    }

    private static bool ConfigureSilkInteractions(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded || scene.name != "Stage3")
        {
            Debug.LogError("Open the Stage3 scene before configuring Silk interactions.");
            return false;
        }

        if (!TagExists("GrapplePoint"))
        {
            Debug.LogError("Stage3 Silk setup requires the GrapplePoint tag.");
            return false;
        }

        Transform detectorTransform = UnityEngine.Object.FindObjectsByType<Transform>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None)
            .FirstOrDefault(item =>
                item.gameObject.scene == scene &&
                item.name == "Deteksi Silk Camera");
        if (detectorTransform == null)
        {
            Debug.LogError("Stage3 is missing the Deteksi Silk Camera trigger.");
            return false;
        }

        BoxCollider detectorCollider = detectorTransform.GetComponent<BoxCollider>();
        if (detectorCollider == null)
        {
            Debug.LogError("Deteksi Silk Camera requires its existing BoxCollider.");
            return false;
        }

        Undo.RecordObject(detectorCollider, "Enable Silk camera detection trigger");
        detectorCollider.isTrigger = true;
        if (detectorTransform.GetComponent<DeteksiSilkCamera>() == null)
            Undo.AddComponent<DeteksiSilkCamera>(detectorTransform.gameObject);

        Transform[] grapplePoints = UnityEngine.Object.FindObjectsByType<Transform>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None)
            .Where(item =>
                item.gameObject.scene == scene &&
                item.CompareTag("GrapplePoint"))
            .ToArray();
        if (grapplePoints.Length == 0)
        {
            Debug.LogError("Stage3 has no objects tagged GrapplePoint.");
            return false;
        }

        foreach (Transform point in grapplePoints)
        {
            Renderer[] renderers = point.GetComponentsInChildren<Renderer>(true);
            Bounds bounds = renderers.Length > 0
                ? renderers[0].bounds
                : new Bounds(point.position, Vector3.one);
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);

            Vector3 posisiLokal = point.InverseTransformPoint(bounds.center);
            GameObject volume = FindChild(point, "Silk Target Volume");
            if (volume == null)
            {
                volume = new GameObject("Silk Target Volume");
                Undo.RegisterCreatedObjectUndo(volume, "Add GrapplePoint silk target volume");
                Undo.SetTransformParent(volume.transform, point, "Parent GrapplePoint target volume");
            }

            volume.layer = point.gameObject.layer;
            Undo.RecordObject(volume.transform, "Align GrapplePoint silk target volume");
            volume.transform.localPosition = posisiLokal;
            volume.transform.localRotation = Quaternion.identity;
            volume.transform.localScale = Vector3.one;

            SphereCollider targetCollider = volume.GetComponent<SphereCollider>();
            if (targetCollider == null)
                targetCollider = Undo.AddComponent<SphereCollider>(volume);

            float scale = Mathf.Max(
                Mathf.Abs(point.lossyScale.x),
                Mathf.Abs(point.lossyScale.y),
                Mathf.Abs(point.lossyScale.z),
                0.001f);
            Undo.RecordObject(targetCollider, "Configure GrapplePoint silk target volume");
            targetCollider.isTrigger = true;
            targetCollider.center = Vector3.zero;
            targetCollider.radius = 0.7f / scale;

            Light[] lights = point.GetComponentsInChildren<Light>(true);
            Light indicator = lights.FirstOrDefault(item => item.gameObject.name == "Point Light")
                ?? lights.FirstOrDefault();
            if (indicator == null)
            {
                GameObject lightObject = new GameObject("Silk Indicator Light");
                Undo.RegisterCreatedObjectUndo(lightObject, "Add GrapplePoint silk indicator light");
                Undo.SetTransformParent(lightObject.transform, point, "Parent GrapplePoint indicator light");
                lightObject.layer = point.gameObject.layer;
                indicator = Undo.AddComponent<Light>(lightObject);
            }

            foreach (Light light in lights)
            {
                if (light == indicator)
                    continue;

                Undo.RecordObject(light, "Disable duplicate GrapplePoint indicator light");
                light.enabled = false;
            }

            indicator.gameObject.SetActive(true);
            indicator.enabled = true;
            Undo.RecordObject(indicator.transform, "Position GrapplePoint silk indicator light");
            indicator.transform.localPosition = posisiLokal;
            indicator.transform.localRotation = Quaternion.identity;
            indicator.transform.localScale = Vector3.one;
            Undo.RecordObject(indicator, "Configure GrapplePoint silk indicator light");
            indicator.type = LightType.Point;
            indicator.color = new Color(0.45f, 1f, 0.68f);
            indicator.intensity = 1.6f;
            indicator.range = 4.5f;
            indicator.shadows = LightShadows.None;

            PrefabUtility.RecordPrefabInstancePropertyModifications(point);
            PrefabUtility.RecordPrefabInstancePropertyModifications(volume.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(targetCollider);
            PrefabUtility.RecordPrefabInstancePropertyModifications(indicator.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(indicator);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
        {
            Debug.LogError("Silk interactions were configured but Stage3 could not be saved.");
            return false;
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"Stage 3 Silk setup complete: camera detector and {grapplePoints.Length} GrapplePoint target(s).");
        return true;
    }

    private static T LoadRequired<T>(string path) where T : UnityEngine.Object
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null)
            Debug.LogError($"Required Stage 3 asset is missing: {path}");
        return asset;
    }

    private static bool TagExists(string tag)
    {
        return UnityEditorInternal.InternalEditorUtility.tags.Contains(tag);
    }

    private static GameObject FindChild(Transform root, string name)
    {
        foreach (Transform child in root)
        {
            if (child.name == name)
                return child.gameObject;
        }

        return null;
    }

    private static void DisableOldTerrain(Transform environment, GameObject stage, GameObject oldStage)
    {
        if (oldStage != null && oldStage != stage && oldStage.activeSelf)
        {
            Undo.RecordObject(oldStage, "Disable Stage 2 model in Stage 3");
            oldStage.SetActive(false);
        }

        foreach (Transform child in environment)
        {
            if (child.gameObject == stage || child.gameObject == oldStage)
                continue;

            if (!child.name.StartsWith("Tanah.", StringComparison.Ordinal) &&
                !child.name.StartsWith("Kumbang_wall", StringComparison.Ordinal) &&
                child.name != "Pilar")
            {
                continue;
            }

            if (child.gameObject.activeSelf)
            {
                Undo.RecordObject(child.gameObject, "Disable old Stage 2 terrain");
                child.gameObject.SetActive(false);
            }
        }
    }

    private static List<MeshCollider> AddWalkableColliders(Transform stage, int groundLayer)
    {
        List<MeshCollider> colliders = new List<MeshCollider>();
        foreach (MeshFilter filter in stage.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null || !IsWalkablePart(filter.transform, stage))
                continue;

            GameObject target = filter.gameObject;
            MeshCollider meshCollider = target.GetComponent<MeshCollider>();
            if (meshCollider == null)
                meshCollider = Undo.AddComponent<MeshCollider>(target);

            meshCollider.sharedMesh = filter.sharedMesh;
            meshCollider.convex = false;
            target.layer = groundLayer;
            target.tag = "Ground";
            colliders.Add(meshCollider);
        }

        return colliders;
    }

    private static bool IsWalkablePart(Transform item, Transform stage)
    {
        for (Transform current = item; current != null && current != stage; current = current.parent)
        {
            string name = current.name;
            if (name.StartsWith("S3_BirdNest_", StringComparison.Ordinal) ||
                name.StartsWith("S3_Rock_", StringComparison.Ordinal) ||
                name.StartsWith("S3_Stump_", StringComparison.Ordinal) ||
                name == "S3_GiantTree_Trunk" ||
                name.StartsWith("S3_Tree_", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool PlaceChicken(Transform stage, Transform nest, GameObject prefab, string name)
    {
        GameObject chicken = FindChild(stage, name);
        if (chicken == null)
        {
            chicken = PrefabUtility.InstantiatePrefab(prefab, stage.gameObject.scene) as GameObject;
            if (chicken == null)
            {
                Debug.LogError($"Could not instantiate {name}.");
                return false;
            }

            Undo.RegisterCreatedObjectUndo(chicken, $"Add {name}");
            chicken.name = name;
            Undo.SetTransformParent(chicken.transform, stage, $"Parent {name}");
        }

        Bounds nestBounds = RendererBounds(nest);
        chicken.transform.rotation = nest.rotation;

        Bounds chickenBounds = RendererBounds(chicken.transform);
        float nestWidth = Mathf.Max(nestBounds.size.x, nestBounds.size.z);
        float chickenWidth = Mathf.Max(chickenBounds.size.x, chickenBounds.size.z);
        float scale = Mathf.Clamp(nestWidth * 0.55f / Mathf.Max(chickenWidth, 0.01f), 0.15f, 1f);
        chicken.transform.localScale = Vector3.one * scale;

        chickenBounds = RendererBounds(chicken.transform);
        Vector3 position = nestBounds.center;
        position.y = nestBounds.max.y + 0.04f - (chickenBounds.min.y - chicken.transform.position.y);
        chicken.transform.position = position;

        foreach (Collider collider in chicken.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;

        return true;
    }

    private static bool SetupWoodpecker(Transform stage, Transform[] nests, GameObject modelPrefab)
    {
        if (nests == null || nests.Length != 3)
        {
            Debug.LogError("Stage 3 woodpecker requires all three bird nests.");
            return false;
        }

        BurungPelatuk woodpecker = UnityEngine.Object.FindObjectsByType<BurungPelatuk>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None).FirstOrDefault();
        if (woodpecker == null)
        {
            GameObject root = new GameObject("Burung Pelatuk Stage 3");
            Undo.RegisterCreatedObjectUndo(root, "Add Stage 3 woodpecker");
            Undo.SetTransformParent(root.transform, stage, "Parent Stage 3 woodpecker");

            PhotonView photonView = Undo.AddComponent<PhotonView>(root);
            photonView.sceneViewId = FindFreeSceneViewId(stage.gameObject.scene);
            SphereCollider trigger = Undo.AddComponent<SphereCollider>(root);
            trigger.radius = 0.25f;
            trigger.isTrigger = true;
            woodpecker = Undo.AddComponent<BurungPelatuk>(root);
        }
        else if (!woodpecker.transform.IsChildOf(stage))
        {
            Undo.SetTransformParent(woodpecker.transform, stage, "Parent Stage 3 woodpecker");
        }

        Transform nest = nests[2];
        Bounds nestBounds = RendererBounds(nest);
        woodpecker.transform.position = nestBounds.center + Vector3.up * (nestBounds.extents.y + 1.5f);
        SerializedObject settings = new SerializedObject(woodpecker);
        SerializedProperty modelProperty = settings.FindProperty("model");
        if (modelProperty == null)
        {
            Debug.LogError("BurungPelatuk has no serialized model field.");
            return false;
        }

        bool rootIsBirdModel =
            PrefabUtility.GetCorrespondingObjectFromSource(woodpecker.gameObject) == modelPrefab;
        GameObject visual;
        if (rootIsBirdModel)
        {
            GameObject duplicateVisual = FindChild(woodpecker.transform, "Burung Dara Visual");
            if (duplicateVisual != null)
            {
                Undo.RecordObject(duplicateVisual, "Disable duplicate woodpecker model");
                duplicateVisual.SetActive(false);
            }

            woodpecker.gameObject.name = "Burung Pelatuk Stage 3";
            visual = woodpecker.gameObject;
        }
        else
        {
            visual = FindChild(woodpecker.transform, "Burung Dara Visual");
            if (visual == null)
            {
                visual = PrefabUtility.InstantiatePrefab(modelPrefab, stage.gameObject.scene) as GameObject;
                if (visual == null)
                {
                    Debug.LogError("Could not instantiate the Burung_Dara model.");
                    return false;
                }

                Undo.RegisterCreatedObjectUndo(visual, "Add Burung Dara woodpecker model");
                visual.name = "Burung Dara Visual";
                Undo.SetTransformParent(visual.transform, woodpecker.transform, "Parent Burung Dara model");
            }

            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
        }

        modelProperty.objectReferenceValue = visual.transform;
        Transform[] waypoints = SetupBirdWaypoints(stage, nests);
        SerializedProperty waypointProperty = settings.FindProperty("waypointTerbang");
        SerializedProperty modeProperty = settings.FindProperty("modeTerbang");
        if (waypointProperty == null || modeProperty == null ||
            settings.FindProperty("jarakDeteksiSerang") == null)
        {
            Debug.LogError("BurungPelatuk is missing its route or dive-attack settings.");
            return false;
        }

        waypointProperty.arraySize = waypoints.Length;
        for (int i = 0; i < waypoints.Length; i++)
            waypointProperty.GetArrayElementAtIndex(i).objectReferenceValue = waypoints[i];

        modeProperty.enumValueIndex = 1;
        settings.FindProperty("kecepatanTerbang").floatValue = 4f;
        settings.FindProperty("jedaWaypoint").floatValue = 0.8f;
        settings.FindProperty("jarakDeteksiSerang").floatValue = 16f;
        settings.FindProperty("radiusSerang").floatValue = 0.45f;
        settings.FindProperty("waktuPeringatan").floatValue = 1.6f;
        settings.FindProperty("waktuDash").floatValue = 0.45f;
        settings.ApplyModifiedPropertiesWithoutUndo();
        return ConfigureWoodpeckerAnimation(woodpecker);
    }

    private static bool ConfigureWoodpeckerAnimation(BurungPelatuk woodpecker)
    {
        ModelImporter importer = AssetImporter.GetAtPath(WoodpeckerModelPath) as ModelImporter;
        if (importer == null)
        {
            Debug.LogError($"Could not load the woodpecker model importer at {WoodpeckerModelPath}.");
            return false;
        }

        ModelImporterClipAnimation[] configuredClips = importer.clipAnimations;
        string[] requiredClipNames = { "Fly", "Attack_Start", "Attack_Loop" };
        ModelImporterClipAnimation[] clipAnimations = requiredClipNames.All(name =>
                configuredClips.Any(clip => clip.name == name))
            ? configuredClips
            : ResolveWoodpeckerClips(importer.defaultClipAnimations, requiredClipNames);
        if (clipAnimations.Length == 0)
        {
            Debug.LogError("Burung_Dara.fbx contains no importable animation clips.");
            return false;
        }

        if (requiredClipNames.Any(name => !clipAnimations.Any(clip => clip.name == name)))
        {
            Debug.LogError(
                $"Burung_Dara.fbx must contain Fly, Attack_Start and Attack_Loop takes. " +
                $"Found: {string.Join(", ", clipAnimations.Select(clip => clip.name))}");
            return false;
        }

        bool importerChanged =
            importer.animationType != ModelImporterAnimationType.Generic ||
            importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel ||
            !importer.preserveHierarchy ||
            !clipAnimations.Select(clip => clip.name).SequenceEqual(
                configuredClips.Select(clip => clip.name));

        foreach (ModelImporterClipAnimation clip in clipAnimations)
        {
            bool loop = clip.name == "Fly" || clip.name == "Attack_Loop";
            if (clip.loopTime != loop || clip.loopPose != loop)
                importerChanged = true;
            clip.loopTime = loop;
            clip.loopPose = loop;
        }

        if (importerChanged)
        {
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.preserveHierarchy = true;
            importer.clipAnimations = clipAnimations;
            importer.SaveAndReimport();

            importer = AssetImporter.GetAtPath(WoodpeckerModelPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError($"Could not reload the woodpecker model importer at {WoodpeckerModelPath}.");
                return false;
            }

            Scene scene = EditorSceneManager.GetActiveScene();
            woodpecker = UnityEngine.Object.FindObjectsByType<BurungPelatuk>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None).FirstOrDefault(item => item.gameObject.scene == scene);
            if (woodpecker == null)
            {
                Debug.LogError("The woodpecker scene object was lost while reimporting its animation model.");
                return false;
            }
        }

        UnityEngine.Object[] modelAssets = AssetDatabase.LoadAllAssetsAtPath(WoodpeckerModelPath);
        string[] clipNames = importer.clipAnimations.Select(clip => clip.name).ToArray();
        AnimationClip[] clips = modelAssets.OfType<AnimationClip>()
            .Where(clip => clip.length > 0f && clipNames.Contains(clip.name))
            .ToArray();
        AnimationClip flightClip = clips.FirstOrDefault(clip => clip.name == "Fly");
        AnimationClip attackStartClip = clips.FirstOrDefault(clip => clip.name == "Attack_Start");
        AnimationClip attackLoopClip = clips.FirstOrDefault(clip => clip.name == "Attack_Loop");
        Avatar avatar = modelAssets.OfType<Avatar>().FirstOrDefault(item => item.isValid);
        if (flightClip == null || attackStartClip == null || attackLoopClip == null || avatar == null)
        {
            Debug.LogError(
                $"Could not resolve the woodpecker Fly, Attack_Start, Attack_Loop clips or Generic Avatar. " +
                $"Clips: {string.Join(", ", modelAssets.OfType<AnimationClip>().Select(clip => clip.name))}");
            return false;
        }

        SerializedObject birdSettings = new SerializedObject(woodpecker);
        Transform model = birdSettings.FindProperty("model").objectReferenceValue as Transform;
        if (model == null)
        {
            GameObject visual = FindChild(woodpecker.transform, "Burung Dara Visual");
            model = visual != null ? visual.transform : woodpecker.transform;
        }

        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(
            WoodpeckerControllerPath);
        if (controller == null)
            controller = AnimatorController.CreateAnimatorControllerAtPath(WoodpeckerControllerPath);

        const string attackParameter = "IsAttacking";
        AnimatorControllerParameter existingParameter = controller.parameters
            .FirstOrDefault(parameter => parameter.name == attackParameter);
        if (existingParameter == null)
        {
            controller.AddParameter(attackParameter, AnimatorControllerParameterType.Bool);
        }
        else if (existingParameter.type != AnimatorControllerParameterType.Bool)
        {
            Debug.LogError(
                $"The '{attackParameter}' parameter in {WoodpeckerControllerPath} must be a bool.");
            return false;
        }

        AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
        AnimatorState flightState = GetOrCreateState(stateMachine, "Terbang", new Vector3(200f, 50f));
        AnimatorState attackStartState = GetOrCreateState(
            stateMachine, "Attack_Start", new Vector3(450f, 0f));
        AnimatorState attackLoopState = GetOrCreateState(
            stateMachine, "Attack_Loop", new Vector3(700f, 50f));

        flightState.motion = flightClip;
        flightState.speed = 1f;
        attackStartState.motion = attackStartClip;
        attackStartState.speed = 1f;
        attackLoopState.motion = attackLoopClip;
        attackLoopState.speed = 1f;
        stateMachine.defaultState = flightState;
        ConfigureTransition(
            flightState, attackStartState, false, 0f, attackParameter, AnimatorConditionMode.If);
        ConfigureTransition(
            attackStartState, attackLoopState, true, 1f, null, AnimatorConditionMode.If);
        ConfigureTransition(
            attackLoopState, flightState, false, 0f, attackParameter, AnimatorConditionMode.IfNot);
        EditorUtility.SetDirty(controller);

        Animator animator = model.GetComponent<Animator>();
        if (animator == null)
            animator = Undo.AddComponent<Animator>(model.gameObject);

        Undo.RecordObject(animator, "Configure Stage 3 woodpecker animation");
        animator.avatar = avatar;
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.enabled = true;
        EditorUtility.SetDirty(animator);
        PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
        return true;
    }

    private static ModelImporterClipAnimation[] ResolveWoodpeckerClips(
        ModelImporterClipAnimation[] availableClips,
        string[] requiredClipNames)
    {
        List<ModelImporterClipAnimation> resolved = new List<ModelImporterClipAnimation>();
        foreach (string clipName in requiredClipNames)
        {
            ModelImporterClipAnimation clip = availableClips
                .Where(candidate =>
                    candidate.takeName == clipName ||
                    candidate.name == clipName ||
                    candidate.name.EndsWith("|" + clipName, StringComparison.Ordinal))
                .OrderByDescending(candidate =>
                    candidate.name.IndexOf("Pigeon Rig|", StringComparison.Ordinal) >= 0)
                .FirstOrDefault();
            if (clip == null)
                continue;

            clip.name = clipName;
            resolved.Add(clip);
        }

        return resolved.ToArray();
    }

    private static AnimatorState GetOrCreateState(
        AnimatorStateMachine stateMachine,
        string stateName,
        Vector3 position)
    {
        AnimatorState state = stateMachine.states
            .Select(item => item.state)
            .FirstOrDefault(item => item.name == stateName);
        return state != null ? state : stateMachine.AddState(stateName, position);
    }

    private static void ConfigureTransition(
        AnimatorState from,
        AnimatorState to,
        bool hasExitTime,
        float exitTime,
        string parameter,
        AnimatorConditionMode conditionMode)
    {
        AnimatorStateTransition transition = from.transitions
            .FirstOrDefault(item => item.destinationState == to);
        if (transition == null)
            transition = from.AddTransition(to);

        transition.hasExitTime = hasExitTime;
        transition.exitTime = exitTime;
        transition.hasFixedDuration = true;
        transition.duration = hasExitTime ? 0.02f : 0.08f;
        transition.canTransitionToSelf = false;
        foreach (AnimatorCondition condition in transition.conditions)
            transition.RemoveCondition(condition);

        if (!string.IsNullOrEmpty(parameter))
            transition.AddCondition(conditionMode, 0f, parameter);
    }

    private static Transform[] SetupBirdWaypoints(Transform stage, Transform[] nests)
    {
        GameObject route = FindChild(stage, "Waypoints Burung Pelatuk");
        if (route == null)
        {
            route = new GameObject("Waypoints Burung Pelatuk");
            Undo.RegisterCreatedObjectUndo(route, "Add woodpecker flight route");
            Undo.SetTransformParent(route.transform, stage, "Parent woodpecker flight route");
        }

        Transform[] waypoints = new Transform[nests.Length];
        for (int i = 0; i < nests.Length; i++)
        {
            string waypointName = $"Waypoint Burung {i + 1:00}";
            GameObject waypoint = FindChild(route.transform, waypointName);
            if (waypoint == null)
            {
                waypoint = new GameObject(waypointName);
                Undo.RegisterCreatedObjectUndo(waypoint, "Add woodpecker waypoint");
                Undo.SetTransformParent(waypoint.transform, route.transform, "Parent woodpecker waypoint");

                Bounds nestBounds = RendererBounds(nests[i]);
                waypoint.transform.position = nestBounds.center +
                    Vector3.up * (nestBounds.extents.y + 2.5f);
            }

            waypoints[i] = waypoint.transform;
        }

        return waypoints;
    }

    private static void SetupWind(Transform environment, Bounds levelBounds, List<MeshCollider> walkableMeshes, GameObject windVfx)
    {
        AnginBerkala existingWind = UnityEngine.Object.FindObjectsByType<AnginBerkala>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None).FirstOrDefault();
        GameObject zone = FindChild(environment, "Stage3 Wind Zone");
        if (zone == null && existingWind != null)
            zone = existingWind.gameObject;

        if (zone == null)
        {
            zone = new GameObject("Stage3 Wind Zone");
            Undo.RegisterCreatedObjectUndo(zone, "Add Stage 3 wind zone");
            Undo.SetTransformParent(zone.transform, environment, "Parent Stage 3 wind zone");
        }
        else if (!zone.transform.IsChildOf(environment))
        {
            Undo.SetTransformParent(zone.transform, environment, "Parent Stage 3 wind zone");
        }

        zone.name = "Stage3 Wind Zone";

        List<float> surfaceHeights = walkableMeshes.Select(item => item.bounds.max.y).OrderBy(value => value).ToList();
        float surfaceHeight = surfaceHeights[surfaceHeights.Count / 2];
        zone.transform.position = new Vector3(levelBounds.center.x, surfaceHeight + 2.5f, levelBounds.center.z);

        BoxCollider trigger = zone.GetComponent<BoxCollider>();
        if (trigger == null)
            trigger = Undo.AddComponent<BoxCollider>(zone);
        trigger.isTrigger = true;
        trigger.size = new Vector3(Mathf.Clamp(levelBounds.size.x * 0.2f, 8f, 16f), 5f, Mathf.Max(4f, levelBounds.size.z));

        AnginBerkala wind = zone.GetComponent<AnginBerkala>();
        if (wind == null)
            wind = Undo.AddComponent<AnginBerkala>(zone);

        SerializedObject settings = new SerializedObject(wind);
        settings.FindProperty("jadwal.interval").floatValue = 5f;
        settings.FindProperty("jadwal.durasi").floatValue = 3.5f;
        settings.FindProperty("jadwal.peringatan").floatValue = 1.5f;
        settings.FindProperty("kekuatan.arah").floatValue = -1f;
        settings.FindProperty("kekuatan.kecepatan").floatValue = 7f;
        settings.FindProperty("visual.lebar").floatValue = trigger.size.x;
        settings.FindProperty("visual.tinggi").floatValue = trigger.size.y;
        settings.FindProperty("visual.ukuranPartikel").floatValue = 0.45f;
        settings.FindProperty("visual.lajuPartikel").floatValue = 60f;
        settings.FindProperty("visual.skalaVfxPrefab").floatValue = 2.5f;
        settings.FindProperty("vfxAnginPrefab").objectReferenceValue = windVfx;
        settings.ApplyModifiedPropertiesWithoutUndo();
    }

    private static bool SetupBreakableRock(Transform environment, Transform stage, GameObject damageVfx)
    {
        GameObject rock = FindChild(environment, "Batu Hancur Stage 3");
        if (rock == null)
        {
            Transform source = stage.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(item => item.name.StartsWith("S3_Rock_", StringComparison.Ordinal));
            MeshFilter filter = source != null ? source.GetComponentInChildren<MeshFilter>(true) : null;
            MeshRenderer renderer = filter != null ? filter.GetComponent<MeshRenderer>() : null;

            if (filter == null || renderer == null)
            {
                Debug.LogError("Could not find a Stage 3 rock mesh for the smash challenge.");
                return false;
            }

            rock = new GameObject("Batu Hancur Stage 3");
            Undo.RegisterCreatedObjectUndo(rock, "Add Stage 3 breakable rock");
            Undo.SetTransformParent(rock.transform, environment, "Parent Stage 3 breakable rock");
            rock.transform.SetPositionAndRotation(filter.transform.position, filter.transform.rotation);
            rock.transform.localScale = filter.transform.lossyScale;

            MeshFilter rockMesh = Undo.AddComponent<MeshFilter>(rock);
            rockMesh.sharedMesh = filter.sharedMesh;
            MeshRenderer rockRenderer = Undo.AddComponent<MeshRenderer>(rock);
            rockRenderer.sharedMaterials = renderer.sharedMaterials;
            MeshCollider collider = Undo.AddComponent<MeshCollider>(rock);
            collider.sharedMesh = filter.sharedMesh;

            rock.tag = "Breakable";
            PhotonView photonView = Undo.AddComponent<PhotonView>(rock);
            photonView.sceneViewId = FindFreeSceneViewId(environment.gameObject.scene);
            BreakableObject breakable = Undo.AddComponent<BreakableObject>(rock);
            SerializedObject settings = new SerializedObject(breakable);
            settings.FindProperty("vfxHancur").objectReferenceValue = damageVfx;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }
        else
        {
            BreakableObject breakable = rock.GetComponent<BreakableObject>();
            if (breakable == null)
                breakable = Undo.AddComponent<BreakableObject>(rock);

            SerializedObject settings = new SerializedObject(breakable);
            settings.FindProperty("vfxHancur").objectReferenceValue = damageVfx;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        return true;
    }

    private static bool SetupAudio(GameObject damageVfx, GameObject silkVfx)
    {
        GameAudio audio = UnityEngine.Object.FindObjectsByType<GameAudio>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None).FirstOrDefault();

        if (audio == null)
        {
            Debug.LogError("Stage3 has no GameAudio component.");
            return false;
        }

        string audioFolder = "Assets/Scenes/Audio/";
        string[] names =
        {
            "inflate.wav",
            "Webshot.wav",
            "cahaya.wav",
            "smash.wav",
            "baja.wav",
            "dorong.wav",
            "dangerous.wav",
            "windy.wav"
        };
        AudioClip[] clips = names.Select(name => LoadRequired<AudioClip>(audioFolder + name)).ToArray();
        if (clips.Any(clip => clip == null))
            return false;

        SerializedObject settings = new SerializedObject(audio);
        string[] properties =
        {
            "limauInflate",
            "limauSilk",
            "limauBioluminescence",
            "dragonSmash",
            "dragonSteelSkin",
            "dragonPush",
            "birdWarning",
            "wind"
        };

        for (int i = 0; i < properties.Length; i++)
            settings.FindProperty(properties[i]).objectReferenceValue = clips[i];

        settings.ApplyModifiedPropertiesWithoutUndo();

        if (!ConfigureLimauPrefab(silkVfx) || !ConfigureDragonSmashVfx(damageVfx))
            return false;

        foreach (BreakableObject breakable in UnityEngine.Object.FindObjectsByType<BreakableObject>(
                     FindObjectsInactive.Include,
                     FindObjectsSortMode.None))
        {
            SerializedObject breakableSettings = new SerializedObject(breakable);
            breakableSettings.FindProperty("vfxHancur").objectReferenceValue = damageVfx;
            breakableSettings.ApplyModifiedPropertiesWithoutUndo();
        }

        return true;
    }

    private static bool SetupEarlierStageEffects(GameObject damageVfx, GameObject windVfx)
    {
        string[] scenePaths =
        {
            "Assets/Scenes/Stage1.unity",
            "Assets/Scenes/Stage2.unity"
        };
        Scene activeScene = SceneManager.GetActiveScene();
        string[] audioNames =
        {
            "inflate.wav",
            "Webshot.wav",
            "cahaya.wav",
            "smash.wav",
            "baja.wav",
            "dorong.wav",
            "dangerous.wav",
            "windy.wav"
        };
        AudioClip[] clips = audioNames
            .Select(name => AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Scenes/Audio/" + name))
            .ToArray();

        if (clips.Any(clip => clip == null))
        {
            Debug.LogError("Could not load all Stage 1/2 skill and hazard audio clips.");
            return false;
        }

        bool success = true;
        foreach (string path in scenePaths)
        {
            Scene scene = SceneManager.GetSceneByPath(path);
            bool openedHere = !scene.IsValid() || !scene.isLoaded;
            if (openedHere)
            {
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                if (!scene.IsValid() || !scene.isLoaded)
                {
                    Debug.LogError($"Could not open scene for effects setup: {path}.");
                    success = false;
                    continue;
                }
            }

            bool changed = false;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (GameAudio audio in root.GetComponentsInChildren<GameAudio>(true))
                    changed |= SetSkillAudio(audio, clips);

                foreach (AnginBerkala wind in root.GetComponentsInChildren<AnginBerkala>(true))
                {
                    SerializedObject settings = new SerializedObject(wind);
                    settings.FindProperty("vfxAnginPrefab").objectReferenceValue = windVfx;
                    changed |= settings.ApplyModifiedPropertiesWithoutUndo();
                }

                foreach (BreakableObject breakable in root.GetComponentsInChildren<BreakableObject>(true))
                {
                    SerializedObject settings = new SerializedObject(breakable);
                    settings.FindProperty("vfxHancur").objectReferenceValue = damageVfx;
                    changed |= settings.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            if (changed)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene))
                {
                    Debug.LogError($"Could not save effects for {path}.");
                    success = false;
                }
            }

            if (openedHere)
            {
                if (!EditorSceneManager.CloseScene(scene, true))
                {
                    Debug.LogError($"Could not close effects scene after setup: {path}.");
                    success = false;
                }
            }
        }

        Scene currentScene = SceneManager.GetActiveScene();
        if (activeScene.IsValid() && currentScene != activeScene &&
            !SceneManager.SetActiveScene(activeScene))
        {
            Debug.LogError("Could not restore the active scene after setting up earlier stages.");
            success = false;
        }

        return success;
    }

    private static bool SetSkillAudio(GameAudio audio, AudioClip[] clips)
    {
        SerializedObject settings = new SerializedObject(audio);
        string[] properties =
        {
            "limauInflate",
            "limauSilk",
            "limauBioluminescence",
            "dragonSmash",
            "dragonSteelSkin",
            "dragonPush",
            "birdWarning",
            "wind"
        };

        for (int i = 0; i < properties.Length; i++)
            settings.FindProperty(properties[i]).objectReferenceValue = clips[i];

        return settings.ApplyModifiedPropertiesWithoutUndo();
    }

    private static bool ConfigureLimauPrefab(GameObject silkVfx)
    {
        const string path = "Assets/Resources/Limau.prefab";
        GameObject contents = PrefabUtility.LoadPrefabContents(path);
        if (contents == null)
        {
            Debug.LogError($"Could not load prefab contents: {path}");
            return false;
        }

        try
        {
            LimauSkillVisuals visuals = contents.GetComponentInChildren<LimauSkillVisuals>(true);
            if (visuals == null)
            {
                Debug.LogError("Limau prefab has no LimauSkillVisuals component.");
                return false;
            }

            SerializedObject settings = new SerializedObject(visuals);
            settings.FindProperty("vfxSilkPrefab").objectReferenceValue = silkVfx;
            settings.ApplyModifiedPropertiesWithoutUndo();
            if (PrefabUtility.SaveAsPrefabAsset(contents, path) == null)
            {
                Debug.LogError($"Could not save Limau prefab: {path}");
                return false;
            }

            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    private static bool ConfigureDragonSmashVfx(GameObject damageVfx)
    {
        string[] paths =
        {
            "Assets/Resources/Dragon.prefab",
            "Assets/Resources/PlayerPrefabs/PlayerDragon.prefab"
        };

        foreach (string path in paths)
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(path);
            if (contents == null)
            {
                Debug.LogError($"Could not load Dragon prefab: {path}");
                return false;
            }

            try
            {
                DragonSkillVisuals visuals = contents.GetComponentInChildren<DragonSkillVisuals>(true);
                if (visuals == null)
                {
                    Debug.LogError($"Dragon prefab has no DragonSkillVisuals component: {path}");
                    return false;
                }

                SerializedObject settings = new SerializedObject(visuals);
                SerializedProperty vfxProperty = settings.FindProperty("vfxPukulPrefab");
                if (vfxProperty == null)
                {
                    Debug.LogError($"DragonSkillVisuals has no smash VFX prefab field: {path}");
                    return false;
                }

                vfxProperty.objectReferenceValue = damageVfx;
                settings.ApplyModifiedPropertiesWithoutUndo();
                if (PrefabUtility.SaveAsPrefabAsset(contents, path) == null)
                {
                    Debug.LogError($"Could not save Dragon smash VFX to prefab: {path}");
                    return false;
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        return true;
    }

    private static bool SetupProgression()
    {
        BiomeProgression progression = UnityEngine.Object.FindObjectsByType<BiomeProgression>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None).FirstOrDefault();

        if (progression == null)
        {
            Debug.LogError("Stage3 has no BiomeProgression component.");
            return false;
        }

        SerializedObject settings = new SerializedObject(progression);
        settings.FindProperty("levelAwal").intValue = 3;
        settings.FindProperty("limauInflateTersedia").boolValue = true;
        settings.FindProperty("limauBioluminesensiTersedia").boolValue = true;
        settings.FindProperty("limauGrapplingSilkTersedia").boolValue = true;
        settings.FindProperty("dragonPushTersedia").boolValue = true;
        settings.FindProperty("dragonDestroyTersedia").boolValue = true;
        settings.FindProperty("dragonSteelSkinTersedia").boolValue = true;
        settings.ApplyModifiedPropertiesWithoutUndo();
        return true;
    }

    private static int FindFreeSceneViewId(Scene scene)
    {
        HashSet<int> used = new HashSet<int>(
            scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<PhotonView>(true))
                .Select(view => view.sceneViewId)
                .Where(id => id > 0));

        for (int id = 1; id < PhotonNetwork.MAX_VIEW_IDS; id++)
        {
            if (!used.Contains(id))
                return id;
        }

        throw new InvalidOperationException("No free Photon scene ViewID remains for Stage3.");
    }

    private static Bounds RendererBounds(Transform root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
            return new Bounds(root.position, Vector3.one * 0.5f);

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);
        return bounds;
    }

    private static Bounds CombineBounds(IEnumerable<Bounds> values)
    {
        using (IEnumerator<Bounds> enumerator = values.GetEnumerator())
        {
            if (!enumerator.MoveNext())
                return new Bounds(Vector3.zero, Vector3.one);

            Bounds bounds = enumerator.Current;
            while (enumerator.MoveNext())
                bounds.Encapsulate(enumerator.Current);
            return bounds;
        }
    }
}
