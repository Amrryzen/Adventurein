using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class Bouncer : MonoBehaviour
{
    [SerializeField] private float pantulanDasar = 6f;
    [SerializeField] private float pantulanLompat = 12f;

    private Collider kol;
    private Transform visual;
    private Vector3 skalaAsal;
    private Coroutine animasiPantul;

    private void Awake()
    {
        kol = GetComponent<Collider>();

        Renderer rendererVisual = GetComponentInChildren<Renderer>(true);
        visual = rendererVisual != null ? rendererVisual.transform : transform;
        skalaAsal = visual.localScale;

        Animator animator = GetComponent<Animator>();
        if (animator != null)
            animator.enabled = false;

        Animation animasiLegacy = GetComponent<Animation>();
        if (animasiLegacy != null)
            animasiLegacy.enabled = false;

        MeshCollider meshCollider = kol as MeshCollider;
        if (meshCollider != null)
        {
            Mesh mesh = meshCollider.sharedMesh;
            if (mesh == null)
            {
                SkinnedMeshRenderer skinnedRenderer =
                    GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (skinnedRenderer != null)
                    mesh = skinnedRenderer.sharedMesh;

                if (mesh == null)
                {
                    MeshFilter meshFilter = GetComponentInChildren<MeshFilter>(true);
                    if (meshFilter != null)
                        mesh = meshFilter.sharedMesh;
                }
            }

            if (MeshHasCollisionGeometry(mesh))
            {
                meshCollider.sharedMesh = mesh;
            }
            else
            {
                meshCollider.enabled = false;
                kol = CreateFallbackCollider();
                Debug.LogWarning(
                    "Bouncer mesh is missing or has no usable triangles; using a box collider.",
                    this);
            }
        }
    }

    private static bool MeshHasCollisionGeometry(Mesh mesh)
    {
        if (mesh == null || !mesh.isReadable || mesh.vertexCount < 3)
            return false;

        Vector3[] vertices = mesh.vertices;
        for (int subMesh = 0; subMesh < mesh.subMeshCount; subMesh++)
        {
            int[] indices = mesh.GetIndices(subMesh);
            for (int i = 0; i + 2 < indices.Length; i += 3)
            {
                Vector3 edgeA = vertices[indices[i + 1]] - vertices[indices[i]];
                Vector3 edgeB = vertices[indices[i + 2]] - vertices[indices[i]];
                if (Vector3.Cross(edgeA, edgeB).sqrMagnitude > 0.00000001f)
                    return true;
            }
        }

        return false;
    }

    private BoxCollider CreateFallbackCollider()
    {
        BoxCollider boxCollider = GetComponent<BoxCollider>();
        if (boxCollider == null)
            boxCollider = gameObject.AddComponent<BoxCollider>();

        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
        {
            boxCollider.center = Vector3.zero;
            boxCollider.size = Vector3.one;
            boxCollider.enabled = true;
            return boxCollider;
        }

        Bounds worldBounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            worldBounds.Encapsulate(renderers[i].bounds);

        Vector3 firstCorner = transform.InverseTransformPoint(worldBounds.min);
        Bounds localBounds = new Bounds(firstCorner, Vector3.zero);
        for (int corner = 0; corner < 8; corner++)
        {
            Vector3 worldCorner = new Vector3(
                (corner & 1) == 0 ? worldBounds.min.x : worldBounds.max.x,
                (corner & 2) == 0 ? worldBounds.min.y : worldBounds.max.y,
                (corner & 4) == 0 ? worldBounds.min.z : worldBounds.max.z);
            localBounds.Encapsulate(transform.InverseTransformPoint(worldCorner));
        }

        boxCollider.center = localBounds.center;
        boxCollider.size = new Vector3(
            Mathf.Max(localBounds.size.x, 0.1f),
            Mathf.Max(localBounds.size.y, 0.1f),
            Mathf.Max(localBounds.size.z, 0.1f));
        boxCollider.enabled = true;
        return boxCollider;
    }

    public void MainkanAnimasiPantul()
    {
        if (animasiPantul != null)
        {
            StopCoroutine(animasiPantul);
            visual.localScale = skalaAsal;
        }

        animasiPantul = StartCoroutine(AlurAnimasiPantul());
    }

    private IEnumerator AlurAnimasiPantul()
    {
        Vector3 skalaRegang = Vector3.Scale(skalaAsal, new Vector3(0.85f, 1.3f, 0.85f));
        yield return GerakkanSkala(skalaAsal, skalaRegang, 0.1f);
        yield return GerakkanSkala(skalaRegang, skalaAsal, 0.18f);
        visual.localScale = skalaAsal;
        animasiPantul = null;
    }

    private IEnumerator GerakkanSkala(Vector3 awal, Vector3 akhir, float durasi)
    {
        float waktu = 0f;
        while (waktu < durasi)
        {
            waktu += Time.deltaTime;
            visual.localScale = Vector3.Lerp(awal, akhir, Mathf.Clamp01(waktu / durasi));
            yield return null;
        }

        visual.localScale = akhir;
    }

    private void OnCollisionEnter(Collision c)
    {
        PlayerController p = c.collider.GetComponentInParent<PlayerController>();
        if (p == null || !p.photonView.IsMine) return;
        if (c.collider.bounds.min.y < kol.bounds.max.y - 0.2f) return;

        p.AnimasikanBouncer(gameObject.name);

        if (GameAudio.Instance != null)
            GameAudio.Instance.PlayBouncer();

        p.Pantul(p.TahanLompat ? pantulanLompat : pantulanDasar);
    }
}