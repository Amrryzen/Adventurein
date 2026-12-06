using UnityEngine;

/// <summary>
/// LAYER 2b - PHYSICS (BIDIK & TARIKAN SUTRA).
/// Raycast bidik dan tarikan Limau menuju titik hanya dijalankan oleh owner.
/// </summary>
[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider), typeof(PlayerController))]
public class LimauSilkHandler : MonoBehaviour
{
    public struct HasilBidik
    {
        public Vector3 titik;       // titik tambat di dunia
        public TargetSutra teman;   // null = titik gantung statis, non-null = teman yang ditarik
        public TargetSutra jangkar; // non-null = Dragon Steel Skin yang jadi titik tarikan statis
    }

    [Header("Bidik")]
    [SerializeField] private string tagTitikGantung = "GrapplePoint";
    [Tooltip("Radius/jarak maksimum penggunaan Silk dari Limau ke target.")]
    [Min(0.1f)]
    [SerializeField] private float jangkauanMaks = 5.5f;
    [SerializeField] private float radiusBidik = 0.25f;
    [SerializeField] private LayerMask lapisBidik = ~0;
    [SerializeField] private Transform asalSutra;
    [Tooltip("Posisi lokal asal sutra (kira-kira tangan/dada).")]
    [SerializeField] private Vector3 offsetTangan = new Vector3(0f, 0.5f, 0f);

    private Rigidbody rb;
    private PlayerController pemain;
    private bool sedangDitarikKeTitik;
    private Vector3 tujuanTarikan;
    private readonly RaycastHit[] hits = new RaycastHit[16];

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

    /// <summary>Cari titik gantung atau teman di arah bidik. Geometri lain di depannya memblokir sutra.</summary>
    public bool TryBidik(Vector2 arah, out HasilBidik hasil)
    {
        hasil = default;

        Vector3 asal = AsalSutra;
        Vector3 dir = new Vector3(arah.x, arah.y, 0f);
        if (dir.sqrMagnitude < 0.0001f) return false;
        dir.Normalize();

        int jumlah = Physics.SphereCastNonAlloc(
            asal, radiusBidik, dir, hits, jangkauanMaks, lapisBidik, QueryTriggerInteraction.Collide);

        float terdekat = float.MaxValue;
        int terbaik = -1;

        for (int i = 0; i < jumlah; i++)
        {
            Collider c = hits[i].collider;
            if (c.transform.IsChildOf(transform)) continue;

            bool sasaran = PunyaTitikGantung(c) || c.GetComponentInParent<TargetSutra>() != null;
            if (c.isTrigger && !sasaran) continue; // trigger biasa tidak memblokir sutra

            if (hits[i].distance < terdekat)
            {
                terdekat = hits[i].distance;
                terbaik = i;
            }
        }

        if (terbaik < 0) return false;

        Collider kena = hits[terbaik].collider;

        TargetSutra teman = kena.GetComponentInParent<TargetSutra>();
        if (teman != null)
        {
            hasil.titik = teman.TitikTambat.position;

            if (teman.SedangKokoh)
            {
                // Teman sedang Steel Skin (tak bisa ditarik) -> jadikan jangkar untuk berayun.
                hasil.jangkar = teman;
                hasil.titik.z = transform.position.z;
            }
            else
            {
                hasil.teman = teman;
            }

            return true;
        }

        if (!PunyaTitikGantung(kena)) return false; // terhalang geometri biasa

        Vector3 titik = hits[terbaik].distance > 0f ? hits[terbaik].point : kena.bounds.ClosestPoint(asal);
        titik.z = transform.position.z; // side-scroller: jaga di bidang yang sama
        hasil.titik = titik;
        return true;
    }

    private bool PunyaTitikGantung(Collider c)
    {
        if (c.CompareTag(tagTitikGantung)) return true;
        return c.attachedRigidbody != null && c.attachedRigidbody.CompareTag(tagTitikGantung);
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