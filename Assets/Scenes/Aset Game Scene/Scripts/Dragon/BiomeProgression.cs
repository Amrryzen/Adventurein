using System;
using Photon.Pun;
using UnityEngine;

/// <summary>
/// Menyimpan level bioma saat ini (1-3) dan menyinkronkannya ke semua pemain.
/// Pola sama seperti DoorController: client -> MasterClient (validasi) -> semua client.
/// Letakkan satu di scene (GameObject kosong + PhotonView).
/// </summary>
[RequireComponent(typeof(PhotonView))]
public class BiomeProgression : MonoBehaviourPunCallbacks
{
    private const int LevelMaks = 3;

    public static BiomeProgression Instance { get; private set; }

    [SerializeField, Range(1, LevelMaks)] private int levelAwal = 1;

    [Header("Skill tersedia di map")]
    [SerializeField] private bool limauInflateTersedia = true;
    [SerializeField] private bool limauBioluminesensiTersedia = true;
    [SerializeField] private bool limauGrapplingSilkTersedia = true;
    [SerializeField] private bool dragonPushTersedia = true;
    [SerializeField] private bool dragonDestroyTersedia = true;
    [SerializeField] private bool dragonSteelSkinTersedia = true;

    public int LevelSaatIni { get; private set; }
    public event Action<int> LevelBerubah;

    public bool SkillTersedia(LimauSkillType tipe)
    {
        return tipe switch
        {
            LimauSkillType.Inflate => limauInflateTersedia,
            LimauSkillType.Bioluminesensi => limauBioluminesensiTersedia,
            LimauSkillType.GrapplingSilk => limauGrapplingSilkTersedia,
            _ => false
        };
    }

    public bool SkillTersedia(DragonSkillType tipe)
    {
        return tipe switch
        {
            DragonSkillType.Push => dragonPushTersedia,
            DragonSkillType.Destroy => dragonDestroyTersedia,
            DragonSkillType.SteelSkin => dragonSteelSkinTersedia,
            _ => false
        };
    }

    private void Awake()
    {
        Instance = this;
        LevelSaatIni = levelAwal;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>Boleh dipanggil dari client mana pun.</summary>
    public void MintaGantiLevel(int level)
    {
        level = Mathf.Clamp(level, 1, LevelMaks);
        if (level == LevelSaatIni) return;

        photonView.RPC(nameof(RPC_MintaLevel), RpcTarget.MasterClient, level);
    }

    public void HapusProgressionTersimpanUntukPermainanBaru()
    {
        if (!PhotonNetwork.InRoom || !PhotonNetwork.IsMasterClient)
            return;

        if (!PhotonNetwork.RemoveBufferedRPCs(photonView.ViewID, nameof(RPC_SetLevel)))
            Debug.LogError("Gagal menghapus progres bioma tersimpan untuk permainan baru.", this);
    }

    [PunRPC]
    private void RPC_MintaLevel(int level, PhotonMessageInfo info)
    {
        if (!PhotonNetwork.IsMasterClient) return;
        if (info.Sender == null) return;
        if (level < 1 || level > LevelMaks || level == LevelSaatIni) return;

        // Buffered: pemain yang masuk belakangan menerima level terakhir.
        photonView.RPC(nameof(RPC_SetLevel), RpcTarget.AllBuffered, level);
    }

    [PunRPC]
    private void RPC_SetLevel(int level)
    {
        if (level < 1 || level > LevelMaks) return;
        LevelSaatIni = level;
        LevelBerubah?.Invoke(level);
    }

    public override void OnMasterClientSwitched(Photon.Realtime.Player pemainBaru)
    {
        if (!PhotonNetwork.IsMasterClient) return;
        photonView.RPC(nameof(RPC_SetLevel), RpcTarget.AllBuffered, LevelSaatIni);
    }
}
