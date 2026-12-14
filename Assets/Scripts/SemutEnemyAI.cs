using Photon.Pun;
using UnityEngine;

public class SemutEnemyAI : EnemyAIBase
{
    private static readonly int StateAttack = Animator.StringToHash("Base Layer.Attack");
    private static readonly int StateDeath = Animator.StringToHash("Base Layer.Death");

    public bool BisaMembawaPemain => !agresif && !sudahDikalahkan;

    [SerializeField] private float kecepatanPatroli = 1.4f;
    [SerializeField] private float jarakPatroli = 1.5f;
    [SerializeField] private Transform[] waypointPatroli;
    [SerializeField] private bool agresif = true;
    [SerializeField] private bool bisaDistun = true;
    [SerializeField] private bool animasiDeathSaatDistun;

    private float batasKiri;
    private float batasKanan;
    private int arahPatroli = 1;
    private int waypointAktif;
    private bool sudahDikalahkan;

    protected override bool MencariPlayer
    {
        get { return agresif && !sudahDikalahkan; }
    }

    protected override bool BisaDistun
    {
        get { return bisaDistun; }
    }

    protected override bool SudahDikalahkan
    {
        get { return sudahDikalahkan; }
    }

    protected override Color WarnaOutline =>
        agresif ? new Color(1f, 0.08f, 0.06f, 1f) : new Color(0.12f, 0.9f, 1f, 1f);

    protected override float LebarOutline => agresif ? 1.7f : 1f;

    protected override void OnAIStarted()
    {
        batasKiri = PosisiAwal.x - jarakPatroli;
        batasKanan = PosisiAwal.x + jarakPatroli;
        waypointAktif = 0;
    }

    protected override void Patroli()
    {
        if (sudahDikalahkan)
        {
            AturGerakan(AnimasiIdle);
            return;
        }

        if (CobaPatroliWaypoint())
        {
            return;
        }

        float tujuanX = arahPatroli > 0 ? batasKanan : batasKiri;
        if (Mathf.Abs(transform.position.x - tujuanX) <= 0.08f)
        {
            arahPatroli *= -1;
            AturGerakan(AnimasiIdle);
            return;
        }

        BergerakMenuju(
            new Vector3(tujuanX, transform.position.y, transform.position.z),
            kecepatanPatroli);
    }

    private bool CobaPatroliWaypoint()
    {
        if (waypointPatroli == null || waypointPatroli.Length == 0)
        {
            return false;
        }

        for (int i = 0; i < waypointPatroli.Length; i++)
        {
            if (waypointPatroli[waypointAktif] != null)
            {
                break;
            }

            waypointAktif = (waypointAktif + 1) % waypointPatroli.Length;
        }

        Transform waypoint = waypointPatroli[waypointAktif];
        if (waypoint == null)
        {
            return false;
        }

        Vector3 tujuan = new Vector3(
            waypoint.position.x,
            transform.position.y,
            transform.position.z);
        if (Mathf.Abs(transform.position.x - tujuan.x) <= 0.08f)
        {
            transform.position = tujuan;
            AturGerakan(AnimasiIdle);
            waypointAktif = (waypointAktif + 1) % waypointPatroli.Length;
            return true;
        }

        BergerakMenuju(tujuan, kecepatanPatroli);
        return true;
    }

    protected override void Kejar(Vector3 tujuan)
    {
        tujuan.y = transform.position.y;
        BergerakMenuju(tujuan, KecepatanKejar);
    }

    protected override int PilihAnimasiGerak(Vector3 arah)
    {
        return AnimasiWalk;
    }

    protected override bool KetinggianTargetValid(Vector3 posisiTarget)
    {
        return Mathf.Abs(posisiTarget.y - transform.position.y) <= 1.75f;
    }

    protected override void SaatSerang()
    {
        if (sudahDikalahkan || !agresif)
        {
            return;
        }

        if (animator == null)
        {
            Debug.LogError("Animator Semut Merah belum terpasang, animasi Attack tidak dapat diputar.", this);
            return;
        }

        if (!animator.HasState(0, StateAttack))
        {
            Debug.LogError("Animator Semut Merah tidak memiliki state 'Base Layer.Attack'.", animator);
            return;
        }

        animator.ResetTrigger("Attack");
        animator.Play(StateAttack, 0, 0f);
    }

    protected override void TerapkanSerangan(PlayerController player)
    {
        if (agresif)
        {
            player.TerimaSeranganSemutMerah();
            return;
        }

        base.TerapkanSerangan(player);
    }

    public void SerangKarenaKontak(PlayerController player)
    {
        if (agresif && !sudahDikalahkan && player != null)
        {
            MintaSeranganKontak(player);
        }
    }

    public override void Distun(float durasi, Vector3 dariTitik)
    {
        if (!agresif || !bisaDistun)
        {
            base.Distun(durasi, dariTitik);
            return;
        }

        if (!PhotonNetwork.InRoom)
        {
            TerapkanKalah();
        }
        else if (PhotonNetwork.IsMasterClient)
        {
            photonView.RPC(nameof(RPC_Kalah), RpcTarget.AllBuffered);
        }
        else
        {
            photonView.RPC(nameof(RPC_MintaKalah), RpcTarget.MasterClient);
        }
    }

    [PunRPC]
    private void RPC_MintaKalah(PhotonMessageInfo info)
    {
        if (!PhotonNetwork.IsMasterClient ||
            info.Sender == null ||
            !PengirimAdalahDragon(info.Sender))
        {
            return;
        }

        photonView.RPC(nameof(RPC_Kalah), RpcTarget.AllBuffered);
    }

    [PunRPC]
    private void RPC_Kalah()
    {
        TerapkanKalah();
    }

    private void TerapkanKalah()
    {
        if (sudahDikalahkan)
        {
            return;
        }

        sudahDikalahkan = true;
        foreach (Collider colliderMusuh in GetComponentsInChildren<Collider>(true))
        {
            colliderMusuh.enabled = false;
        }

        if (animasiDeathSaatDistun && animator != null)
        {
            animator.ResetTrigger("Attack");
            animator.SetBool("Stunned", true);
            if (animator.HasState(0, StateDeath))
            {
                return;
            }

            Debug.LogError("Animator Semut Merah tidak memiliki state 'Base Layer.Death'.", animator);
        }
        else if (animasiDeathSaatDistun)
        {
            Debug.LogError("Animator Semut Merah belum terpasang, animasi Death tidak dapat diputar.", this);
        }

        foreach (Renderer rendererMusuh in GetComponentsInChildren<Renderer>(true))
        {
            rendererMusuh.enabled = false;
        }
    }

    private static bool PengirimAdalahDragon(Photon.Realtime.Player pemain)
    {
        if (pemain == null ||
            !pemain.CustomProperties.TryGetValue(KarakterPemain.Kunci, out object nilai))
        {
            return pemain != null;
        }

        return !(nilai is string nama) ||
               string.Equals(nama, "Dragon", System.StringComparison.OrdinalIgnoreCase) ||
               string.Equals(nama, "PlayerDragon", System.StringComparison.OrdinalIgnoreCase);
    }

    protected override void SaatDistun()
    {
        if (animator != null && animasiDeathSaatDistun)
        {
            animator.SetBool("Stunned", true);
        }
    }

    protected override void SaatStunSelesai()
    {
        if (animator != null && animasiDeathSaatDistun)
        {
            animator.SetBool("Stunned", false);
        }
    }
}
