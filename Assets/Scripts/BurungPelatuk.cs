using System.Collections;
using Photon.Pun;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// GDD Level 3: "Burung Pelatuk lapar". Terbang di rute waypoint dan menyelam ke target terpilih.
/// Kontak pertama menerima serangan, sedangkan benda padat memblokir jalur.
/// - Dragon dengan Steel Skin aktif kebal, sehingga Limau di belakangnya aman.
/// - PARRY: Steel Skin yang baru diaktifkan tepat sebelum sambaran (jendela parry) membuat burung
///   pingsan beberapa detik dan mengembalikan sebagian stamina.
/// - Selain itu korban mati lewat PlayerController.Mati() (aturan GDD: kedua pemain respawn bersamaan).
///
/// Jaringan: MasterClient memutuskan kapan menyerang (RPC ke semua). Semua client menganimasikan
/// sambaran dari jam jaringan yang sama; tiap client HANYA mengeksekusi akibat untuk pemain lokalnya.
/// Visual placeholder dibuat otomatis (bola + paruh) bila 'model' kosong.
/// </summary>
[RequireComponent(typeof(PhotonView))]
public class BurungPelatuk : MonoBehaviourPunCallbacks, IBisaDistun
{
    private enum ModeTerbang
    {
        TerbangBiasa,
        PatroliWaypoint
    }

    [Header("Jadwal (MasterClient yang memutuskan)")]
    [SerializeField] private float jedaMin = 7f;
    [SerializeField] private float jedaMaks = 11f;
    [Tooltip("Telegraf: jalur merah berkedip sebelum burung menyambar.")]
    [SerializeField] private float waktuPeringatan = 2.4f;
    [SerializeField] private float waktuDash = 1f;

    [Header("Rute terbang")]
    [SerializeField] private ModeTerbang modeTerbang = ModeTerbang.PatroliWaypoint;
    [SerializeField] private Transform[] waypointTerbang;
    [SerializeField, Min(0.1f)] private float kecepatanTerbang = 4f;
    [SerializeField, Min(0f)] private float jedaWaypoint = 0.8f;

    [Header("Serangan menyelam")]
    [FormerlySerializedAs("lebarJalur")]
    [SerializeField, Min(0.1f)] private float jarakDeteksiSerang = 16f;
    [SerializeField] private float radiusSerang = 0.3f;
    [Tooltip("Layer yang diperiksa jalur serang (pemain + penghalang).")]
    [SerializeField] private LayerMask lapisSerang = ~0;

    [Header("Parry")]
    [SerializeField] private float durasiPingsan = 4f;

    [Header("Visual (opsional)")]
    [SerializeField] private Transform model;
    [SerializeField] private string parameterMenyerang = "IsAttacking";

    private Vector3 posisiBertengger;
    private int waypointAktif;
    private float jedaPatroliSampai;
    private Transform bar;
    private Renderer barRenderer;
    private bool sedangMenyerang;
    private bool dibatalkan;
    private bool groundCollision;
    private float pingsanSampai;
    private Coroutine loopMaster;
    private Coroutine alurSerang;
    private Animator animator;
    private int hMenyerang;
    private int layerGround = -1;
    private bool adaParameterMenyerang;
    private readonly RaycastHit[] hits = new RaycastHit[32];

    private void Start()
    {
        posisiBertengger = transform.position;
        if (model == null) model = BuatModelDefault();
        model.position = posisiBertengger;
        CharacterOutline.Terapkan(model.gameObject, new Color(1f, 0.08f, 0.06f, 1f), 1.7f);
        layerGround = LayerMask.NameToLayer("Ground");
        SiapkanAnimator();
        waypointAktif = IndeksWaypointTerdekat(model.position);

        GameObject objekBar = FabrikEfek.BuatPrimitif(PrimitiveType.Cube, "Peringatan Patuk", new Color(1f, 0.2f, 0.15f, 0.45f), null);
        bar = objekBar.transform;
        barRenderer = objekBar.GetComponent<Renderer>();
        objekBar.SetActive(false);

        if (PhotonNetwork.IsMasterClient) loopMaster = StartCoroutine(LoopMaster());
    }

    private void OnDestroy()
    {
        if (bar != null) Destroy(bar.gameObject);
    }

    public override void OnDisable()
    {
        base.OnDisable();
        AturAnimasiMenyerang(false);
    }

    public override void OnMasterClientSwitched(Photon.Realtime.Player masterBaru)
    {
        if (PhotonNetwork.IsMasterClient && loopMaster == null)
            loopMaster = StartCoroutine(LoopMaster());
    }

    // ---------------- Keputusan (MasterClient) ----------------

    private IEnumerator LoopMaster()
    {
        while (true)
        {
            yield return new WaitForSeconds(Random.Range(jedaMin, jedaMaks));
            while (sedangMenyerang || Time.time < pingsanSampai) yield return null;

            if (!PhotonNetwork.IsMasterClient)
            {
                loopMaster = null;
                yield break;
            }

            if (!TryPilihTarget(out Vector3 posisiTarget)) continue;

            photonView.RPC(
                nameof(RPC_Serang),
                RpcTarget.All,
                model.position,
                posisiTarget,
                UtilJaringan.Jam);
            yield return null;
        }
    }

    private bool TryPilihTarget(out Vector3 posisiTarget)
    {
        posisiTarget = Vector3.zero;

        PlayerController[] semua = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
        float jarakTerdekat = jarakDeteksiSerang;
        Vector3 posisiBurung = model != null ? model.position : transform.position;

        foreach (PlayerController p in semua)
        {
            if (p == null) continue;

            Collider colliderPemain = p.GetComponent<Collider>();
            Vector3 posisiPemain = colliderPemain != null
                ? colliderPemain.bounds.center
                : p.transform.position;
            float jarak = Vector3.Distance(posisiBurung, posisiPemain);
            if (jarak >= jarakTerdekat) continue;

            jarakTerdekat = jarak;
            posisiTarget = posisiPemain;
        }

        return jarakTerdekat < jarakDeteksiSerang;
    }

    // ---------------- Animasi (semua client) ----------------

    [PunRPC]
    private void RPC_Serang(
        Vector3 posisiAwal,
        Vector3 posisiTarget,
        double tMulai,
        PhotonMessageInfo info)
    {
        if (info.Sender != null && !info.Sender.IsMasterClient) return;

        if (alurSerang != null) StopCoroutine(alurSerang);
        AturAnimasiMenyerang(false);
        alurSerang = StartCoroutine(AlurSerang(posisiAwal, posisiTarget, tMulai));
    }

    private IEnumerator AlurSerang(Vector3 posisiAwal, Vector3 posisiTarget, double tMulai)
    {
        sedangMenyerang = true;
        dibatalkan = false;
        AturAnimasiMenyerang(true);
        if (GameAudio.Instance != null)
            GameAudio.Instance.PlayBirdWarning();

        double tDash = tMulai + waktuPeringatan;

        model.position = posisiAwal;
        AturArahModel(posisiTarget - posisiAwal);
        TampilkanBar(posisiAwal, posisiTarget, true);

        // Pause patrol during the warning so the marked dive path stays accurate.
        while (UtilJaringan.Jam < tDash && !dibatalkan)
        {
            KedipBar();
            yield return null;
        }

        TampilkanBar(posisiAwal, posisiTarget, false);

        // Stop at the first contact along the dive; solid objects block the attack.
        bool sudahKena = false;
        Vector3 sebelumnya = posisiAwal;
        while (!dibatalkan)
        {
            float p = (float)((UtilJaringan.Jam - tDash) / waktuDash);
            if (p >= 1f) break;

            p = Mathf.Max(0f, p);
            Vector3 posisiBaru = Vector3.Lerp(posisiAwal, posisiTarget, p);
            AturArahModel(posisiBaru - sebelumnya);
            model.position = posisiBaru;

            if (!sudahKena) sudahKena = CekKontak(sebelumnya, posisiBaru);
            sebelumnya = model.position;
            if (sudahKena) break;

            yield return null;
        }

        AturAnimasiMenyerang(false);
        if (dibatalkan) yield return AlurJatuh();
        else yield return AlurKembaliKeWaypoint();

        sedangMenyerang = false;
        alurSerang = null;
    }

    private IEnumerator AlurKembaliKeWaypoint()
    {
        int indexTerdekat = groundCollision
            ? waypointAktif
            : IndeksWaypointTerdekat(model.position);
        Vector3 tujuan = indexTerdekat >= 0
            ? waypointTerbang[indexTerdekat].position
            : posisiBertengger;
        if (indexTerdekat >= 0)
            waypointAktif = indexTerdekat;

        while (Vector3.Distance(model.position, tujuan) > 0.05f)
        {
            Vector3 arah = tujuan - model.position;
            AturArahModel(arah);
            Vector3 posisiBaru = Vector3.MoveTowards(
                model.position,
                tujuan,
                kecepatanTerbang * Time.deltaTime);
            if (!CobaPindahModel(posisiBaru))
                yield break;
            yield return null;
        }

        model.position = tujuan;
        groundCollision = false;
    }

    private IEnumerator AlurJatuh()
    {
        TampilkanBar(Vector3.zero, Vector3.zero, false);

        float t = 0f;
        while (t < 0.9f)
        {
            t += Time.deltaTime;
            model.Rotate(0f, 0f, 720f * Time.deltaTime, Space.World);
            yield return null;
        }

        yield return AlurKembaliKeWaypoint();
    }

    private void Update()
    {
        if (model == null || sedangMenyerang) return;

        bool pingsan = Time.time < pingsanSampai;
        if (pingsan)
        {
            Quaternion target = Quaternion.Euler(0f, 0f, 80f);
            model.rotation = Quaternion.Slerp(model.rotation, target, 8f * Time.deltaTime);
            return;
        }

        if (waypointTerbang != null && waypointTerbang.Length > 0)
        {
            TerbangKeWaypoint();
            return;
        }

        Vector3 tujuan = posisiBertengger + Vector3.up * Mathf.Sin(Time.time * 2f) * 0.12f;
        CobaPindahModel(Vector3.Lerp(model.position, tujuan, 6f * Time.deltaTime));
    }

    private void TerbangKeWaypoint()
    {
        if (Time.time < jedaPatroliSampai) return;

        for (int i = 0; i < waypointTerbang.Length; i++)
        {
            waypointAktif %= waypointTerbang.Length;
            if (waypointTerbang[waypointAktif] != null) break;
            waypointAktif = (waypointAktif + 1) % waypointTerbang.Length;
        }

        Transform waypoint = waypointTerbang[waypointAktif];
        if (waypoint == null) return;

        Vector3 arah = waypoint.position - model.position;
        if (arah.magnitude <= 0.08f)
        {
            model.position = waypoint.position;
            groundCollision = false;
            waypointAktif = (waypointAktif + 1) % waypointTerbang.Length;
            if (modeTerbang == ModeTerbang.PatroliWaypoint)
                jedaPatroliSampai = Time.time + jedaWaypoint;
            return;
        }

        AturArahModel(arah);
        Vector3 posisiBaru = Vector3.MoveTowards(
            model.position,
            waypoint.position,
            kecepatanTerbang * Time.deltaTime);
        CobaPindahModel(posisiBaru);
    }

    private int IndeksWaypointTerdekat(Vector3 posisi)
    {
        if (waypointTerbang == null) return -1;

        int indexTerdekat = -1;
        float jarakTerdekat = float.MaxValue;
        for (int i = 0; i < waypointTerbang.Length; i++)
        {
            Transform waypoint = waypointTerbang[i];
            if (waypoint == null) continue;

            float jarak = (waypoint.position - posisi).sqrMagnitude;
            if (jarak >= jarakTerdekat) continue;

            jarakTerdekat = jarak;
            indexTerdekat = i;
        }

        return indexTerdekat;
    }

    private void AturArahModel(Vector3 arah)
    {
        if (Mathf.Abs(arah.x) < 0.001f) return;
        model.rotation = Quaternion.LookRotation(Vector3.right * Mathf.Sign(arah.x), Vector3.up);
    }

    private void SiapkanAnimator()
    {
        animator = model.GetComponent<Animator>();
        if (animator == null)
            animator = model.GetComponentInChildren<Animator>(true);

        if (animator == null)
        {
            Debug.LogError("Burung Pelatuk model has no Animator; flight and attack clips cannot play.", this);
            return;
        }

        animator.enabled = true;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        hMenyerang = Animator.StringToHash(parameterMenyerang);

        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.nameHash == hMenyerang &&
                parameter.type == AnimatorControllerParameterType.Bool)
            {
                adaParameterMenyerang = true;
                break;
            }
        }

        if (!adaParameterMenyerang)
        {
            Debug.LogError(
                $"Burung Pelatuk Animator must define the bool parameter '{parameterMenyerang}'.",
                animator);
            return;
        }

        AturAnimasiMenyerang(false);
        animator.Update(0f);
    }

    private void AturAnimasiMenyerang(bool aktif)
    {
        if (animator != null && adaParameterMenyerang)
            animator.SetBool(hMenyerang, aktif);
    }

    // ---------------- Dampak (tiap client untuk pemain lokalnya) ----------------

    /// <summary>
    /// Cek kontak burung sepanjang segmen gerak frame ini. Yang PERTAMA disentuh menentukan hasil:
    /// benda dunia = sambaran terhenti, pemain = diproses. true bila sudah ada kontak.
    /// </summary>
    private bool CekKontak(Vector3 dari, Vector3 ke)
    {
        if (Time.time < pingsanSampai) return false;

        Vector3 selisih = ke - dari;
        float panjang = selisih.magnitude;
        if (panjang < 0.0001f) return false;

        int jumlah = Physics.SphereCastNonAlloc(
            dari, radiusSerang, selisih / panjang, hits, panjang, ~0, QueryTriggerInteraction.Ignore);

        float terdekat = float.MaxValue;
        Collider kena = null;
        for (int i = 0; i < jumlah; i++)
        {
            Collider c = hits[i].collider;
            if (c.transform.IsChildOf(transform)) continue;
            if (!AdalahGround(c) &&
                (lapisSerang.value & (1 << c.gameObject.layer)) == 0)
            {
                continue;
            }

            if (hits[i].distance < terdekat)
            {
                terdekat = hits[i].distance;
                kena = c;
            }
        }

        if (kena == null) return false;

        if (AdalahGround(kena))
        {
            TanganiTabrakanGround();
            return true;
        }

        PlayerController korban = kena.GetComponentInParent<PlayerController>();
        if (korban == null)
        {
            DragonDebug.Log($"Burung terhalang oleh '{kena.name}'");
            return true;
        }

        DragonSkillNetwork dragon = korban.GetComponent<DragonSkillNetwork>();
        bool berbaja = dragon != null && dragon.IsAktif(DragonSkillType.SteelSkin);

        if (berbaja)
        {
            // Hanya client Dragon yang menilai blok/parry untuk dirinya sendiri.
            if (korban.photonView.IsMine)
            {
                DragonSteelSkinSkill baja = korban.GetComponent<DragonSteelSkinSkill>();
                if (baja != null && baja.Terima(korban.transform.position) == DragonSteelSkinSkill.HasilBlok.Parry)
                    Distun(durasiPingsan, korban.transform.position);
            }

            return true;
        }

        if (korban.photonView.IsMine)
        {
            DragonDebug.Log($"Burung mengenai '{korban.name}': tim mati");
            korban.Mati();
        }

        return true;
    }

    private bool CobaPindahModel(Vector3 tujuan)
    {
        Vector3 dari = model.position;
        Vector3 delta = tujuan - dari;
        float jarak = delta.magnitude;
        if (jarak < 0.0001f)
        {
            model.position = tujuan;
            return true;
        }

        Vector3 arah = delta / jarak;
        int jumlah = Physics.SphereCastNonAlloc(
            dari,
            radiusSerang,
            arah,
            hits,
            jarak,
            ~0,
            QueryTriggerInteraction.Ignore);

        float jarakTerdekat = float.MaxValue;
        RaycastHit groundHit = default;
        bool menyentuhGround = false;
        for (int i = 0; i < jumlah; i++)
        {
            Collider collider = hits[i].collider;
            if (collider.transform == transform ||
                collider.transform.IsChildOf(transform) ||
                !AdalahGround(collider) ||
                hits[i].distance >= jarakTerdekat)
            {
                continue;
            }

            jarakTerdekat = hits[i].distance;
            groundHit = hits[i];
            menyentuhGround = true;
        }

        if (!menyentuhGround)
        {
            model.position = tujuan;
            return true;
        }

        model.position = dari + arah * Mathf.Max(0f, groundHit.distance - 0.02f);
        TanganiTabrakanGround();
        return false;
    }

    private bool AdalahGround(Collider collider)
    {
        if (layerGround >= 0 && collider.gameObject.layer == layerGround)
            return true;

        for (Transform induk = collider.transform; induk != null; induk = induk.parent)
        {
            if (induk.CompareTag("Ground"))
                return true;
        }

        return false;
    }

    private void TanganiTabrakanGround()
    {
        bool newGroundCollision = !groundCollision;
        groundCollision = true;
        bool sudahPingsan = Time.time < pingsanSampai;
        if ((newGroundCollision || !sudahPingsan) &&
            waypointTerbang != null &&
            waypointTerbang.Length > 0)
        {
            waypointAktif = (waypointAktif + 1) % waypointTerbang.Length;
        }

        if (!sudahPingsan)
        {
            pingsanSampai = Time.time + durasiPingsan;
            if (PhotonNetwork.IsMasterClient)
                Distun(durasiPingsan, model.position);
        }

        if (sedangMenyerang)
            dibatalkan = true;
        AturAnimasiMenyerang(false);
        TampilkanBar(Vector3.zero, Vector3.zero, false);
    }

    // ---------------- IBisaDistun ----------------

    public void Distun(float durasi, Vector3 dariTitik)
    {
        photonView.RPC(nameof(RPC_Pingsan), RpcTarget.All, durasi);
    }

    [PunRPC]
    private void RPC_Pingsan(float durasi)
    {
        pingsanSampai = Time.time + durasi;
        if (sedangMenyerang) dibatalkan = true;
    }

    // ---------------- Visual ----------------

    private void TampilkanBar(Vector3 awal, Vector3 akhir, bool tampil)
    {
        if (bar == null) return;

        bar.gameObject.SetActive(tampil);
        if (!tampil) return;

        barRenderer.enabled = true;
        Vector3 arah = akhir - awal;
        bar.position = (awal + akhir) * 0.5f;
        bar.rotation = arah.sqrMagnitude > 0.0001f
            ? Quaternion.FromToRotation(Vector3.right, arah.normalized)
            : Quaternion.identity;
        bar.localScale = new Vector3(
            Mathf.Max(arah.magnitude, 0.05f),
            radiusSerang * 2f,
            radiusSerang * 2f);
    }

    private void KedipBar()
    {
        if (barRenderer != null)
            barRenderer.enabled = Mathf.PingPong(Time.time * 5f, 1f) > 0.35f;
    }

    private Transform BuatModelDefault()
    {
        GameObject badan = FabrikEfek.BuatPrimitif(PrimitiveType.Sphere, "Burung Pelatuk", new Color(0.9f, 0.75f, 0.2f, 1f), transform);
        badan.transform.localScale = Vector3.one * 1.2f;

        GameObject paruh = FabrikEfek.BuatPrimitif(PrimitiveType.Cube, "Paruh", new Color(1f, 0.45f, 0.15f, 1f), badan.transform);
        paruh.transform.localPosition = new Vector3(0.65f, 0f, 0f);
        paruh.transform.localScale = new Vector3(0.6f, 0.2f, 0.2f);

        return badan.transform;
    }
}