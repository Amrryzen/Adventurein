using System;
using Photon.Pun;
using UnityEngine;

[RequireComponent(typeof(PhotonView), typeof(BoxCollider))]
public abstract class EnemyAIBase : MonoBehaviourPunCallbacks, IPunObservable, IBisaDistun
{
    protected const int AnimasiIdle = 0;
    protected const int AnimasiWalk = 1;
    protected const int AnimasiCrawl = 2;

    [SerializeField] protected Animator animator;
    [SerializeField] private float jarakDeteksi = 7f;
    [SerializeField] private float jarakLepasTarget = 10f;
    [SerializeField] protected float kecepatanKejar = 2.5f;
    [SerializeField] private float jarakSerang = 1.1f;
    [SerializeField] private float cooldownSerang = 1.5f;
    [SerializeField] private float waktuLupaTarget = 1.5f;
    [SerializeField] private float tinggiMata = 0.6f;
    [SerializeField] private LayerMask layerPenglihatan = ~0;

    private Rigidbody rb;
    private Vector3 posisiTargetFisika;
    private float kecepatanFisika;
    private PlayerController targetPlayer;
    private Vector3 posisiTerakhirTerlihat;
    private float waktuTerakhirTerlihat;
    private float serangBerikutnya;
    private float stunBerakhir;
    private bool sedangDistun;
    private int gerakan = AnimasiIdle;
    private Vector3 posisiJaringan;
    private int gerakanJaringan;
    private Quaternion rotasiJaringan = Quaternion.identity;
    private bool stunJaringan;
    private bool menerimaJaringan;
    private Quaternion rotasiAwalLokal;

    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody>();
        posisiTargetFisika = transform.position;
        rotasiAwalLokal = transform.localRotation;
        CharacterOutline.Terapkan(gameObject, WarnaOutline, LebarOutline);
        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>(true);
        }
    }

    protected virtual Color WarnaOutline => new Color(1f, 0.08f, 0.06f, 1f);
    protected virtual float LebarOutline => 1.7f;

    protected virtual void FixedUpdate()
    {
        if (SudahDikalahkan || rb == null || !rb.isKinematic || kecepatanFisika <= 0f)
        {
            return;
        }

        Vector3 tujuan = new Vector3(posisiTargetFisika.x, posisiTargetFisika.y, rb.position.z);
        rb.MovePosition(Vector3.MoveTowards(
            rb.position,
            tujuan,
            kecepatanFisika * Time.fixedDeltaTime));
    }

    protected virtual void Start()
    {
        PosisiAwal = transform.position;
        posisiJaringan = transform.position;
        OnAIStarted();
    }

    protected virtual void Update()
    {
        if (SudahDikalahkan)
        {
            kecepatanFisika = 0f;
            return;
        }

        if (!PunyaOtoritas)
        {
            kecepatanFisika = 0f;
            PerbaruiTampilanJaringan();
            return;
        }

        kecepatanFisika = 0f;
        if (sedangDistun)
        {
            if (Time.time < stunBerakhir)
            {
                AturGerakan(AnimasiIdle);
                return;
            }

            sedangDistun = false;
            SaatStunSelesai();
        }

        if (!MencariPlayer)
        {
            targetPlayer = null;
            Patroli();
            return;
        }

        PlayerController terlihat = CariPlayerTerlihat();
        bool targetTerlihat = terlihat != null;
        if (targetTerlihat)
        {
            targetPlayer = terlihat;
            posisiTerakhirTerlihat = PosisiPlayer(targetPlayer);
            waktuTerakhirTerlihat = Time.time;
        }

        if (targetPlayer != null &&
            (!targetPlayer.gameObject.activeInHierarchy ||
             Vector3.Distance(transform.position, posisiTerakhirTerlihat) > jarakLepasTarget ||
             (!targetTerlihat && Time.time - waktuTerakhirTerlihat > waktuLupaTarget)))
        {
            targetPlayer = null;
        }

        if (targetPlayer == null)
        {
            Patroli();
            return;
        }

        Vector3 tujuan = targetTerlihat ? PosisiPlayer(targetPlayer) : posisiTerakhirTerlihat;
        float jarak = Vector2.Distance(
            new Vector2(transform.position.x, transform.position.y),
            new Vector2(tujuan.x, tujuan.y));

        if (targetTerlihat && jarak <= jarakSerang)
        {
            AturGerakan(AnimasiIdle);
            if (Time.time >= serangBerikutnya)
            {
                serangBerikutnya = Time.time + cooldownSerang;
                KirimSerangan(targetPlayer);
            }
            return;
        }

        Kejar(tujuan);
    }

    protected bool PunyaOtoritas
    {
        get { return !PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient; }
    }

    protected float KecepatanKejar
    {
        get { return kecepatanKejar; }
    }

    protected virtual void OnAIStarted()
    {
    }

    protected virtual bool MencariPlayer
    {
        get { return true; }
    }

    protected virtual bool BisaDistun
    {
        get { return true; }
    }

    protected virtual bool SudahDikalahkan
    {
        get { return false; }
    }

    protected abstract void Patroli();

    protected abstract void Kejar(Vector3 tujuan);

    protected abstract int PilihAnimasiGerak(Vector3 arah);

    protected virtual bool KetinggianTargetValid(Vector3 posisiTarget)
    {
        return true;
    }

    protected virtual void SaatSerang()
    {
    }

    protected virtual void TerapkanSerangan(PlayerController player)
    {
        player.Mati();
    }

    protected virtual void SaatDistun()
    {
    }

    protected virtual void SaatStunSelesai()
    {
    }

    protected void MintaSeranganKontak(PlayerController player)
    {
        if (player == null || SudahDikalahkan || sedangDistun || Time.time < serangBerikutnya)
        {
            return;
        }

        PhotonView playerView = player.GetComponent<PhotonView>();
        if (playerView == null)
        {
            Debug.LogError("Player target tidak memiliki PhotonView.", player);
            return;
        }

        serangBerikutnya = Time.time + cooldownSerang;
        if (!PhotonNetwork.InRoom)
        {
            JalankanSerangan(playerView.OwnerActorNr, player);
        }
        else if (PhotonNetwork.IsMasterClient)
        {
            KirimSerangan(player);
        }
        else
        {
            photonView.RPC(
                nameof(RPC_MintaSeranganKontak),
                RpcTarget.MasterClient,
                playerView.ViewID);
        }
    }

    protected void BergerakMenuju(Vector3 tujuan, float kecepatan)
    {
        Vector3 arah = tujuan - transform.position;
        arah.z = 0f;
        if (arah.sqrMagnitude <= 0.0001f)
        {
            AturGerakan(AnimasiIdle);
            return;
        }

        AturGerakan(PilihAnimasiGerak(arah));
        AturArahGerak(arah);

        Vector3 posisiTarget = new Vector3(tujuan.x, tujuan.y, transform.position.z);
        if (rb != null && rb.isKinematic)
        {
            posisiTargetFisika = posisiTarget;
            kecepatanFisika = kecepatan;
        }
        else
        {
            transform.position = Vector3.MoveTowards(
                transform.position,
                posisiTarget,
                kecepatan * Time.deltaTime);
        }
    }

    protected void AturGerakan(int nilai)
    {
        if (gerakan == nilai)
        {
            return;
        }

        gerakan = nilai;
        if (animator != null)
        {
            animator.SetInteger("Locomotion", gerakan);
        }
    }

    protected virtual void AturArahGerak(Vector3 arah)
    {
        if (Mathf.Abs(arah.x) > 0.01f)
        {
            transform.localRotation = rotasiAwalLokal *
                                      Quaternion.Euler(0f, arah.x < 0f ? 180f : 0f, 0f);
        }
    }

    protected Vector3 PosisiAwal { get; private set; }

    private PlayerController CariPlayerTerlihat()
    {
        PlayerController[] players = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
        PlayerController kandidat = null;
        float jarakTerdekat = jarakDeteksi;

        foreach (PlayerController player in players)
        {
            if (player == null || !player.gameObject.activeInHierarchy)
            {
                continue;
            }

            Vector3 posisiTarget = PosisiPlayer(player);
            if (!KetinggianTargetValid(posisiTarget))
            {
                continue;
            }

            float jarak = Vector3.Distance(transform.position, posisiTarget);
            if (jarak > jarakTerdekat || !AdaGarisPandang(player, posisiTarget))
            {
                continue;
            }

            kandidat = player;
            jarakTerdekat = jarak;
        }

        return kandidat;
    }

    private bool AdaGarisPandang(PlayerController player, Vector3 posisiTarget)
    {
        Vector3 asal = transform.position + Vector3.up * tinggiMata;
        Vector3 arah = posisiTarget - asal;
        float jarak = arah.magnitude;
        if (jarak <= 0.01f)
        {
            return true;
        }

        RaycastHit[] hits = Physics.RaycastAll(
            asal,
            arah / jarak,
            jarak,
            layerPenglihatan,
            QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit hit in hits)
        {
            if (hit.transform == transform || hit.transform.IsChildOf(transform))
            {
                continue;
            }

            return hit.collider.GetComponentInParent<PlayerController>() == player;
        }

        return true;
    }

    private static Vector3 PosisiPlayer(PlayerController player)
    {
        Collider collider = player.GetComponent<Collider>();
        return collider != null ? collider.bounds.center : player.transform.position;
    }

    private void KirimSerangan(PlayerController player)
    {
        PhotonView playerView = player.GetComponent<PhotonView>();
        if (playerView == null)
        {
            Debug.LogError("Player target tidak memiliki PhotonView.", player);
            return;
        }

        if (PhotonNetwork.InRoom)
        {
            photonView.RPC(nameof(RPC_SerangPlayer), RpcTarget.All, playerView.OwnerActorNr);
        }
        else
        {
            JalankanSerangan(playerView.OwnerActorNr, player);
        }
    }

    [PunRPC]
    protected void RPC_MintaSeranganKontak(int playerViewId, PhotonMessageInfo info)
    {
        if (!PhotonNetwork.IsMasterClient ||
            info.Sender == null ||
            SudahDikalahkan ||
            sedangDistun ||
            Time.time < serangBerikutnya)
        {
            return;
        }

        PhotonView playerView = PhotonView.Find(playerViewId);
        if (playerView == null || playerView.OwnerActorNr != info.Sender.ActorNumber)
        {
            return;
        }

        serangBerikutnya = Time.time + cooldownSerang;
        photonView.RPC(nameof(RPC_SerangPlayer), RpcTarget.All, playerView.OwnerActorNr);
    }

    [PunRPC]
    protected void RPC_SerangPlayer(int actorNumber, PhotonMessageInfo info)
    {
        if (PhotonNetwork.InRoom && (info.Sender == null || !info.Sender.IsMasterClient))
        {
            return;
        }

        JalankanSerangan(actorNumber, null);
    }

    private void JalankanSerangan(int actorNumber, PlayerController targetLokal)
    {
        SaatSerang();

        if (targetLokal != null)
        {
            TerapkanSerangan(targetLokal);
            return;
        }

        PlayerController[] players = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
        foreach (PlayerController player in players)
        {
            PhotonView playerView = player.GetComponent<PhotonView>();
            if (playerView != null &&
                playerView.OwnerActorNr == actorNumber &&
                playerView.IsMine)
            {
                TerapkanSerangan(player);
                return;
            }
        }
    }

    public virtual void Distun(float durasi, Vector3 dariTitik)
    {
        if (!BisaDistun)
        {
            return;
        }

        if (PhotonNetwork.InRoom)
        {
            if (PhotonNetwork.IsMasterClient)
            {
                photonView.RPC(nameof(RPC_TerapkanStun), RpcTarget.All, durasi);
            }
            else
            {
                photonView.RPC(nameof(RPC_MintaStun), RpcTarget.MasterClient, durasi);
            }

            return;
        }

        TerapkanStun(durasi);
    }

    [PunRPC]
    protected void RPC_MintaStun(float durasi, PhotonMessageInfo info)
    {
        if (!BisaDistun || !PhotonNetwork.IsMasterClient || info.Sender == null)
        {
            return;
        }

        photonView.RPC(nameof(RPC_TerapkanStun), RpcTarget.All, durasi);
    }

    [PunRPC]
    protected void RPC_TerapkanStun(float durasi)
    {
        if (!BisaDistun)
        {
            return;
        }

        TerapkanStun(durasi);
    }

    private void TerapkanStun(float durasi)
    {
        stunBerakhir = Mathf.Max(stunBerakhir, Time.time + Mathf.Max(0f, durasi));
        if (!sedangDistun)
        {
            sedangDistun = true;
            SaatDistun();
        }

        AturGerakan(AnimasiIdle);
    }

    private void PerbaruiTampilanJaringan()
    {
        if (!menerimaJaringan)
        {
            return;
        }

        float kecepatanJaringan = Mathf.Max(kecepatanKejar, 3f) * 2f;
        if (rb != null && rb.isKinematic)
        {
            posisiTargetFisika = posisiJaringan;
            kecepatanFisika = kecepatanJaringan;
        }
        else
        {
            transform.position = Vector3.MoveTowards(
                transform.position,
                posisiJaringan,
                kecepatanJaringan * Time.deltaTime);
        }
        AturGerakan(gerakanJaringan);
        transform.rotation = rotasiJaringan;

        if (stunJaringan != sedangDistun)
        {
            sedangDistun = stunJaringan;
            if (sedangDistun)
            {
                SaatDistun();
            }
            else
            {
                SaatStunSelesai();
            }
        }
    }

    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            stream.SendNext(transform.position);
            stream.SendNext(gerakan);
            stream.SendNext(transform.rotation);
            stream.SendNext(sedangDistun);
            return;
        }

        posisiJaringan = (Vector3)stream.ReceiveNext();
        gerakanJaringan = (int)stream.ReceiveNext();
        rotasiJaringan = (Quaternion)stream.ReceiveNext();
        stunJaringan = (bool)stream.ReceiveNext();
        menerimaJaringan = true;
    }
}
