using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
public sealed class CharacterOutline : MonoBehaviour
{
    private const string MaterialPath = "CharacterOutline";

    [SerializeField] private Color warna = Color.red;
    [SerializeField, Min(0.1f)] private float lebarPiksel = 1.7f;

    private readonly List<Renderer> sumber = new List<Renderer>();
    private readonly List<Renderer> siluet = new List<Renderer>();
    private Material materialOutline;

    public static void Terapkan(GameObject target, Color warna, float lebarPiksel)
    {
        if (target == null) return;

        CharacterOutline outline = target.GetComponent<CharacterOutline>();
        if (outline == null)
            outline = target.AddComponent<CharacterOutline>();

        outline.warna = warna;
        outline.lebarPiksel = Mathf.Max(0.1f, lebarPiksel);
        outline.PerbaruiMaterial();
    }

    private void Awake()
    {
        Material materialDasar = Resources.Load<Material>(MaterialPath);
        if (materialDasar == null)
        {
            Debug.LogError($"Material outline Resources/{MaterialPath} tidak ditemukan.", this);
            enabled = false;
            return;
        }

        materialOutline = new Material(materialDasar)
        {
            hideFlags = HideFlags.HideAndDontSave
        };

        Renderer[] rendererAsal = GetComponentsInChildren<Renderer>(true);
        foreach (Renderer renderer in rendererAsal)
        {
            if (renderer is SkinnedMeshRenderer skinned && skinned.sharedMesh != null)
                BuatSiluetSkinned(skinned);
            else if (renderer is MeshRenderer meshRenderer &&
                     meshRenderer.GetComponent<MeshFilter>()?.sharedMesh != null)
                BuatSiluetMesh(meshRenderer);
        }

        PerbaruiMaterial();
    }

    private void LateUpdate()
    {
        for (int i = 0; i < sumber.Count; i++)
        {
            if (sumber[i] != null && siluet[i] != null)
                siluet[i].enabled = sumber[i].enabled && sumber[i].gameObject.activeInHierarchy;
        }
    }

    private void OnDestroy()
    {
        foreach (Renderer renderer in siluet)
        {
            if (renderer != null)
                Destroy(renderer);
        }

        if (materialOutline != null)
            Destroy(materialOutline);
    }

    private void BuatSiluetMesh(MeshRenderer asli)
    {
        Mesh mesh = asli.GetComponent<MeshFilter>().sharedMesh;
        MeshRenderer outline = asli.gameObject.AddComponent<MeshRenderer>();
        SiapkanRenderer(outline, mesh.subMeshCount);
        sumber.Add(asli);
        siluet.Add(outline);
    }

    private void BuatSiluetSkinned(SkinnedMeshRenderer asli)
    {
        SkinnedMeshRenderer outline = asli.gameObject.AddComponent<SkinnedMeshRenderer>();
        outline.sharedMesh = asli.sharedMesh;
        outline.bones = asli.bones;
        outline.rootBone = asli.rootBone;
        outline.localBounds = asli.localBounds;
        outline.quality = asli.quality;
        outline.updateWhenOffscreen = true;
        SiapkanRenderer(outline, asli.sharedMesh.subMeshCount);
        sumber.Add(asli);
        siluet.Add(outline);
    }

    private void SiapkanRenderer(Renderer renderer, int jumlahSubmesh)
    {
        Material[] material = new Material[Mathf.Max(1, jumlahSubmesh)];
        for (int i = 0; i < material.Length; i++)
            material[i] = materialOutline;

        renderer.sharedMaterials = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
    }

    private void PerbaruiMaterial()
    {
        if (materialOutline == null) return;

        materialOutline.SetColor("_OutlineColor", warna);
        materialOutline.SetFloat("_OutlineWidth", lebarPiksel);
    }
}
