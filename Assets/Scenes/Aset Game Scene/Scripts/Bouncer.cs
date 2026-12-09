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
        if (meshCollider != null && meshCollider.sharedMesh == null)
        {
            SkinnedMeshRenderer meshRenderer = GetComponent<SkinnedMeshRenderer>();
            if (meshRenderer != null && meshRenderer.sharedMesh != null)
            {
                meshCollider.sharedMesh = meshRenderer.sharedMesh;
            }
            else
            {
                Debug.LogError("Bouncer requires a mesh for its MeshCollider.", this);
            }
        }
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