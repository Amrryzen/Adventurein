using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
public sealed class CloudSpawner : MonoBehaviour
{
    [SerializeField] private Camera targetCamera;
    [SerializeField] private Transform sourceRoot;
    [SerializeField, Min(1)] private int cloudCount = 8;
    [SerializeField, Min(1f)] private float forwardDistance = 140f;
    [SerializeField, Min(1f)] private float horizontalRange = 100f;
    [SerializeField] private Vector2 altitudeRange = new Vector2(1f, 8f);
    [SerializeField] private float windSpeed = 1.5f;
    [SerializeField] private Color cloudColor = new Color(1f, 0.84f, 0.8f);

    private readonly List<MovingCloud> clouds = new List<MovingCloud>();

    private sealed class MovingCloud
    {
        public Transform transform;
        public float horizontalOffset;
        public float altitude;
    }

    private void Start()
    {
        if (targetCamera == null)
            targetCamera = Camera.main;
        if (sourceRoot == null)
        {
            GameObject environment = GameObject.Find("Stage1_Env");
            if (environment != null)
                sourceRoot = environment.transform;
        }

        if (targetCamera == null)
        {
            Debug.LogError("CloudSpawner needs a target camera or a MainCamera-tagged camera.", this);
            enabled = false;
            return;
        }

        if (sourceRoot == null)
        {
            Debug.LogError("CloudSpawner could not find the Stage1_Env cloud models.", this);
            enabled = false;
            return;
        }

        List<Transform> sources = new List<Transform>();
        foreach (Transform child in sourceRoot.GetComponentsInChildren<Transform>(true))
        {
            if (child.name.StartsWith("AW_Awan_"))
                sources.Add(child);
        }

        if (sources.Count == 0)
        {
            Debug.LogError("CloudSpawner found no AW_Awan_ cloud models to spawn.", this);
            enabled = false;
            return;
        }

        for (int i = 0; i < cloudCount; i++)
            clouds.Add(CreateCloud(i, sources[Random.Range(0, sources.Count)]));
    }

    private void Update()
    {
        if (targetCamera == null)
            return;

        Transform cameraTransform = targetCamera.transform;
        Vector3 right = Vector3.ProjectOnPlane(cameraTransform.right, Vector3.up).normalized;
        Vector3 forward = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized;
        float range = Mathf.Max(1f, horizontalRange);

        foreach (MovingCloud cloud in clouds)
        {
            cloud.horizontalOffset = Mathf.Repeat(
                cloud.horizontalOffset + windSpeed * Time.deltaTime + range * 0.5f,
                range) - range * 0.5f;

            cloud.transform.position =
                cameraTransform.position +
                forward * forwardDistance +
                Vector3.up * cloud.altitude +
                right * cloud.horizontalOffset;
        }
    }

    private MovingCloud CreateCloud(int index, Transform source)
    {
        float minAltitude = Mathf.Min(altitudeRange.x, altitudeRange.y);
        float maxAltitude = Mathf.Max(altitudeRange.x, altitudeRange.y);
        float range = Mathf.Max(1f, horizontalRange);

        GameObject instance = Instantiate(source.gameObject, transform);
        instance.name = $"MovingCloud_{index + 1:00}";
        instance.transform.localScale = source.lossyScale;
        instance.transform.rotation = source.rotation;

        foreach (Collider cloudCollider in instance.GetComponentsInChildren<Collider>(true))
            cloudCollider.enabled = false;

        foreach (Renderer cloudRenderer in instance.GetComponentsInChildren<Renderer>(true))
        {
            cloudRenderer.shadowCastingMode = ShadowCastingMode.On;
            cloudRenderer.receiveShadows = true;

            MaterialPropertyBlock properties = new MaterialPropertyBlock();
            cloudRenderer.GetPropertyBlock(properties);
            properties.SetColor("_BaseColor", cloudColor);
            properties.SetColor("_Color", cloudColor);
            cloudRenderer.SetPropertyBlock(properties);
        }

        return new MovingCloud
        {
            transform = instance.transform,
            horizontalOffset = Random.Range(-range * 0.5f, range * 0.5f),
            altitude = Random.Range(minAltitude, maxAltitude)
        };
    }
}
