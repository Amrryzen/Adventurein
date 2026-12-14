using UnityEngine;

/// <summary>
/// LAYER 2b - PHYSICS (PILIHAN TARGET & TARIKAN SUTRA).
/// Pemilihan GrapplePoint dan tarikan Limau menuju titik hanya dijalankan oleh owner.
/// </summary>
[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider), typeof(PlayerController))]
public class LimauSilkHandler : MonoBehaviour
{
    public struct HasilBidik
    {
        public Vector3 titik;       // titik tambat di dunia
        public TargetSutra teman;   // null untuk target GrapplePoint
        public TargetSutra jangkar; // dipertahankan untuk konsumen hasil bidik yang sudah ada
    }

    [Header("Target GrapplePoint")]
    [SerializeField] private string tagTitikGantung = "GrapplePoint";
    [SerializeField] private Transform asalSutra;
    [Tooltip("Posisi lokal asal sutra (kira-kira tangan/dada).")]
    [SerializeField] private Vector3 offsetTangan = new Vector3(0f, 0.5f, 0f);

    private Rigidbody rb;
    private PlayerController pemain;
    private bool sedangDitarikKeTitik;
    private Vector3 tujuanTarikan;

    public Vector3 AsalSutra => asalSutra != null
        ? asalSutra.position
        : transform.TransformPoint(offsetTangan);
    public bool SedangDitarikKeTitik => sedangDitarikKeTitik;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        pemain = GetComponent<PlayerController>();
        if (asalSutra == null)
        {
            foreach (Transform child in GetComponentsInChildren<Transform>(true))
            {
                if (child.name == "Silk_Origin")
                {
                    asalSutra = child;
                    break;
                }
            }
        }
    }

    /// <summary>Pilih GrapplePoint aktif terdekat tanpa batas jarak atau line-of-sight.</summary>
    public bool TryPilihTitik(out HasilBidik hasil)
    {
        hasil = default;

        Vector3 asal = AsalSutra;
        Transform[] titikGrapple = FindObjectsByType<Transform>(FindObjectsSortMode.None);
        float jarakTerdekat = float.MaxValue;
        Vector3 titikTerdekat = default;

        foreach (Transform titik in titikGrapple)
        {
            if (titik.IsChildOf(transform) || !titik.CompareTag(tagTitikGantung))
                continue;

            Vector3 posisiTitik = titik.position;
            posisiTitik.z = transform.position.z;
            float jarak = (posisiTitik - asal).sqrMagnitude;
            if (jarak >= jarakTerdekat) continue;

            jarakTerdekat = jarak;
            titikTerdekat = posisiTitik;
        }

        if (jarakTerdekat == float.MaxValue) return false;

        hasil.titik = titikTerdekat;
        return true;
    }

    public void MulaiTarikanKeTitik(Vector3 titik)
    {
        SetKontrolFisika(true);

        titik.z = rb.position.z;
        tujuanTarikan = titik;
        sedangDitarikKeTitik = true;
        rb.WakeUp();
    }

    public bool UpdateTarikanKeTitik(float kecepatan, float jarakBerhenti)
    {
        if (!sedangDitarikKeTitik) return false;

        Vector3 arah = tujuanTarikan - rb.position;
        arah.z = 0f;

        if (arah.magnitude <= jarakBerhenti)
        {
            rb.linearVelocity = Vector3.zero;
            return true;
        }

        rb.linearVelocity = arah.normalized * kecepatan;
        return false;
    }

    public void HentikanTarikanKeTitik()
    {
        if (!sedangDitarikKeTitik) return;

        sedangDitarikKeTitik = false;
        SetKontrolFisika(false);
    }

    /// <summary>true = PlayerController berhenti menimpa velocity (butuh patch KontrolFisikaDilepas).</summary>
    public void SetKontrolFisika(bool dilepas)
    {
        pemain.KontrolFisikaDilepas = dilepas;
    }
}