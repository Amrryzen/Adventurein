using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Visual feedback (animator, partikel, aura). Berjalan di SEMUA client:
/// mendengarkan event DragonSkillNetwork, jadi owner dan remote melihat hal yang sama.
/// Tidak berisi logika gameplay.
/// </summary>
public class DragonSkillVisuals : MonoBehaviour
{
    [SerializeField] private DragonSkillNetwork jaringan;

    [Header("Animator (opsional)")]
    [SerializeField] private Animator animator;
    [SerializeField] private string paramPush = "IsPushing";     // bool
    [SerializeField] private string paramPull = "IsPulling";     // bool
    [SerializeField] private string paramSteel = "IsSteelSkin";  // bool
    [SerializeField] private string paramCharge = "IsSmashCharging"; // bool
    [SerializeField] private string paramSmashPower = "SmashPower";  // float
    [SerializeField] private string triggerChargeStart = "SmashChargeStart";
    [SerializeField] private string triggerSteelIn = "SteelIn";
    [SerializeField] private string triggerPukul = "Smash";      // trigger

    [Header("Efek (opsional)")]
    [SerializeField] private ParticleSystem vfxPukul;
    [SerializeField] private GameObject vfxPukulPrefab;
    [SerializeField] private GameObject auraSteel;
    [SerializeField] private bool buatVfxRinganOtomatis = true;

    private readonly HashSet<int> paramAda = new();
    private int hashPush, hashPull, hashSteel, hashCharge, hashSmashPower;
    private int hashChargeStart, hashSteelIn, hashPukul;
    private ParticleSystem vfxPukulDefault;

    private void Awake()
    {
        if (jaringan == null) jaringan = GetComponent<DragonSkillNetwork>();

        hashPush = Animator.StringToHash(paramPush);
        hashPull = Animator.StringToHash(paramPull);
        hashSteel = Animator.StringToHash(paramSteel);
        hashCharge = Animator.StringToHash(paramCharge);
        hashSmashPower = Animator.StringToHash(paramSmashPower);
        hashChargeStart = Animator.StringToHash(triggerChargeStart);
        hashSteelIn = Animator.StringToHash(triggerSteelIn);
        hashPukul = Animator.StringToHash(triggerPukul);

        // Cache parameter yang benar-benar ada agar tidak spam warning.
        if (animator != null)
            foreach (AnimatorControllerParameter p in animator.parameters)
                paramAda.Add(p.nameHash);

        if (auraSteel != null) auraSteel.SetActive(false);

        if (vfxPukul == null && vfxPukulPrefab == null && buatVfxRinganOtomatis)
            vfxPukulDefault = BuatVfxPukulRingan();
    }

    private void OnEnable()
    {
        if (jaringan == null) return;
        jaringan.SkillAktifBerubah += SaatSkillAktifBerubah;
        jaringan.PukulanDipicu += SaatPukulan;
        jaringan.PukulanBerkekuatan += SaatPukulanBerkekuatan;
        jaringan.ModeTarikBerubah += SaatModeTarikBerubah;
    }

    private void OnDisable()
    {
        if (jaringan == null) return;
        jaringan.SkillAktifBerubah -= SaatSkillAktifBerubah;
        jaringan.PukulanDipicu -= SaatPukulan;
        jaringan.PukulanBerkekuatan -= SaatPukulanBerkekuatan;
        jaringan.ModeTarikBerubah -= SaatModeTarikBerubah;
    }

    private void SaatSkillAktifBerubah(DragonSkillType tipe, bool aktif)
    {
        switch (tipe)
        {
            case DragonSkillType.Push:
                SetBool(hashPush, aktif);
                if (aktif && GameAudio.Instance != null)
                    GameAudio.Instance.PlayDragonPush();
                break;

            case DragonSkillType.Destroy:
                SetBool(hashCharge, aktif);
                if (aktif) SetTrigger(hashChargeStart);
                break;

            case DragonSkillType.SteelSkin:
                SetBool(hashSteel, aktif);
                if (aktif) SetTrigger(hashSteelIn);
                if (aktif && GameAudio.Instance != null)
                    GameAudio.Instance.PlayDragonSteelSkin();
                if (auraSteel != null) auraSteel.SetActive(aktif);
                break;
        }
    }

    private void SaatPukulan(Vector3 titik)
    {
        if (GameAudio.Instance != null)
            GameAudio.Instance.PlayDragonSmash();

        if (vfxPukulPrefab != null)
        {
            GameObject efek = Instantiate(vfxPukulPrefab, titik, Quaternion.identity);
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
            return;
        }

        ParticleSystem vfx = vfxPukul != null ? vfxPukul : vfxPukulDefault;
        if (vfx != null)
        {
            vfx.transform.position = titik;
            vfx.Play();
        }
    }

    private void SaatPukulanBerkekuatan(Vector3 titik, float tenaga)
    {
        if (animator == null) return;

        if (paramAda.Contains(hashSmashPower))
            animator.SetFloat(hashSmashPower, tenaga);

        if (paramAda.Contains(hashPukul))
            animator.SetTrigger(hashPukul);
    }

    private void SaatModeTarikBerubah(bool aktif)
    {
        SetBool(hashPull, aktif);
    }

    private void SetTrigger(int hash)
    {
        if (animator != null && paramAda.Contains(hash))
            animator.SetTrigger(hash);
    }

    private ParticleSystem BuatVfxPukulRingan()
    {
        GameObject efek = new GameObject("VFX Pukul Ringan");
        efek.transform.SetParent(transform);
        efek.transform.localPosition = Vector3.zero;

        ParticleSystem particle = efek.AddComponent<ParticleSystem>();
        particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule utama = particle.main;
        utama.duration = 0.25f;
        utama.loop = false;
        utama.startLifetime = 0.25f;
        utama.startSpeed = 4f;
        utama.startSize = 0.18f;
        utama.startColor = new Color(1f, 0.45f, 0.08f, 1f);
        utama.playOnAwake = false;

        ParticleSystem.EmissionModule emission = particle.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 12) });

        ParticleSystem.ShapeModule bentuk = particle.shape;
        bentuk.shapeType = ParticleSystemShapeType.Sphere;
        bentuk.radius = 0.12f;

        ParticleSystem.SizeOverLifetimeModule mengecil = particle.sizeOverLifetime;
        mengecil.enabled = true;
        mengecil.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

        ParticleSystemRenderer renderer = efek.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;

        return particle;
    }

    private void SetBool(int hash, bool nilai)
    {
        if (animator != null && paramAda.Contains(hash))
            animator.SetBool(hash, nilai);
    }
}
