using System.Collections.Generic;
using UnityEngine;
public class LimauSkillVisuals : MonoBehaviour
{
    [SerializeField] private LimauSkillNetwork jaringan;
    [SerializeField] private LimauSilkHandler sutra;
    [SerializeField] private LimauAura aura;

    [Header("Animator (opsional)")]
    [SerializeField] private Animator animator;
    [SerializeField] private string paramInflated = "IsInflated";   // bool
    [SerializeField] private string paramGlowing = "IsGlowing";     // bool
    [SerializeField] private string triggerInflateIn = "InflateIn";
    [SerializeField] private string triggerInflateOut = "InflateOut";
    [SerializeField] private string triggerGlowOn = "GlowOn";
    [SerializeField] private string triggerGlowOff = "GlowOff";
    [SerializeField] private string triggerInflateBounce = "InflateBounce";

    private readonly HashSet<int> paramAda = new();
    private int hInflated, hGlowing;
    private int hInflateIn, hInflateOut, hGlowOn, hGlowOff, hInflateBounce;

    [Header("Sutra (LineRenderer)")]
    [SerializeField] private LineRenderer garis;
    [Tooltip("Kecepatan benang 'meluncur' keluar (unit/detik).")]
    [SerializeField] private float kecepatanTembak = 40f;
    [SerializeField] private ParticleSystem vfxSilk;
    [SerializeField] private GameObject vfxSilkPrefab;
    [SerializeField] private Color warnaSilk = new Color(0.35f, 0.9f, 1f, 1f);
    [SerializeField, Min(0f)] private float jumlahPartikelSilk = 18f;

    [Header("Bioluminesensi")]
    [SerializeField] private Light cahaya;
    [SerializeField] private float intensitasMaks = 3f;
    [SerializeField] private float kecepatanFade = 6f;
    [SerializeField] private ParticleSystem vfxAura;

    private bool sutraAktif;
    private Vector3 titikTujuan;
    private Transform targetIkut;
    private float panjangTampil;
    private float intensitasTarget;
    private GameObject vfxSilkAsset;

    private void Awake()
    {
        if (jaringan == null) jaringan = GetComponent<LimauSkillNetwork>();
        if (sutra == null) sutra = GetComponent<LimauSilkHandler>();
        if (aura == null) aura = GetComponent<LimauAura>();
        if (animator == null) animator = GetComponentInChildren<Animator>();

        hInflated = Animator.StringToHash(paramInflated);
        hGlowing = Animator.StringToHash(paramGlowing);
        hInflateIn = Animator.StringToHash(triggerInflateIn);
        hInflateOut = Animator.StringToHash(triggerInflateOut);
        hGlowOn = Animator.StringToHash(triggerGlowOn);
        hGlowOff = Animator.StringToHash(triggerGlowOff);
        hInflateBounce = Animator.StringToHash(triggerInflateBounce);

        // Cache parameter yang benar-benar ada agar tidak spam warning.
        if (animator != null)
            foreach (AnimatorControllerParameter p in animator.parameters)
                paramAda.Add(p.nameHash);

        if (garis != null)
        {
            garis.useWorldSpace = true;
            garis.positionCount = 2;
            garis.enabled = false;

            // Cadangan agar benang tidak magenta bila material belum diisi.
            if (garis.sharedMaterial == null)
            {
                Shader shader = Shader.Find("Sprites/Default");
                if (shader != null) garis.material = new Material(shader);
            }
        }

        if (vfxSilk == null && vfxSilkPrefab == null)
            vfxSilk = BuatVfxSilk();

        if (vfxSilkPrefab != null)
        {
            vfxSilkAsset = Instantiate(vfxSilkPrefab, transform);
            vfxSilkAsset.name = "VFX Silk Export";
            vfxSilkAsset.SetActive(false);
            foreach (Collider collider in vfxSilkAsset.GetComponentsInChildren<Collider>(true))
                collider.enabled = false;
        }

        if (vfxSilk != null)
        {
            vfxSilk.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            vfxSilk.transform.position = transform.position;
        }

        if (cahaya != null)
        {
            cahaya.intensity = 0f;
            cahaya.enabled = false;
            if (aura != null) cahaya.range = aura.Radius;
        }
    }

    private void OnEnable()
    {
        if (jaringan == null) return;
        jaringan.SkillAktifBerubah += SaatSkillAktif;
        jaringan.SutraTerpasang += SaatSutraTerpasang;
        jaringan.SutraLepas += SaatSutraLepas;
        jaringan.SutraMeleset += SaatSutraMeleset;
        jaringan.InflateBounce += SaatInflateBounce;
    }

    private void OnDisable()
    {
        if (jaringan == null) return;
        jaringan.SkillAktifBerubah -= SaatSkillAktif;
        jaringan.SutraTerpasang -= SaatSutraTerpasang;
        jaringan.SutraLepas -= SaatSutraLepas;
        jaringan.SutraMeleset -= SaatSutraMeleset;
        jaringan.InflateBounce -= SaatInflateBounce;
    }

    private void SaatSkillAktif(LimauSkillType tipe, bool aktif)
    {
        if (tipe == LimauSkillType.Inflate)
        {
            SetBool(hInflated, aktif);
            SetTrigger(aktif ? hInflateIn : hInflateOut);
            if (aktif && GameAudio.Instance != null)
                GameAudio.Instance.PlayLimauInflate();
        }
        if (tipe == LimauSkillType.Bioluminesensi)
        {
            SetBool(hGlowing, aktif);
            SetTrigger(aktif ? hGlowOn : hGlowOff);
            if (aktif && GameAudio.Instance != null)
                GameAudio.Instance.PlayLimauBioluminescence();
        }

        if (tipe != LimauSkillType.Bioluminesensi) return;

        intensitasTarget = aktif ? intensitasMaks : 0f;

        if (vfxAura != null)
        {
            if (aktif) vfxAura.Play();
            else vfxAura.Stop();
        }
    }

    private void SaatSutraTerpasang(Vector3 titik, Transform target)
    {
        sutraAktif = true;

        titikTujuan = titik;
        targetIkut = target;
        panjangTampil = 0f;

        if (GameAudio.Instance != null)
            GameAudio.Instance.PlayLimauSilk();

        if (garis != null) garis.enabled = true;
        AturPartikelSilk(true);
        PutarVfxSilkAsset(titik);
    }

    private void SaatSutraLepas()
    {
        sutraAktif = false;
        targetIkut = null;

        if (garis != null) garis.enabled = false;
        AturPartikelSilk(false);
        HentikanVfxSilkAsset();
    }

    private void SaatSutraMeleset(Vector3 asal)
    {
        if (vfxSilkPrefab == null) return;

        GameObject efek = Instantiate(vfxSilkPrefab, asal, Quaternion.identity);
        ParticleSystem[] partikel = efek.GetComponentsInChildren<ParticleSystem>(true);
        float durasiEfek = 0f;
        foreach (ParticleSystem sistem in partikel)
        {
            sistem.Play(true);
            ParticleSystem.MainModule utama = sistem.main;
            durasiEfek = Mathf.Max(
                durasiEfek,
                utama.duration + utama.startLifetime.constantMax);
        }

        Destroy(efek, durasiEfek > 0f ? durasiEfek : 4f);
    }

    private void SaatInflateBounce()
    {
        SetTrigger(hInflateBounce);
    }

    private void Update()
    {
        if (cahaya == null || Mathf.Approximately(cahaya.intensity, intensitasTarget)) return;

        cahaya.intensity = Mathf.MoveTowards(cahaya.intensity, intensitasTarget, kecepatanFade * Time.deltaTime);
        cahaya.enabled = cahaya.intensity > 0.01f;
    }

    // LateUpdate: ikut posisi Limau/teman terbaru setelah semua pergerakan frame ini.
    private void LateUpdate()
    {
        if (!sutraAktif || garis == null || sutra == null) return;

        Vector3 asal = sutra.AsalSutra;
        Vector3 tujuan = targetIkut != null ? targetIkut.position : titikTujuan;

        Vector3 selisih = tujuan - asal;
        float panjang = selisih.magnitude;
        panjangTampil = Mathf.MoveTowards(panjangTampil, panjang, kecepatanTembak * Time.deltaTime);

        Vector3 ujung = panjang > 0.001f ? asal + selisih / panjang * Mathf.Min(panjangTampil, panjang) : asal;

        garis.SetPosition(0, asal);
        garis.SetPosition(1, ujung);

        if (vfxSilk != null)
            vfxSilk.transform.position = ujung;

        if (vfxSilkAsset != null)
        {
            vfxSilkAsset.transform.position = ujung;
            if (selisih.sqrMagnitude > 0.001f)
                vfxSilkAsset.transform.rotation = Quaternion.LookRotation(Vector3.forward, selisih.normalized);
        }
    }

    private void AturPartikelSilk(bool aktif)
    {
        if (vfxSilk == null) return;

        if (aktif)
        {
            vfxSilk.Play();
            var emission = vfxSilk.emission;
            emission.enabled = true;
        }
        else
        {
            var emission = vfxSilk.emission;
            emission.enabled = false;
            vfxSilk.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    private void PutarVfxSilkAsset(Vector3 titik)
    {
        if (vfxSilkAsset == null) return;

        vfxSilkAsset.transform.position = titik;
        Vector3 arah = titik - (sutra != null ? sutra.AsalSutra : transform.position);
        if (arah.sqrMagnitude > 0.001f)
            vfxSilkAsset.transform.rotation = Quaternion.LookRotation(Vector3.forward, arah.normalized);

        vfxSilkAsset.SetActive(true);
        foreach (ParticleSystem sistem in vfxSilkAsset.GetComponentsInChildren<ParticleSystem>(true))
        {
            sistem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            sistem.Play(true);
        }
    }

    private void HentikanVfxSilkAsset()
    {
        if (vfxSilkAsset == null) return;

        foreach (ParticleSystem sistem in vfxSilkAsset.GetComponentsInChildren<ParticleSystem>(true))
            sistem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        vfxSilkAsset.SetActive(false);
    }

    private ParticleSystem BuatVfxSilk()
    {
        GameObject objek = new GameObject("SilkParticles");
        objek.transform.SetParent(transform, true);

        ParticleSystem partikel = objek.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = partikel.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = 0.35f;
        main.startSpeed = 0.35f;
        main.startSize = 0.08f;
        main.startColor = warnaSilk;
        main.maxParticles = 64;

        ParticleSystem.EmissionModule emission = partikel.emission;
        emission.enabled = false;
        emission.rateOverTime = jumlahPartikelSilk;

        ParticleSystem.ShapeModule shape = partikel.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.08f;

        ParticleSystemRenderer renderer = partikel.GetComponent<ParticleSystemRenderer>();
        Shader shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader != null) renderer.material = new Material(shader);

        return partikel;
    }

    private void SetBool(int hash, bool nilai)
    {
        if (animator != null && paramAda.Contains(hash))
            animator.SetBool(hash, nilai);
    }

    private void SetTrigger(int hash)
    {
        if (animator != null && paramAda.Contains(hash))
            animator.SetTrigger(hash);
    }
}