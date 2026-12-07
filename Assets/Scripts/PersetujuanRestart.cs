using System;
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Restart stage butuh persetujuan semua pemain. Persetujuan pemain mengacu pada ID permintaan room yang sama.
/// Siapa pun yang membatalkan = seluruh permintaan batal.
/// Setelah semua setuju, scene dimuat ulang sehingga seluruh progres stage kembali ke awal.
/// </summary>
public class PersetujuanRestart : MonoBehaviourPunCallbacks
{
    private const string Kunci = "restart";
    public const string KunciPermintaanRoom = "restartRequestId";
    public const string KunciPemintaRoom = "restartRequester";

    /// <summary>Dipanggil setiap state permintaan berubah (lokal maupun dari network).</summary>
    public static event Action OnBerubah;

    private static PersetujuanRestart instance;
    private bool memuat;
    private bool pulihkanSyncSceneSetelahMuat;
    private bool aksiMenungguPropertiRoom;
    private string permintaanMenungguKonfirmasi;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Buat()
    {
        if (instance != null) return;

        GameObject objek = new GameObject("PersetujuanRestart");
        DontDestroyOnLoad(objek);
        instance = objek.AddComponent<PersetujuanRestart>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
    }

    // ------------------------------------------------------------------
    // API publik
    // ------------------------------------------------------------------

    /// <summary>Ada permintaan restart yang sedang berjalan.</summary>
    public static bool Aktif =>
        PhotonNetwork.InRoom && !string.IsNullOrEmpty(AmbilIdPermintaan());

    /// <summary>Scene sedang dimuat ulang karena semua sudah setuju.</summary>
    public static bool SedangMemuat => instance != null && instance.memuat;

    /// <summary>Pemain lokal adalah pengaju permintaan.</summary>
    public static bool SayaPeminta =>
        Aktif && AmbilPeminta() == PhotonNetwork.LocalPlayer.ActorNumber;

    /// <summary>Pemain lokal sudah setuju pada permintaan yang sedang aktif.</summary>
    public static bool SayaSetuju
    {
        get
        {
            string idPermintaan = AmbilIdPermintaan();
            return !string.IsNullOrEmpty(idPermintaan) &&
                Setuju(PhotonNetwork.LocalPlayer, idPermintaan);
        }
    }

    public static void Hitung(out int setuju, out int total)
    {
        setuju = 0;
        total = 0;
        if (!PhotonNetwork.InRoom) return;

        string idPermintaan = AmbilIdPermintaan();
        if (string.IsNullOrEmpty(idPermintaan)) return;

        foreach (Player p in PhotonNetwork.PlayerList)
        {
            total++;
            if (Setuju(p, idPermintaan)) setuju++;
        }
    }

    /// <summary>Mengajukan restart. Diabaikan kalau sudah ada permintaan aktif.</summary>
    public static void Minta()
    {
        if (!PhotonNetwork.InRoom)
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            return;
        }

        if (instance == null)
        {
            Debug.LogError("Pengelola persetujuan restart belum dibuat.");
            return;
        }

        if (Aktif) return;
        instance.MintaAtauSetujuiLokal();
    }

    /// <summary>Menyetujui permintaan yang sedang aktif.</summary>
    public static void Setujui()
    {
        if (instance == null || !Aktif || SayaSetuju || instance.memuat) return;
        instance.AturPersetujuan(AmbilIdPermintaan());
    }

    /// <summary>Siapa pun yang batal = seluruh permintaan batal untuk semua pemain.</summary>
    public static void Batal()
    {
        if (instance == null || !Aktif || instance.memuat) return;
        instance.AturPermintaanRoom(string.Empty, 0, AmbilIdPermintaan());
    }

    // ------------------------------------------------------------------
    // Helper properti
    // ------------------------------------------------------------------

    private static string AmbilIdPermintaan()
    {
        if (!PhotonNetwork.InRoom || PhotonNetwork.CurrentRoom == null ||
            !PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(KunciPermintaanRoom, out object nilai))
            return null;

        return nilai as string;
    }

    private static int AmbilPeminta()
    {
        if (!PhotonNetwork.InRoom || PhotonNetwork.CurrentRoom == null ||
            !PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(KunciPemintaRoom, out object nilai) ||
            !(nilai is int actorNumber))
            return 0;

        return actorNumber;
    }

    private static bool Setuju(Player pemain, string idPermintaan)
    {
        return pemain != null &&
            pemain.CustomProperties.TryGetValue(Kunci, out object nilai) &&
            nilai is string idSetuju &&
            idSetuju == idPermintaan;
    }

    // ------------------------------------------------------------------
    // Callback Photon
    // ------------------------------------------------------------------

    public override void OnEnable()
    {
        base.OnEnable();
        SceneManager.sceneLoaded += SaatSceneDimuat;
        PastikanPropertiRoom();
    }

    public override void OnDisable()
    {
        base.OnDisable();
        SceneManager.sceneLoaded -= SaatSceneDimuat;
    }

    public override void OnJoinedRoom()
    {
        PastikanPropertiRoom();
        OnBerubah?.Invoke();
    }

    public override void OnLeftRoom()
    {
        aksiMenungguPropertiRoom = false;
        permintaanMenungguKonfirmasi = null;
        memuat = false;
        OnBerubah?.Invoke();
    }

    public override void OnPlayerPropertiesUpdate(Player target, Hashtable berubah)
    {
        if (!berubah.ContainsKey(Kunci)) return;

        Periksa();
        OnBerubah?.Invoke();
    }

    public override void OnRoomPropertiesUpdate(Hashtable berubah)
    {
        if (!berubah.ContainsKey(KunciPermintaanRoom))
            return;

        string idPermintaan = AmbilIdPermintaan();
        if (aksiMenungguPropertiRoom)
        {
            aksiMenungguPropertiRoom = false;
            MintaAtauSetujuiLokal();
        }
        else if (!string.IsNullOrEmpty(permintaanMenungguKonfirmasi))
        {
            permintaanMenungguKonfirmasi = null;
            if (!string.IsNullOrEmpty(idPermintaan))
                AturPersetujuan(idPermintaan);
        }
        else if (string.IsNullOrEmpty(idPermintaan))
        {
            // Permintaan dibatalkan / selesai: hapus persetujuan lokal.
            memuat = false;
            AturPersetujuan(string.Empty);
        }

        Periksa();
        OnBerubah?.Invoke();
    }

    public override void OnPlayerLeftRoom(Player pemainKeluar)
    {
        // Peminta keluar -> permintaan dibatalkan oleh master.
        if (PhotonNetwork.IsMasterClient && AmbilPeminta() == pemainKeluar.ActorNumber)
        {
            string idPermintaan = AmbilIdPermintaan();
            if (!string.IsNullOrEmpty(idPermintaan))
                AturPermintaanRoom(string.Empty, 0, idPermintaan);
        }

        Periksa();
        OnBerubah?.Invoke();
    }

    public override void OnMasterClientSwitched(Player masterClientBaru)
    {
        Periksa();
        OnBerubah?.Invoke();
    }

    // ------------------------------------------------------------------
    // Logika internal
    // ------------------------------------------------------------------

    private void SaatSceneDimuat(Scene scene, LoadSceneMode mode)
    {
        if (pulihkanSyncSceneSetelahMuat)
        {
            PhotonNetwork.AutomaticallySyncScene = true;
            pulihkanSyncSceneSetelahMuat = false;
        }

        string idPermintaan = PhotonNetwork.InRoom ? AmbilIdPermintaan() : null;
        memuat = !string.IsNullOrEmpty(idPermintaan);
        CancelInvoke();
        aksiMenungguPropertiRoom = false;
        permintaanMenungguKonfirmasi = null;

        if (!PhotonNetwork.InRoom)
        {
            memuat = false;
            OnBerubah?.Invoke();
            return;
        }

        AturPersetujuan(string.Empty);

        if (PhotonNetwork.IsMasterClient && !string.IsNullOrEmpty(idPermintaan))
            AturPermintaanRoom(string.Empty, 0, idPermintaan);

        OnBerubah?.Invoke();
    }

    private void PastikanPropertiRoom()
    {
        if (!PhotonNetwork.InRoom || PhotonNetwork.CurrentRoom == null)
            return;

        Hashtable propertiAwal = new Hashtable();
        if (!PhotonNetwork.CurrentRoom.CustomProperties.ContainsKey(KunciPermintaanRoom))
            propertiAwal[KunciPermintaanRoom] = string.Empty;
        if (!PhotonNetwork.CurrentRoom.CustomProperties.ContainsKey(KunciPemintaRoom))
            propertiAwal[KunciPemintaRoom] = 0;

        if (propertiAwal.Count > 0 &&
            !PhotonNetwork.CurrentRoom.SetCustomProperties(propertiAwal))
            Debug.LogError("Gagal menginisialisasi properti persetujuan restart pada room.");
    }

    private void MintaAtauSetujuiLokal()
    {
        if (memuat || aksiMenungguPropertiRoom || !string.IsNullOrEmpty(permintaanMenungguKonfirmasi))
            return;

        if (!PhotonNetwork.CurrentRoom.CustomProperties.ContainsKey(KunciPermintaanRoom) ||
            !PhotonNetwork.CurrentRoom.CustomProperties.ContainsKey(KunciPemintaRoom))
        {
            aksiMenungguPropertiRoom = true;
            PastikanPropertiRoom();
            return;
        }

        string idPermintaan = AmbilIdPermintaan();
        if (string.IsNullOrEmpty(idPermintaan))
        {
            MulaiPermintaan();
            return;
        }

        if (!SayaSetuju)
        {
            AturPersetujuan(idPermintaan);
            return;
        }

        // Sudah setuju lalu menekan lagi -> batalkan permintaan untuk semua.
        AturPermintaanRoom(string.Empty, 0, idPermintaan);
    }

    private void MulaiPermintaan()
    {
        string idPermintaan = Guid.NewGuid().ToString("N");
        permintaanMenungguKonfirmasi = idPermintaan;

        Hashtable perubahan = new Hashtable
        {
            { KunciPermintaanRoom, idPermintaan },
            { KunciPemintaRoom, PhotonNetwork.LocalPlayer.ActorNumber }
        };
        Hashtable harapan = new Hashtable
        {
            { KunciPermintaanRoom, string.Empty }
        };

        if (!PhotonNetwork.CurrentRoom.SetCustomProperties(perubahan, harapan))
        {
            permintaanMenungguKonfirmasi = null;
            Debug.LogError("Gagal mengirim permintaan restart ke room.");
        }
    }

    private void AturPermintaanRoom(string idPermintaanBaru, int pemintaBaru, string idPermintaanSaatIni)
    {
        Hashtable perubahan = new Hashtable
        {
            { KunciPermintaanRoom, idPermintaanBaru },
            { KunciPemintaRoom, pemintaBaru }
        };
        Hashtable harapan = new Hashtable
        {
            { KunciPermintaanRoom, idPermintaanSaatIni }
        };

        if (!PhotonNetwork.CurrentRoom.SetCustomProperties(perubahan, harapan))
            Debug.LogError("Gagal memperbarui permintaan restart pada room.");
    }

    private void AturPersetujuan(string idPermintaan)
    {
        if (!PhotonNetwork.InRoom || PhotonNetwork.LocalPlayer == null)
            return;

        if (!PhotonNetwork.LocalPlayer.SetCustomProperties(new Hashtable { { Kunci, idPermintaan } }))
        {
            Debug.LogError("Gagal mengirim persetujuan restart.");
            return;
        }

        Periksa();
    }

    private void Periksa()
    {
        if (memuat || !PhotonNetwork.InRoom || string.IsNullOrEmpty(AmbilIdPermintaan())) return;

        Hitung(out int setuju, out int total);
        if (total == 0 || setuju < total) return;

        memuat = true;
        Invoke(nameof(ResetMemuat), 5f);
        OnBerubah?.Invoke(); // popup menutup saat scene mulai dimuat

        PlayerController.InputDikunci = false;
        PlayerController.PermainanSelesai = false;
        PhotonNetwork.RemoveBufferedRPCs();

        // PUN tidak memuat ulang scene yang sama pada client non-master saat scene sync aktif.
        // Semua client sudah menyetujui melalui properti room, jadi muat ulang secara lokal.
        if (PhotonNetwork.AutomaticallySyncScene)
        {
            PhotonNetwork.AutomaticallySyncScene = false;
            pulihkanSyncSceneSetelahMuat = true;
        }

        PhotonNetwork.LoadLevel(SceneManager.GetActiveScene().name);
    }

    private void ResetMemuat() => memuat = false;
}