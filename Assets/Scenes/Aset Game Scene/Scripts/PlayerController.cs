using System.Collections;
using Photon.Pun;
using TMPro;
using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
public class PlayerController : MonoBehaviourPun, IPunObservable
{
    private const string NamaCheckpoint = "pohon cp.002";

    public static bool InputDikunci;
    public static bool PermainanSelesai;

    [Header("Gerak")]
    [SerializeField] private float kecepatan = 6f;
    [SerializeField] private float kecepatanLompat = 9f;
    [SerializeField, Min(0.01f)] private float durasiTolakanLompat = 0.12f;
    [SerializeField] private LayerMask lapisTanah;

    [Header("Respawn")]
    [SerializeField] private float jedaRespawn;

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
    private int hJumpStart;
    private bool adaTriggerJumpStart;
    private float input;
    private bool jumpDitekan;
    private bool sedangTolakanLompat;
    private float waktuTolakanLompat;
    private bool mati;
    private Vector3 titikRespawn;
    private Quaternion rotasiRespawn;
    private bool titikRespawnDiatur;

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

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        col = GetComponent<CapsuleCollider>();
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

            float raw = boleh ? Input.GetAxisRaw("Horizontal") : 0f;
            input = Mathf.Abs(raw) > 0.3f ? Mathf.Sign(raw) : 0f;

            if (boleh && Input.GetButtonDown("Jump")) jumpDitekan = true;

            animSpeed = Mathf.Abs(input);
            if (input != 0f && !KunciArahHadap) arahHadap = input;

            if (GameAudio.Instance != null)
                GameAudio.Instance.SetWalking(input != 0f && grounded && !mati && !PermainanSelesai);
        }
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

        Vector3 v = rb.linearVelocity;
        v.x = Mathf.Abs(DorongLuarX) > 0.001f
            ? DorongLuarX
            : input * kecepatan * PengaliKecepatanGerak;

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
        float perubahanKecepatan = kecepatanLompat + Mathf.Max(0f, -Physics.gravity.y) * durasi;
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
    }

    private void OnCollisionEnter(Collision collision)
    {
        SimpanCheckpointJikaPerlu(collision.collider.transform);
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

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == col || hit.collider.transform.IsChildOf(transform))
                continue;

            if (hit.normal.y > 0.7f)
                return true;
        }

        return false;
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