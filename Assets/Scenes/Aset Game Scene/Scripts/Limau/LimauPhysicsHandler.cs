using UnityEngine;

/// <summary>
/// LAYER 2a - PHYSICS (BADAN).
/// Mengatur bentuk fisik Limau saat Inflate: skala model + ukuran CapsuleCollider.
/// Berjalan di SEMUA client (event-driven dari LimauSkillNetwork) karena collider
/// Limau di client Dragon harus ikut membesar agar Dragon bisa memantul di atasnya.
/// Sengaja TIDAK menskalakan root agar tidak bentrok dengan sinkronisasi transform & fisika.
/// Mendukung kapsul vertikal maupun horizontal; skala root tetap diasumsikan 1.
/// </summary>
[RequireComponent(typeof(CapsuleCollider))]
public class LimauPhysicsHandler : MonoBehaviour
{
    [Header("Inflate")]
    [Tooltip("Child visual yang diskalakan (BUKAN root).")]
    [SerializeField] private Transform model;
    [SerializeField] private float faktorMaks = 2f;
    [Tooltip("Satuan faktor per detik.")]
    [SerializeField] private float kecepatanMengembang = 3f;
    [Tooltip("Dianggap 'sudah mengembang' (siap memantulkan) setelah mencapai fraksi ini.")]
    [Range(0.5f, 1f)] [SerializeField] private float ambangSiap = 0.9f;
    [Tooltip("Penghalang yang membatalkan Inflate bila ruang tidak muat. Pemain otomatis diabaikan.")]
    [SerializeField] private LayerMask lapisHalangan = ~0;

    private CapsuleCollider kapsul;
    private LimauSkillNetwork jaringan;
    private readonly Collider[] buffer = new Collider[16];

    private float radiusAsal;
    private float tinggiAsal;
    private Vector3 centerAsal;
    private Vector3 skalaModelAsal = Vector3.one;
    private Vector3 posisiModelAsal;

    private float faktor = 1f;
    private float faktorTarget = 1f;

    /// <summary>PlayerController menonaktifkan collider saat mati -> collider nonaktif = mati.</summary>
    public bool Mati => !kapsul.enabled;

    public bool SudahMengembang =>
        faktorTarget > 1f && faktor >= 1f + (faktorMaks - 1f) * ambangSiap;

    public void AturUkuranDasar(
        Vector3 skalaModel,
        float pengaliUkuranFisika,
        bool pertahankanTitikPijakan = false)
    {
        float radiusSebelum = kapsul.radius;
        float tinggiSebelum = kapsul.height;
        kapsul.radius *= pengaliUkuranFisika;
        kapsul.height *= pengaliUkuranFisika;
        Vector3 center = kapsul.center * pengaliUkuranFisika;
        if (pertahankanTitikPijakan)
        {
            center.y = kapsul.direction == 1
                ? kapsul.center.y + (kapsul.height - tinggiSebelum) * 0.5f
                : kapsul.center.y + kapsul.radius - radiusSebelum;
        }
        kapsul.center = center;
        radiusAsal = kapsul.radius;
        tinggiAsal = kapsul.height;
        centerAsal = kapsul.center;
        skalaModelAsal = skalaModel;
        if (model != null)
        {
            model.localScale = skalaModelAsal * faktor;
            posisiModelAsal = model.localPosition;
        }
    }

    private void Awake()
    {
        kapsul = GetComponent<CapsuleCollider>();
        jaringan = GetComponent<LimauSkillNetwork>();

        radiusAsal = kapsul.radius;
        tinggiAsal = kapsul.height;
        centerAsal = kapsul.center;

        if (model != null)
        {
            skalaModelAsal = model.localScale;
            posisiModelAsal = model.localPosition;
        }
        else Debug.LogWarning("LimauPhysicsHandler: 'model' belum diisi, hanya collider yang membesar.", this);
    }

    private void OnEnable()
    {
        if (jaringan != null) jaringan.SkillAktifBerubah += SaatSkillAktif;
    }

    private void OnDisable()
    {
        if (jaringan != null) jaringan.SkillAktifBerubah -= SaatSkillAktif;
    }

    private void SaatSkillAktif(LimauSkillType tipe, bool aktif)
    {
        if (tipe != LimauSkillType.Inflate) return;
        faktorTarget = aktif ? faktorMaks : 1f;
    }

    private void Update()
    {
        if (!Mathf.Approximately(faktor, faktorTarget))
        {
            faktor = Mathf.MoveTowards(faktor, faktorTarget, kecepatanMengembang * Time.deltaTime);
            TerapkanBentuk();
        }
    }

    private void LateUpdate()
    {
        if (model != null && kapsul.direction == 1)
            kapsul.center = CenterUntukFaktor(faktor);
    }

    private void TerapkanBentuk()
    {
        if (model != null)
        {
            model.localScale = skalaModelAsal * faktor;
            model.localPosition = posisiModelAsal;
            if (kapsul.direction != 1)
                model.localPosition += Vector3.up * radiusAsal * (faktor - 1f);
        }

        float tinggiBaru = tinggiAsal * faktor;
        kapsul.radius = radiusAsal * faktor;
        kapsul.height = tinggiBaru;
        kapsul.center = CenterUntukFaktor(faktor);
    }

    private Vector3 CenterUntukFaktor(float skala)
    {
        if (model != null && kapsul.direction == 1)
        {
            Vector3 offsetPivot = centerAsal - posisiModelAsal;
            return posisiModelAsal + model.localRotation * (offsetPivot * skala);
        }

        Vector3 center = centerAsal;
        center.y += kapsul.direction == 1
            ? (tinggiAsal * skala - tinggiAsal) * 0.5f
            : radiusAsal * (skala - 1f);
        return center;
    }

    /// <summary>
    /// Cek apakah ukuran maksimum muat tanpa menembus dinding/langit-langit.
    /// Dipanggil owner sebelum mengembang.
    /// </summary>
    public bool BisaMengembang()
    {
        float r = radiusAsal * faktorMaks;
        float tinggi = tinggiAsal * faktorMaks;

        Vector3 center = CenterUntukFaktor(faktorMaks);

        float setengah = Mathf.Max(0f, tinggi * 0.5f - r);
        Vector3 sumbu = kapsul.direction == 0
            ? Vector3.right
            : kapsul.direction == 1 ? Vector3.up : Vector3.forward;
        Vector3 p1 = transform.TransformPoint(center + sumbu * setengah);
        Vector3 p2 = transform.TransformPoint(center - sumbu * setengah);
        Vector3 skalaAkar = transform.lossyScale;
        float skala = kapsul.direction == 0
            ? Mathf.Max(skalaAkar.y, skalaAkar.z)
            : kapsul.direction == 1
                ? Mathf.Max(skalaAkar.x, skalaAkar.z)
                : Mathf.Max(skalaAkar.x, skalaAkar.y);

        int jumlah = Physics.OverlapCapsuleNonAlloc(
            p1, p2, r * skala * 0.95f, buffer, lapisHalangan, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < jumlah; i++)
        {
            Collider c = buffer[i];
            if (c.transform.IsChildOf(transform)) continue;
            if (c.GetComponentInParent<PlayerController>() != null) continue; // pemain boleh terdorong

            return false;
        }

        return true;
    }
}
