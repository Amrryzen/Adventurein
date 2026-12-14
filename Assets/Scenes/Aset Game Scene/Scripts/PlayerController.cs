using System.Collections;
using Photon.Pun;
using TMPro;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
public class PlayerController : MonoBehaviourPun, IPunObservable, IPunInstantiateMagicCallback
{
    internal const string DataSkalaPemain = "scale";
    private const string NamaCheckpoint = "pohon cp.002";
    private const float SkalaDuniaNama = 0.1f;
    private const float JarakNamaDariPemain = 0.3f;

    public static bool InputDikunci;
    public static bool PermainanSelesai;

    [Header("Gerak")]
    [SerializeField] private float kecepatan = 6f;
    [SerializeField] private float kecepatanLompat = 9f;
    [SerializeField, Min(0.01f)] private float durasiTolakanLompat = 0.12f;
    [SerializeField] private LayerMask lapisTanah;

    [Header("Respawn")]
    [SerializeField] private float jedaRespawn;

    [Header("Ant Merah")]
    [SerializeField, Min(0f)] private float durasiKebalSemutMerah = 3f;
    [SerializeField, Min(0.01f)] private float jedaKedipSemutMerah = 0.1f;

    [Header("Visual")]
    [SerializeField] private Transform model;
    [SerializeField] private Animator animator;
    [SerializeField] private TextMeshProUGUI teksNama;

    [Header("Parameter Animator")]
    [SerializeField] private string paramSpeed = "Speed";
    [SerializeField] private string paramGrounded = "Grounded";
    [SerializeField] private string triggerJumpStart = "JumpStart";

    private Rigidbody rb;
    private CapsuleCollider col;
    private Renderer[] renderersModel;
    private int hJumpStart;
    private bool adaTriggerJumpStart;
    private float input;
    private bool jumpDitekan;
    private bool sedangTolakanLompat;
    private float waktuTolakanLompat;
    private bool mati;
    private bool kesempatanSemutMerahTerpakai;
    private bool kebalSemutMerah;
    private Coroutine alurKebalSemutMerah;
    private float pengaliKecepatanStage = 1f;
    private float pengaliLompatanStage = 1f;
    private Vector3 titikRespawn;
    private Quaternion rotasiRespawn;
    private bool titikRespawnDiatur;
    private SemutEnemyAI semutDitumpangi;
    private Vector3 posisiSemutSebelumnya;

    private float animSpeed;
    private bool grounded;
    private bool menungguGroundedPalsu;
    private float arahHadap = 1f;

    public bool TahanLompat => photonView.IsMine && Input.GetButton("Jump");
    public bool KontrolFisikaDilepas { get; set; }
    public float DorongLuarX { get; set; }
    public float ArahHadap => arahHadap;
    public bool KunciArahHadap { get; set; }
    public float PengaliKecepatanGerak
    {
        get => pengaliKecepatanGerak;
        set => pengaliKecepatanGerak = Mathf.Max(0f, value);
    }

    private float pengaliKecepatanGerak = 1f;

    public void AturArahHadap(float arah)
    {
        if (photonView.IsMine && Mathf.Abs(arah) > 0.001f)
            arahHadap = Mathf.Sign(arah);
    }

    public void OnPhotonInstantiate(PhotonMessageInfo info)
    {
        object[] data = photonView.InstantiationData;
        if (data == null || data.Length == 0)
            return;

        if (data[0] is string tipeData && tipeData == DataSkalaPemain)
        {
            if (data.Length != 4 ||
                !(data[1] is float skalaPemain) ||
                skalaPemain <= 0f ||
                !(data[2] is float kecepatanStage) ||
                kecepatanStage <= 0f ||
                !(data[3] is float lompatanStage) ||
                lompatanStage <= 0f)
            {
                Debug.LogError("Data skala atau kecepatan Stage 3 tidak valid.", this);
                return;
            }

            TerapkanSkalaStage(skalaPemain, kecepatanStage, lompatanStage);
            return;
        }

        if (data.Length < 2 ||
            !(data[0] is float tinggiTarget) ||
            tinggiTarget <= 0f ||
            !(data[1] is float pengaliKecepatan) ||
            pengaliKecepatan <= 0f ||
            data.Length < 3 ||
            !(data[2] is float radiusTarget) ||
            radiusTarget <= 0f ||
            data.Length < 4 ||
            !(data[3] is float pengaliLompatan) ||
            pengaliLompatan <= 0f)
        {
            Debug.LogError("Data ukuran, kecepatan, lompatan, atau radius collider pemain Photon tidak valid.", this);
            return;
        }

        LimauPhysicsHandler limau = GetComponent<LimauPhysicsHandler>();
        if (limau == null)
        {
            CapsuleCollider kapsul = GetComponent<CapsuleCollider>();
            Vector3 skalaDunia = transform.lossyScale;
            float skalaTinggi = kapsul.direction == 0
                ? Mathf.Abs(skalaDunia.x)
                : kapsul.direction == 1
                    ? Mathf.Abs(skalaDunia.y)
                    : Mathf.Abs(skalaDunia.z);
            float tinggiSaatIni = kapsul.height * skalaTinggi;
            if (tinggiSaatIni <= 0f)
            {
                Debug.LogError("Tinggi collider pemain tidak valid.", this);
                return;
            }

            transform.localScale *= tinggiTarget / tinggiSaatIni;

            skalaDunia = transform.lossyScale;
            float skalaRadius = kapsul.direction == 0
                ? Mathf.Max(Mathf.Abs(skalaDunia.y), Mathf.Abs(skalaDunia.z))
                : kapsul.direction == 1
                    ? Mathf.Max(Mathf.Abs(skalaDunia.x), Mathf.Abs(skalaDunia.z))
                    : Mathf.Max(Mathf.Abs(skalaDunia.x), Mathf.Abs(skalaDunia.y));
            if (skalaRadius <= 0f)
            {
                Debug.LogError("Skala radius collider pemain tidak valid.", this);
                return;
            }

            kapsul.radius = radiusTarget / skalaRadius;
        }

        pengaliKecepatanStage = pengaliKecepatan;
        pengaliLompatanStage = pengaliLompatan;
        SamakanUkuranVisual(tinggiTarget);
    }

    private void TerapkanSkalaStage(
        float skalaPemain,
        float pengaliKecepatan,
        float pengaliLompatan)
    {
        LimauPhysicsHandler limau = GetComponent<LimauPhysicsHandler>();
        if (limau == null)
        {
            transform.localScale *= skalaPemain;
        }
        else
        {
            if (model == null)
            {
                Debug.LogError("Referensi model Limau tidak ditemukan untuk skala Stage 3.", this);
                return;
            }

            model.localPosition *= skalaPemain;
            model.localScale *= skalaPemain;
            limau.AturUkuranDasar(model.localScale, skalaPemain);
        }

        pengaliKecepatanStage = pengaliKecepatan;
        pengaliLompatanStage = pengaliLompatan;
    }

    private void SamakanUkuranVisual(float ukuranTarget)
    {
        LimauPhysicsHandler limau = GetComponent<LimauPhysicsHandler>();
        if (model == null)
        {
            Debug.LogError("Referensi model pemain tidak ditemukan untuk penyesuaian ukuran.", this);
            return;
        }

        if (renderersModel == null || renderersModel.Length == 0)
        {
            Debug.LogError("Renderer model pemain tidak ditemukan untuk penyesuaian ukuran.", this);
            return;
        }

        Bounds bounds = renderersModel[0].bounds;
        for (int i = 1; i < renderersModel.Length; i++)
            bounds.Encapsulate(renderersModel[i].bounds);

        float ukuranSaatIni = limau != null
            ? Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z)
            : bounds.size.y;
        if (ukuranSaatIni <= 0f)
        {
            Debug.LogError("Ukuran visual pemain tidak valid.", this);
            return;
        }

        float pengaliUkuran = ukuranTarget / ukuranSaatIni;
        model.localScale *= pengaliUkuran;

        if (limau != null)
            limau.AturUkuranDasar(model.localScale, pengaliUkuran, true);
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        col = GetComponent<CapsuleCollider>();
        renderersModel = model != null ? model.GetComponentsInChildren<Renderer>(true) : null;
        CharacterOutline.Terapkan(
            model != null ? model.gameObject : gameObject,
            new Color(0.12f, 0.9f, 1f, 1f),
            1f);
        hJumpStart = Animator.StringToHash(triggerJumpStart);
        if (animator != null)
        {
            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                if (parameter.nameHash == hJumpStart &&
                    parameter.type == AnimatorControllerParameterType.Trigger)
                {
                    adaTriggerJumpStart = true;
                    break;
                }
            }
        }

        rb.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionZ;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
    }

    private void Start()
    {
        if (!titikRespawnDiatur)
        {
            titikRespawn = transform.position;
            rotasiRespawn = transform.rotation;
        }

        if (teksNama != null)
        {
            teksNama.text = photonView.Owner != null ? photonView.Owner.NickName : "Dummy";
            if (photonView.IsMine) teksNama.color = Color.green;
        }

        if (photonView.IsMine) CameraIkut.Daftar(transform);
        else rb.isKinematic = true;

    }

    private void OnDestroy()
    {
        CameraIkut.Hapus(transform);
    }

    private void Update()
    {
        if (photonView.IsMine)
        {
            bool boleh = !InputDikunci && !PermainanSelesai && !mati;

            float raw = boleh ? BacaInputHorizontal() : 0f;
            input = Mathf.Abs(raw) > 0.3f ? Mathf.Sign(raw) : 0f;

            if (boleh && Input.GetButtonDown("Jump")) jumpDitekan = true;

            animSpeed = Mathf.Abs(input);
            if (input != 0f && !KunciArahHadap) arahHadap = input;

            if (GameAudio.Instance != null)
                GameAudio.Instance.SetWalking(input != 0f && grounded && !mati && !PermainanSelesai);
        }
    }

    private static float BacaInputHorizontal()
    {
        float raw = Input.GetAxisRaw("Horizontal");

#if ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            bool kiri = keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed;
            bool kanan = keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed;
            if (kiri || kanan)
                raw = (kanan ? 1f : 0f) - (kiri ? 1f : 0f);
        }
#endif

        return raw;
    }

    private void LateUpdate()
    {
        if (photonView.IsMine && input != 0f && !KunciArahHadap)
            arahHadap = input;

        TerapkanVisual();
    }

    private void FixedUpdate()
    {
        if (!photonView.IsMine) return;

        if (mati)
        {
            sedangTolakanLompat = false;
            rb.linearVelocity = Vector3.zero;
            return;
        }

        if (KontrolFisikaDilepas) return;

        grounded = CekTanah() && rb.linearVelocity.y <= 0.1f;

        Vector3 gerakanSemut = Vector3.zero;
        if (semutDitumpangi != null)
        {
            if (!semutDitumpangi.BisaMembawaPemain)
            {
                semutDitumpangi = null;
            }
            else
            {
                Vector3 posisiSemut = semutDitumpangi.transform.position;
                if (grounded)
                    gerakanSemut = posisiSemut - posisiSemutSebelumnya;
                posisiSemutSebelumnya = posisiSemut;
            }
        }

        Vector3 v = rb.linearVelocity;
        if (Mathf.Abs(DorongLuarX) > 0.001f)
        {
            v.x = DorongLuarX;
        }
        else
        {
            v.x = input * kecepatan * PengaliKecepatanGerak * pengaliKecepatanStage;
        }

        if (jumpDitekan && grounded && v.y <= 0.1f)
        {
            v.y = 0f;
            waktuTolakanLompat = 0f;
            sedangTolakanLompat = true;
            MulaiAnimasiLompat();
            if (GameAudio.Instance != null)
                GameAudio.Instance.PlayJump();
        }

        if (sedangTolakanLompat)
            v.y = TerapkanTolakanLompat(v.y);

        if (grounded && Time.fixedDeltaTime > 0f)
        {
            v.x += gerakanSemut.x / Time.fixedDeltaTime;
            v.y += gerakanSemut.y / Time.fixedDeltaTime;
        }

        jumpDitekan = false;

        rb.linearVelocity = v;
    }

    private float TerapkanTolakanLompat(float kecepatanVertikal)
    {
        float durasi = Mathf.Max(0.01f, durasiTolakanLompat);
        float progressAwal = Mathf.Clamp01(waktuTolakanLompat / durasi);
        float progressAkhir = Mathf.Min(1f, progressAwal + Time.fixedDeltaTime / durasi);
        float easeAwal = Mathf.SmoothStep(0f, 1f, progressAwal);
        float easeAkhir = Mathf.SmoothStep(0f, 1f, progressAkhir);

        // Kompensasi gravitasi menjaga kecepatan lepas tetap konsisten selama dorongan bertahap.
        float perubahanKecepatan =
            kecepatanLompat * pengaliLompatanStage +
            Mathf.Max(0f, -Physics.gravity.y) * durasi;
        kecepatanVertikal += perubahanKecepatan * (easeAkhir - easeAwal);

        waktuTolakanLompat = progressAkhir * durasi;
        if (progressAkhir >= 1f)
            sedangTolakanLompat = false;

        return kecepatanVertikal;
    }

    public void Mati()
    {
        if (!photonView.IsMine || mati) return;
        photonView.RPC(nameof(RPC_MintaMatiTim), RpcTarget.MasterClient);
    }

    [PunRPC]
    private void RPC_MintaMatiTim(PhotonMessageInfo info)
    {
        if (!PhotonNetwork.IsMasterClient ||
            info.Sender == null ||
            info.Sender.ActorNumber != photonView.OwnerActorNr)
            return;

        photonView.RPC(nameof(RPC_MatikanSemuaPemain), RpcTarget.All);
    }

    [PunRPC]
    private void RPC_MatikanSemuaPemain(PhotonMessageInfo info)
    {
        if (info.Sender == null ||
            PhotonNetwork.MasterClient == null ||
            info.Sender.ActorNumber != PhotonNetwork.MasterClient.ActorNumber)
            return;

        foreach (PlayerController pemain in FindObjectsByType<PlayerController>(
                     FindObjectsSortMode.None))
        {
            if (pemain.photonView.IsMine)
                pemain.MulaiMati();
        }
    }

    private void MulaiMati()
    {
        if (!photonView.IsMine || mati) return;
        semutDitumpangi = null;

        PlayerKeyState keyState = GetComponent<PlayerKeyState>();
        if (keyState != null)
            keyState.KembalikanKunciSaatMati();

        if (alurKebalSemutMerah != null)
        {
            StopCoroutine(alurKebalSemutMerah);
            alurKebalSemutMerah = null;
            kebalSemutMerah = false;
        }

        StartCoroutine(AlurMati());
    }

    public void AturTitikRespawn(Vector3 posisi, Quaternion rotasi)
    {
        titikRespawn = posisi;
        rotasiRespawn = rotasi;
        titikRespawnDiatur = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        SimpanCheckpointJikaPerlu(other.transform);
        CobaTerimaSeranganSemutMerah(other);
    }

    private void OnCollisionEnter(Collision collision)
    {
        SimpanCheckpointJikaPerlu(collision.collider.transform);
        CobaTerimaSeranganSemutMerah(collision.collider);
    }

    private void OnCollisionStay(Collision collision)
    {
        if (!photonView.IsMine || mati)
            return;

        SemutEnemyAI semut = collision.collider.GetComponentInParent<SemutEnemyAI>();
        if (semut != null &&
            semut.BisaMembawaPemain &&
            rb.linearVelocity.y <= 0.1f &&
            col.bounds.min.y >= collision.collider.bounds.max.y - 0.25f &&
            semutDitumpangi != semut)
        {
            semutDitumpangi = semut;
            posisiSemutSebelumnya = semut.transform.position;
        }

        BreakableObject batu =
            collision.collider.GetComponentInParent<BreakableObject>();
        if (batu == null || !batu.PemainDicegahNaik)
            return;

        Vector3 kecepatan = rb.linearVelocity;
        if (kecepatan.y > 0f)
        {
            kecepatan.y = 0f;
            rb.linearVelocity = kecepatan;
        }

        GeserKeluarDariBatu(collision.collider);
    }

    private void OnCollisionExit(Collision collision)
    {
        SemutEnemyAI semut = collision.collider.GetComponentInParent<SemutEnemyAI>();
        if (semut != null && semutDitumpangi == semut)
            semutDitumpangi = null;
    }

    private void GeserKeluarDariBatu(Collider colliderBatu)
    {
        Bounds boundsPemain = col.bounds;
        Bounds boundsBatu = colliderBatu.bounds;
        float tumpangTindihX =
            Mathf.Min(boundsPemain.max.x, boundsBatu.max.x) -
            Mathf.Max(boundsPemain.min.x, boundsBatu.min.x);
        if (tumpangTindihX <= 0f)
            return;

        float arahKeluar = boundsPemain.center.x < boundsBatu.center.x ? -1f : 1f;
        float posisiTujuanX = boundsBatu.center.x +
                              arahKeluar * (boundsBatu.extents.x + boundsPemain.extents.x + 0.02f);
        float geserX = posisiTujuanX - boundsPemain.center.x;
        if (Mathf.Abs(geserX) <= 0.001f)
            return;

        rb.position += Vector3.right * geserX;
        Vector3 kecepatan = rb.linearVelocity;
        if (kecepatan.x * geserX < 0f)
            kecepatan.x = 0f;
        rb.linearVelocity = kecepatan;
    }

    public void TerimaSeranganSemutMerah()
    {
        if (!photonView.IsMine || mati || kebalSemutMerah)
        {
            return;
        }

        if (kesempatanSemutMerahTerpakai)
        {
            Mati();
            return;
        }

        kesempatanSemutMerahTerpakai = true;
        alurKebalSemutMerah = StartCoroutine(AlurKebalSemutMerah());
    }

    private void CobaTerimaSeranganSemutMerah(Collider collider)
    {
        if (!photonView.IsMine || mati || collider == null)
        {
            return;
        }

        SemutEnemyAI semut = collider.GetComponentInParent<SemutEnemyAI>();
        if (semut != null)
        {
            semut.SerangKarenaKontak(this);
        }
    }

    private IEnumerator AlurKebalSemutMerah()
    {
        kebalSemutMerah = true;
        Renderer[] visual = model != null
            ? model.GetComponentsInChildren<Renderer>(true)
            : GetComponentsInChildren<Renderer>(true);
        bool[] rendererAktif = new bool[visual.Length];
        for (int i = 0; i < visual.Length; i++)
        {
            rendererAktif[i] = visual[i].enabled;
        }

        float waktuSelesai = Time.time + durasiKebalSemutMerah;
        bool tampil = true;
        while (Time.time < waktuSelesai && !mati)
        {
            tampil = !tampil;
            for (int i = 0; i < visual.Length; i++)
            {
                if (visual[i] != null)
                {
                    visual[i].enabled = rendererAktif[i] && tampil;
                }
            }

            yield return new WaitForSeconds(jedaKedipSemutMerah);
        }

        for (int i = 0; i < visual.Length; i++)
        {
            if (visual[i] != null)
            {
                visual[i].enabled = rendererAktif[i];
            }
        }

        kebalSemutMerah = false;
        alurKebalSemutMerah = null;
    }

    private void SimpanCheckpointJikaPerlu(Transform objek)
    {
        if (!photonView.IsMine) return;

        for (Transform saatIni = objek; saatIni != null; saatIni = saatIni.parent)
        {
            if (saatIni.name != NamaCheckpoint) continue;

            photonView.RPC(
                nameof(RPC_SimpanCheckpointUntukSemuaPemain),
                RpcTarget.All,
                transform.position,
                transform.rotation);
            return;
        }
    }

    [PunRPC]
    private void RPC_SimpanCheckpointUntukSemuaPemain(
        Vector3 posisi,
        Quaternion rotasi,
        PhotonMessageInfo info)
    {
        if (info.Sender == null ||
            info.Sender.ActorNumber != photonView.OwnerActorNr)
            return;

        if (GameAudio.Instance != null)
            GameAudio.Instance.PlayCheckpoint();

        foreach (PlayerController pemain in FindObjectsByType<PlayerController>(
                     FindObjectsSortMode.None))
            pemain.AturTitikRespawn(posisi, rotasi);
    }

    public void Pantul(float kekuatan)
    {
        if (!photonView.IsMine || mati) return;
        sedangTolakanLompat = false;
        Vector3 v = rb.linearVelocity;
        v.y = kekuatan;
        rb.linearVelocity = v;
        MulaiAnimasiLompat();
    }

    public void AnimasikanBouncer(string namaBouncer)
    {
        if (!photonView.IsMine) return;

        if (PhotonNetwork.InRoom)
            photonView.RPC(nameof(RPC_AnimasikanBouncer), RpcTarget.All, namaBouncer);
        else
            MainkanAnimasiBouncerLokal(namaBouncer);
    }

    [PunRPC]
    private void RPC_AnimasikanBouncer(string namaBouncer, PhotonMessageInfo info)
    {
        if (info.Sender == null ||
            info.Sender.ActorNumber != photonView.OwnerActorNr)
            return;

        MainkanAnimasiBouncerLokal(namaBouncer);
    }

    private static void MainkanAnimasiBouncerLokal(string namaBouncer)
    {
        GameObject objekBouncer = GameObject.Find(namaBouncer);
        Bouncer bouncer = objekBouncer != null
            ? objekBouncer.GetComponent<Bouncer>()
            : null;

        if (bouncer == null)
        {
            Debug.LogError($"Bouncer '{namaBouncer}' tidak ditemukan untuk animasi pantul.");
            return;
        }

        bouncer.MainkanAnimasiPantul();
    }

    private void MulaiAnimasiLompat()
    {
        grounded = false;
        SetTriggerJumpStart();

        photonView.RPC(nameof(RPC_MulaiAnimasiLompat), RpcTarget.Others);
    }

    [PunRPC]
    private void RPC_MulaiAnimasiLompat(PhotonMessageInfo info)
    {
        if (info.Sender == null || info.Sender.ActorNumber != photonView.OwnerActorNr) return;

        grounded = false;
        menungguGroundedPalsu = true;
        SetTriggerJumpStart();
    }

    private void SetTriggerJumpStart()
    {
        if (adaTriggerJumpStart && animator != null && animator.gameObject.activeInHierarchy)
            animator.SetTrigger(hJumpStart);
    }

    private IEnumerator AlurMati()
    {
        mati = true;
        if (GameAudio.Instance != null)
        {
            GameAudio.Instance.SetWalking(false);
            GameAudio.Instance.PlayDeath();
        }

        rb.useGravity = false;
        rb.linearVelocity = Vector3.zero;
        photonView.RPC(nameof(RPC_TampilkanPemain), RpcTarget.All, false);

        yield return new WaitForSeconds(jedaRespawn);

        rb.position = titikRespawn;
        rb.rotation = rotasiRespawn;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.useGravity = true;
        photonView.RPC(nameof(RPC_TampilkanPemain), RpcTarget.All, true);
        mati = false;
        kesempatanSemutMerahTerpakai = false;
    }

    [PunRPC]
    private void RPC_TampilkanPemain(bool tampil)
    {
        if (model != null) model.gameObject.SetActive(tampil);
        col.enabled = tampil;
    }

    private bool CekTanah()
    {
        float r = Mathf.Min(
            col.bounds.extents.x,
            col.bounds.extents.y,
            col.bounds.extents.z
        ) * 0.9f;
        float jarak = Mathf.Max(0.05f, col.bounds.extents.y - r + 0.05f);

        RaycastHit[] hits = Physics.SphereCastAll(
            col.bounds.center,
            r,
            Vector3.down,
            jarak,
            lapisTanah,
            QueryTriggerInteraction.Ignore
        );

        bool ditemukanTanah = false;
        bool menyentuhBatuBelumPecah = false;
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == col || hit.collider.transform.IsChildOf(transform))
                continue;

            BreakableObject batu = hit.collider.GetComponentInParent<BreakableObject>();
            if (batu != null && batu.PemainDicegahNaik)
            {
                menyentuhBatuBelumPecah = true;
                continue;
            }

            if (hit.normal.y > 0.7f)
                ditemukanTanah = true;
        }

        return ditemukanTanah && !menyentuhBatuBelumPecah;
    }

    private void TerapkanVisual()
    {
        if (model != null)
        {
            Quaternion target = Quaternion.Euler(0f, arahHadap > 0 ? 0f : 180f, 0f);
            model.localRotation = Quaternion.Slerp(model.localRotation, target, 15f * Time.deltaTime);
        }

        if (animator != null && animator.gameObject.activeInHierarchy)
        {
            animator.SetFloat(paramSpeed, animSpeed);
            animator.SetBool(paramGrounded, grounded);
        }

        if (teksNama != null && Camera.main != null)
            teksNama.transform.rotation = Camera.main.transform.rotation;

        AturTampilanNama();
    }

    private void AturTampilanNama()
    {
        if (teksNama == null)
            return;

        Transform parent = teksNama.transform.parent;
        Vector3 skalaParent = parent != null ? parent.lossyScale : Vector3.one;
        teksNama.transform.localScale = new Vector3(
            SkalaDuniaNama / Mathf.Abs(skalaParent.x),
            SkalaDuniaNama / Mathf.Abs(skalaParent.y),
            SkalaDuniaNama / Mathf.Abs(skalaParent.z)
        );

        bool adaBounds = false;
        Bounds bounds = default;
        if (renderersModel != null)
        {
            foreach (Renderer rendererModel in renderersModel)
            {
                if (rendererModel == null || !rendererModel.enabled || !rendererModel.gameObject.activeInHierarchy)
                    continue;

                if (!adaBounds)
                {
                    bounds = rendererModel.bounds;
                    adaBounds = true;
                }
                else
                {
                    bounds.Encapsulate(rendererModel.bounds);
                }
            }
        }

        float posisiY = adaBounds
            ? bounds.max.y + JarakNamaDariPemain
            : col.bounds.max.y + JarakNamaDariPemain;
        teksNama.transform.position = new Vector3(
            transform.position.x,
            posisiY,
            transform.position.z + JarakNamaDariPemain
        );
    }

    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            stream.SendNext(animSpeed);
            stream.SendNext(grounded);
            stream.SendNext(arahHadap);
        }
        else
        {
            animSpeed = (float)stream.ReceiveNext();
            bool groundedDiterima = (bool)stream.ReceiveNext();
            if (menungguGroundedPalsu)
            {
                if (!groundedDiterima) menungguGroundedPalsu = false;
                else groundedDiterima = false;
            }
            grounded = groundedDiterima;
            arahHadap = (float)stream.ReceiveNext();
        }
    }
}