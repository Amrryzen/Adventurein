using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

[InitializeOnLoad]
public static class PlayerDragonSetup
{
    private const string DragonPrefabPath = "Assets/Resources/Dragon.prefab";
    private const string ModelPath = "Assets/Resources/PlayerDragon.fbx";
    private const string OutputFolder = "Assets/Resources/PlayerPrefabs";
    private const string PrefabPath = OutputFolder + "/PlayerDragon.prefab";
    private const string ControllerPath = OutputFolder + "/PlayerDragon.controller";

    private static readonly string[] ClipNames =
    {
        "Dragon_Idle",
        "Dragon_Walk",
        "Dragon_Jump_Start",
        "Dragon_Jump_Air",
        "Dragon_Land",
        "Dragon_Smash_Charge_Start",
        "Dragon_Smash_Charge_Hold",
        "Dragon_Smash_Release",
        "Dragon_Smash_Tap",
        "Dragon_Push",
        "Dragon_Pull",
        "Dragon_Steel_In",
        "Dragon_Steel_Hold",
        "Dragon_Steel_Out"
    };

    private static readonly HashSet<string> LoopingClipNames = new()
    {
        "Dragon_Idle",
        "Dragon_Walk",
        "Dragon_Jump_Air",
        "Dragon_Smash_Charge_Hold",
        "Dragon_Push",
        "Dragon_Pull",
        "Dragon_Steel_Hold"
    };

    static PlayerDragonSetup()
    {
        EditorApplication.delayCall += BuildIfMissing;
    }

    [MenuItem("Tools/Adventurein/Build PlayerDragon Prefab")]
    private static void BuildPrefab()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("Stop Play Mode before building the PlayerDragon prefab.");
            return;
        }

        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null ||
            AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
        {
            Debug.LogError(
                $"PlayerDragon output already exists. Review it before replacing: {PrefabPath}");
            return;
        }

        GameObject sourcePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DragonPrefabPath);
        ModelImporter importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
        if (sourcePrefab == null || importer == null)
        {
            Debug.LogError("Dragon source prefab or PlayerDragon FBX importer is missing.");
            return;
        }

        if (!PrepareImporter(importer))
            return;

        Dictionary<string, AnimationClip> clips = LoadClips();
        if (clips == null)
            return;

        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath)
            .OfType<Avatar>()
            .FirstOrDefault(candidate => candidate.isValid);
        if (avatar == null)
        {
            Debug.LogError("PlayerDragon FBX did not produce a valid Generic Avatar.");
            return;
        }

        if (!AssetDatabase.IsValidFolder(OutputFolder))
            AssetDatabase.CreateFolder("Assets/Resources", "PlayerPrefabs");

        AnimatorController controller = CreateController(clips);
        if (controller == null)
            return;

        GameObject root = null;
        try
        {
            root = PrefabUtility.LoadPrefabContents(DragonPrefabPath);
            ConfigurePrefab(root, clips, avatar, controller);

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            if (savedPrefab == null)
            {
                Debug.LogError($"Could not save PlayerDragon prefab at {PrefabPath}.");
                return;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            CapsuleCollider capsule = savedPrefab.GetComponent<CapsuleCollider>();
            Debug.Log(
                $"Built {PrefabPath}: {clips.Count} animation clips, " +
                $"Capsule direction={capsule.direction}, radius={capsule.radius:0.00}, " +
                $"height={capsule.height:0.00}. The original Dragon prefab was preserved.");
        }
        finally
        {
            if (root != null)
                PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void BuildIfMissing()
    {
        const string completedKey = "Adventurein.PlayerDragonPrefabBuilt.v1";
        const string sessionKey = "Adventurein.PlayerDragonPrefabBuildAttempted";

        if (EditorPrefs.GetBool(completedKey, false) ||
            SessionState.GetBool(sessionKey, false) ||
            EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
        {
            EditorPrefs.SetBool(completedKey, true);
            return;
        }

        SessionState.SetBool(sessionKey, true);
        BuildPrefab();
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
            EditorPrefs.SetBool(completedKey, true);
    }

    private static bool PrepareImporter(ModelImporter importer)
    {
        importer.importAnimation = true;
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;

        ModelImporterClipAnimation[] clipSettings = importer.defaultClipAnimations;
        if (clipSettings.Length != ClipNames.Length)
        {
            Debug.LogError(
                $"Expected {ClipNames.Length} PlayerDragon clips but importer exposes " +
                $"{clipSettings.Length}. No prefab was created.");
            return false;
        }

        foreach (ModelImporterClipAnimation clip in clipSettings)
        {
            if (!ClipNames.Contains(clip.name))
            {
                Debug.LogError($"Unexpected PlayerDragon clip '{clip.name}'.");
                return false;
            }

            clip.loopTime = LoopingClipNames.Contains(clip.name);
            clip.loopPose = clip.loopTime;
        }

        importer.clipAnimations = clipSettings;
        importer.SaveAndReimport();
        return true;
    }

    private static Dictionary<string, AnimationClip> LoadClips()
    {
        Dictionary<string, AnimationClip> clips = AssetDatabase.LoadAllAssetsAtPath(ModelPath)
            .OfType<AnimationClip>()
            .Where(clip => !clip.name.StartsWith("__", StringComparison.Ordinal))
            .ToDictionary(clip => clip.name);

        string[] missing = ClipNames.Where(name => !clips.ContainsKey(name)).ToArray();
        if (missing.Length > 0)
        {
            Debug.LogError("PlayerDragon FBX clips missing after import: " + string.Join(", ", missing));
            return null;
        }

        return clips;
    }

    private static AnimatorController CreateController(
        IReadOnlyDictionary<string, AnimationClip> clips)
    {
        AnimatorController controller =
            AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        if (controller == null)
        {
            Debug.LogError($"Could not create Animator Controller at {ControllerPath}.");
            return null;
        }

        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter(new AnimatorControllerParameter
        {
            name = "Grounded",
            type = AnimatorControllerParameterType.Bool,
            defaultBool = true
        });
        controller.AddParameter("JumpStart", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("IsPushing", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsPulling", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsSteelSkin", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsSmashCharging", AnimatorControllerParameterType.Bool);
        controller.AddParameter("SmashPower", AnimatorControllerParameterType.Float);
        controller.AddParameter("SmashChargeStart", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("SteelIn", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Smash", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState idle = AddState(machine, "Idle", clips["Dragon_Idle"]);
        AnimatorState walk = AddState(machine, "Walk", clips["Dragon_Walk"]);
        AnimatorState jumpStart = AddState(machine, "Jump Start", clips["Dragon_Jump_Start"]);
        AnimatorState jumpAir = AddState(machine, "Jump Air", clips["Dragon_Jump_Air"]);
        AnimatorState land = AddState(machine, "Land", clips["Dragon_Land"]);
        AnimatorState chargeStart = AddState(
            machine, "Smash Charge Start", clips["Dragon_Smash_Charge_Start"]);
        AnimatorState chargeHold = AddState(
            machine, "Smash Charge Hold", clips["Dragon_Smash_Charge_Hold"]);
        AnimatorState smashRelease = AddState(
            machine, "Smash Release", clips["Dragon_Smash_Release"]);
        AnimatorState smashTap = AddState(machine, "Smash Tap", clips["Dragon_Smash_Tap"]);
        AnimatorState push = AddState(machine, "Push", clips["Dragon_Push"]);
        AnimatorState pull = AddState(machine, "Pull", clips["Dragon_Pull"]);
        AnimatorState steelIn = AddState(machine, "Steel In", clips["Dragon_Steel_In"]);
        AnimatorState steelHold = AddState(machine, "Steel Hold", clips["Dragon_Steel_Hold"]);
        AnimatorState steelOut = AddState(machine, "Steel Out", clips["Dragon_Steel_Out"]);
        machine.defaultState = idle;

        AnimatorStateTransition idleToWalk = AddTransition(
            idle, walk, false, 0f, AnimatorConditionMode.Greater, 0.1f, "Speed");
        idleToWalk.AddCondition(AnimatorConditionMode.If, 0f, "Grounded");
        AnimatorStateTransition walkToIdle = AddTransition(
            walk, idle, false, 0f, AnimatorConditionMode.Less, 0.1f, "Speed");
        walkToIdle.AddCondition(AnimatorConditionMode.If, 0f, "Grounded");
        AddTransition(idle, jumpAir, false, 0f, AnimatorConditionMode.IfNot, 0f, "Grounded");
        AddTransition(walk, jumpAir, false, 0f, AnimatorConditionMode.IfNot, 0f, "Grounded");

        AddAnyTransition(machine, jumpStart, AnimatorConditionMode.If, 0f, "JumpStart");
        AddTransition(
            jumpStart, jumpAir, true, 0.85f, AnimatorConditionMode.IfNot, 0f, "Grounded");
        AddTransition(jumpStart, land, false, 0f, AnimatorConditionMode.If, 0f, "Grounded");
        AddTransition(jumpAir, land, false, 0f, AnimatorConditionMode.If, 0f, "Grounded");
        AddTransition(land, idle, true, 0.9f);

        AnimatorStateTransition fullSmash = AddAnyTransition(
            machine, smashRelease, AnimatorConditionMode.If, 0f, "Smash");
        fullSmash.AddCondition(AnimatorConditionMode.Greater, 0.99f, "SmashPower");
        AnimatorStateTransition quickSmash = AddAnyTransition(
            machine, smashTap, AnimatorConditionMode.If, 0f, "Smash");
        quickSmash.AddCondition(AnimatorConditionMode.Less, 0.99f, "SmashPower");
        AddAnyTransition(
            machine, chargeStart, AnimatorConditionMode.If, 0f, "SmashChargeStart");
        AddTransition(
            chargeStart, chargeHold, true, 0.9f,
            AnimatorConditionMode.If, 0f, "IsSmashCharging");
        AddTransition(
            chargeStart, idle, false, 0f,
            AnimatorConditionMode.IfNot, 0f, "IsSmashCharging");
        AddTransition(
            chargeHold, idle, false, 0f,
            AnimatorConditionMode.IfNot, 0f, "IsSmashCharging");
        AddTransition(smashRelease, idle, true, 0.9f);
        AddTransition(smashTap, idle, true, 0.9f);

        AddAnyTransition(machine, pull, AnimatorConditionMode.If, 0f, "IsPulling");
        AnimatorStateTransition toPush = AddAnyTransition(
            machine, push, AnimatorConditionMode.If, 0f, "IsPushing");
        toPush.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsPulling");
        AddTransition(push, idle, false, 0f, AnimatorConditionMode.IfNot, 0f, "IsPushing");
        AddTransition(pull, idle, false, 0f, AnimatorConditionMode.IfNot, 0f, "IsPulling");

        AddAnyTransition(machine, steelIn, AnimatorConditionMode.If, 0f, "SteelIn");
        AddTransition(
            steelIn, steelHold, true, 0.9f,
            AnimatorConditionMode.If, 0f, "IsSteelSkin");
        AddTransition(
            steelIn, steelOut, false, 0f,
            AnimatorConditionMode.IfNot, 0f, "IsSteelSkin");
        AddTransition(
            steelHold, steelOut, false, 0f,
            AnimatorConditionMode.IfNot, 0f, "IsSteelSkin");
        AddTransition(steelOut, idle, true, 0.9f);

        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static void ConfigurePrefab(
        GameObject root,
        IReadOnlyDictionary<string, AnimationClip> clips,
        Avatar avatar,
        AnimatorController controller)
    {
        root.name = "PlayerDragon";
        root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        root.transform.localScale = Vector3.one;

        Transform modelPivot = FindChild(root.transform, "ModelPivot");
        if (modelPivot == null)
            throw new InvalidOperationException("Dragon prefab has no ModelPivot.");

        PlayerKeyState keyState = root.GetComponent<PlayerKeyState>();
        if (keyState == null)
            throw new InvalidOperationException("Dragon prefab has no PlayerKeyState.");

        SerializedObject keyStateData = new SerializedObject(keyState);
        SerializedProperty keyAnchorProperty = keyStateData.FindProperty("keyAnchor");
        Transform keyAnchor = keyAnchorProperty != null
            ? keyAnchorProperty.objectReferenceValue as Transform
            : null;
        if (keyAnchor == null)
        {
            GameObject keyAnchorObject = new GameObject("KeyAnchor");
            keyAnchor = keyAnchorObject.transform;
            keyAnchor.SetParent(modelPivot, false);
        }
        else
        {
            keyAnchor.SetParent(modelPivot, false);
        }

        Animator oldAnimator = modelPivot.GetComponent<Animator>();
        if (oldAnimator != null)
            UnityEngine.Object.DestroyImmediate(oldAnimator, true);

        for (int i = modelPivot.childCount - 1; i >= 0; i--)
        {
            Transform child = modelPivot.GetChild(i);
            if (child != keyAnchor)
                UnityEngine.Object.DestroyImmediate(child.gameObject, true);
        }

        modelPivot.localPosition = Vector3.zero;
        modelPivot.localRotation = Quaternion.identity;
        modelPivot.localScale = Vector3.one;

        GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        GameObject model = PrefabUtility.InstantiatePrefab(modelAsset, modelPivot) as GameObject;
        if (model == null)
            throw new InvalidOperationException("Could not instantiate PlayerDragon FBX.");

        model.name = "PlayerDragon Model";
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        model.transform.localScale = Vector3.one;

        Bounds initialBounds = GetRendererBounds(model);
        Transform head = model.GetComponentsInChildren<Transform>(true)
            .FirstOrDefault(child => string.Equals(
                child.name, "Head", StringComparison.OrdinalIgnoreCase));
        Vector3 headDirection = head != null ? head.position - initialBounds.center : Vector3.zero;
        float yaw = 0f;
        if (Mathf.Abs(headDirection.x) + Mathf.Abs(headDirection.z) > 0.001f)
        {
            if (Mathf.Abs(headDirection.x) >= Mathf.Abs(headDirection.z))
                yaw = headDirection.x >= 0f ? 0f : 180f;
            else
                yaw = headDirection.z >= 0f ? 90f : -90f;
        }
        else if (initialBounds.size.z > initialBounds.size.x)
        {
            yaw = 90f;
        }

        model.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        Bounds orientedBounds = GetRendererBounds(model);
        Vector3 centerInPivot = modelPivot.InverseTransformPoint(orientedBounds.center);
        Vector3 bottomInPivot = modelPivot.InverseTransformPoint(
            new Vector3(orientedBounds.center.x, orientedBounds.min.y, orientedBounds.center.z));
        model.transform.localPosition = new Vector3(
            -centerInPivot.x,
            -bottomInPivot.y,
            -centerInPivot.z);

        Bounds finalBounds = GetRendererBounds(model);
        float radius = Mathf.Max(
            0.08f,
            Mathf.Min(finalBounds.extents.y, finalBounds.extents.z) * 0.82f);
        float length = Mathf.Max(finalBounds.size.x * 0.9f, radius * 2f);

        CapsuleCollider capsule = root.GetComponent<CapsuleCollider>();
        Rigidbody body = root.GetComponent<Rigidbody>();
        if (capsule == null || body == null)
            throw new InvalidOperationException("Dragon prefab needs its root collider and Rigidbody.");

        capsule.direction = 0;
        capsule.radius = radius;
        capsule.height = length;
        capsule.center = root.transform.InverseTransformPoint(finalBounds.center);
        capsule.isTrigger = false;

        body.mass = 1f;
        body.useGravity = true;
        body.isKinematic = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.Continuous;
        body.constraints = RigidbodyConstraints.FreezeRotation |
                           RigidbodyConstraints.FreezePositionZ;

        int playerLayer = LayerMask.NameToLayer("Player");
        int groundLayer = LayerMask.NameToLayer("Ground");
        if (playerLayer < 0 || groundLayer < 0)
            throw new InvalidOperationException("Player or Ground layer is not configured.");

        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            child.gameObject.layer = playerLayer;

        SetLayerMask(root.GetComponent<PlayerController>(), "lapisTanah", groundLayer);
        SetLayerMask(root.GetComponent<DragonPhysicsHandler>(), "lapisTanah", groundLayer);
        SetReference(root.GetComponent<PlayerController>(), "model", modelPivot);

        Animator animator = model.GetComponent<Animator>();
        if (animator == null)
            animator = model.AddComponent<Animator>();
        animator.avatar = avatar;
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.updateMode = AnimatorUpdateMode.Normal;

        SetReference(root.GetComponent<PlayerController>(), "animator", animator);
        SetReference(root.GetComponent<DragonSkillVisuals>(), "animator", animator);
        SetReference(root.GetComponent<DragonJuice>(), "model", modelPivot);

        keyAnchor.localPosition = new Vector3(
            Mathf.Max(finalBounds.extents.x * 0.65f, radius),
            finalBounds.extents.y * 1.65f,
            finalBounds.center.z);
        keyAnchor.localRotation = Quaternion.identity;
        keyAnchor.localScale = Vector3.one;
        keyStateData.Update();
        keyAnchorProperty = keyStateData.FindProperty("keyAnchor");
        keyAnchorProperty.objectReferenceValue = keyAnchor;
        keyStateData.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Bounds GetRendererBounds(GameObject root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
            throw new InvalidOperationException("PlayerDragon FBX has no renderers.");

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);
        return bounds;
    }

    private static Transform FindChild(Transform parent, string childName)
    {
        return parent.GetComponentsInChildren<Transform>(true)
            .FirstOrDefault(child => child.name == childName);
    }

    private static void SetLayerMask(Component component, string propertyName, int layer)
    {
        if (component == null)
            throw new InvalidOperationException($"{propertyName} component is missing.");

        SerializedObject data = new SerializedObject(component);
        SerializedProperty property = data.FindProperty(propertyName);
        if (property == null)
            throw new InvalidOperationException($"Serialized field '{propertyName}' is missing.");

        property.intValue = 1 << layer;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetReference(Component component, string propertyName, UnityEngine.Object value)
    {
        if (component == null)
            throw new InvalidOperationException($"Component for '{propertyName}' is missing.");

        SerializedObject data = new SerializedObject(component);
        SerializedProperty property = data.FindProperty(propertyName);
        if (property == null)
            throw new InvalidOperationException($"Serialized field '{propertyName}' is missing.");

        property.objectReferenceValue = value;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static AnimatorState AddState(
        AnimatorStateMachine machine,
        string stateName,
        AnimationClip clip)
    {
        AnimatorState state = machine.AddState(stateName);
        state.motion = clip;
        state.writeDefaultValues = true;
        return state;
    }

    private static AnimatorStateTransition AddAnyTransition(
        AnimatorStateMachine machine,
        AnimatorState destination,
        AnimatorConditionMode mode,
        float threshold,
        string parameter)
    {
        AnimatorStateTransition transition = machine.AddAnyStateTransition(destination);
        ConfigureTransition(transition);
        transition.AddCondition(mode, threshold, parameter);
        return transition;
    }

    private static AnimatorStateTransition AddTransition(
        AnimatorState source,
        AnimatorState destination,
        bool hasExitTime,
        float exitTime,
        AnimatorConditionMode mode = AnimatorConditionMode.If,
        float threshold = 0f,
        string parameter = null)
    {
        AnimatorStateTransition transition = source.AddTransition(destination);
        ConfigureTransition(transition);
        transition.hasExitTime = hasExitTime;
        transition.exitTime = exitTime;
        if (!string.IsNullOrEmpty(parameter))
            transition.AddCondition(mode, threshold, parameter);
        return transition;
    }

    private static void ConfigureTransition(AnimatorStateTransition transition)
    {
        transition.duration = 0.08f;
        transition.hasFixedDuration = true;
        transition.canTransitionToSelf = false;
        transition.interruptionSource = TransitionInterruptionSource.SourceThenDestination;
        transition.orderedInterruption = true;
    }
}
