using System.Collections.Generic;
using Photon.Pun;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class DoorController : MonoBehaviourPunCallbacks
{
    [Header("Door")]
    [SerializeField] private Transform modelPintu;
    [SerializeField] private float tinggiBuka = 5f;
    [SerializeField] private float kecepatanBuka = 2f;

    [Header("UI")]
    [SerializeField] private TextMeshProUGUI teksPrompt;

    [Header("Progresi Tes")]
    [SerializeField] private int levelSesudahBuka = 0;
    [Tooltip("Scene tujuan. Pindah scene baru terjadi saat player menyentuh object Home.")]
    [SerializeField] private string namaSceneSesudahBuka = "";

    private bool playerDiArea;
    private bool pintuTerbuka;
    private bool kemenanganFinal;
    private PlayerKeyState playerSaatIni;
    private Vector3 posisiAwal;
    private bool pindahSceneSudahDiminta;

    [Tooltip("Nama GameObject tujuan. Player harus menyentuhnya (setelah pintu terbuka) untuk pindah scene.")]
    [SerializeField] private string namaObjekHome = "Home";

    private Collider[] homeColliders;
    private Collider colliderPemainLokal;
    private float cekHomeBerikutnya;
    private bool homeTidakDitemukan;
    private bool sudahMeminta;
    private readonly HashSet<int> persetujuanMainLagi = new HashSet<int>();
    private bool permintaanMainLagiAktif;
    private string sceneMainLagiDiminta;

    public bool PintuTerbuka => pintuTerbuka;
    public bool PunyaSceneTujuan => !string.IsNullOrEmpty(namaSceneSesudahBuka);

    private void Start()
    {
        if (modelPintu != null)
            posisiAwal = modelPintu.localPosition;

        if (teksPrompt != null)
            teksPrompt.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (pintuTerbuka && modelPintu != null)
        {
            Vector3 arahBuka = modelPintu.parent != null
                ? modelPintu.parent.InverseTransformVector(Vector3.up * tinggiBuka)
                : Vector3.up * tinggiBuka;
            Vector3 posisiTujuan = posisiAwal + arahBuka;
            modelPintu.localPosition = Vector3.MoveTowards(
                modelPintu.localPosition,
                posisiTujuan,
                kecepatanBuka * Time.deltaTime
            );
        }

        if (pintuTerbuka && !kemenanganFinal)
            CekSentuhanHome();

        if (!playerDiArea || pintuTerbuka) return;

        if (Input.GetKeyDown(KeyCode.F))
        {
            if (playerSaatIni == null) return;

            if (!playerSaatIni.PunyaKunci)
            {
                if (teksPrompt != null)
                    teksPrompt.text = "Kamu membutuhkan kunci!";
                return;
            }

            if (teksPrompt != null)
                teksPrompt.text = "Membuka pintu...";

            photonView.RPC(
                nameof(RPC_MintaBukaPintu),
                RpcTarget.MasterClient,
                playerSaatIni.GetComponent<PhotonView>().ViewID
            );
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        PlayerController player = other.GetComponentInParent<PlayerController>();

        if (player == null || !player.photonView.IsMine)
            return;

        playerDiArea = true;
        playerSaatIni = player.GetComponent<PlayerKeyState>();

        if (teksPrompt != null)
        {
            teksPrompt.gameObject.SetActive(!pintuTerbuka);
            teksPrompt.text = playerSaatIni != null && playerSaatIni.PunyaKunci
                ? "Tekan F untuk membuka pintu"
                : "Kamu membutuhkan kunci!";
        }
    }

    private void OnTriggerExit(Collider other)
    {
        PlayerController player = other.GetComponentInParent<PlayerController>();

        if (player == null || !player.photonView.IsMine)
            return;

        playerDiArea = false;
        playerSaatIni = null;

        if (teksPrompt != null)
            teksPrompt.gameObject.SetActive(false);
    }

    [PunRPC]
    private void RPC_MintaBukaPintu(int playerViewID, PhotonMessageInfo info)
    {
        if (!PhotonNetwork.IsMasterClient || pintuTerbuka) return;

        PhotonView playerView = PhotonView.Find(playerViewID);
        if (playerView == null || playerView.OwnerActorNr != info.Sender.ActorNumber) return;

        PlayerKeyState state = playerView.GetComponent<PlayerKeyState>();
        if (state == null || !state.PunyaKunci) return;

        photonView.RPC(nameof(RPC_BukaPintu), RpcTarget.AllBuffered, playerViewID);
    }

    [PunRPC]
    private void RPC_BukaPintu(int playerViewID)
    {
        if (pintuTerbuka) return;
        pintuTerbuka = true;
        kemenanganFinal = SceneManager.GetActiveScene().name == "Stage3";

        MulaiCutsceneKamera();

        if (GameAudio.Instance != null)
            GameAudio.Instance.PlayGateOpen();

        if (teksPrompt != null) teksPrompt.gameObject.SetActive(false);

        if (kemenanganFinal)
        {
            PanelMenang panelMenang = PanelMenang.Instance;
            if (panelMenang != null)
                panelMenang.Tampil(this);
            else
                Debug.LogError("PanelMenang component is missing from the Stage 3 Canvas.", this);
        }
        else if (PanelMenang.Instance != null)
        {
            PanelMenang.Instance.Tampil();
        }
        else if (!PunyaSceneTujuan)
        {
            Debug.LogError("PanelMenang belum dipasang di scene.");
        }

        // Hapus kunci dari tangan/anchor player
        PhotonView playerView = PhotonView.Find(playerViewID);
        if (playerView != null)
        {
            PlayerKeyState state = playerView.GetComponent<PlayerKeyState>();
            if (state != null)
            {
                state.SetPunyaKunci(false);

                foreach (Transform child in state.KeyAnchor)
                    Destroy(child.gameObject);
            }
        }

        // Ganti level bioma hanya dari master supaya tidak dikirim berkali-kali.
        if (levelSesudahBuka > 0 && PhotonNetwork.IsMasterClient)
        {
            BiomeProgression progresi = BiomeProgression.Instance;
            if (progresi != null)
                progresi.MintaGantiLevel(levelSesudahBuka);
        }

        // Scene final memakai tombol kemenangan; stage lain tetap memakai Home seperti sebelumnya.
    }

    private void MulaiCutsceneKamera()
    {
        Camera kameraUtama = Camera.main;
        if (kameraUtama == null)
        {
            Debug.LogWarning("Cutscene gerbang dilewati karena Main Camera tidak ditemukan.", this);
            return;
        }

        CameraIkut kameraIkut = kameraUtama.GetComponent<CameraIkut>();
        if (kameraIkut == null)
        {
            Debug.LogWarning("Cutscene gerbang dilewati karena Main Camera tidak memiliki CameraIkut.", this);
            return;
        }

        Transform targetSorot = modelPintu != null ? modelPintu : transform.Find("Gerbang");
        kameraIkut.MulaiCutsceneGerbang(targetSorot != null ? targetSorot : transform);
    }

    /// <summary>
    /// Setelah pintu terbuka, cek (10x/detik) apakah player lokal menyentuh object Home.
    /// Tidak perlu script tambahan di Home, cukup object bernama "Home" yang punya Collider.
    /// </summary>
    private void CekSentuhanHome()
    {
        if (sudahMeminta || pindahSceneSudahDiminta || !PunyaSceneTujuan) return;
        if (Time.time < cekHomeBerikutnya) return;
        cekHomeBerikutnya = Time.time + 0.1f;

        if (homeColliders == null)
        {
            if (homeTidakDitemukan) return;

            GameObject home = GameObject.Find(namaObjekHome);
            Collider[] ditemukan = home != null ? home.GetComponentsInChildren<Collider>() : null;
            if (ditemukan == null || ditemukan.Length == 0)
            {
                homeTidakDitemukan = true;
                Debug.LogError($"Object '{namaObjekHome}' dengan Collider tidak ditemukan di scene.", this);
                return;
            }

            homeColliders = ditemukan;
        }

        if (colliderPemainLokal == null)
        {
            foreach (PlayerController p in FindObjectsByType<PlayerController>(FindObjectsSortMode.None))
            {
                if (!p.photonView.IsMine) continue;

                colliderPemainLokal = p.GetComponentInChildren<Collider>();
                break;
            }

            if (colliderPemainLokal == null) return;
        }

        foreach (Collider home in homeColliders)
        {
            if (home == null || !home.bounds.Intersects(colliderPemainLokal.bounds)) continue;

            sudahMeminta = true;
            MintaPindahScene();
            return;
        }
    }

    private void MintaPindahScene()
    {
        if (!pintuTerbuka || !PunyaSceneTujuan) return;

        if (PhotonNetwork.InRoom)
            photonView.RPC(nameof(RPC_MintaPindahScene), RpcTarget.MasterClient);
        else
            SceneManager.LoadScene(namaSceneSesudahBuka);
    }

    [PunRPC]
    private void RPC_MintaPindahScene(PhotonMessageInfo info)
    {
        if (!PhotonNetwork.IsMasterClient) return;
        if (!pintuTerbuka || pindahSceneSudahDiminta || !PunyaSceneTujuan) return;

        MulaiPindahScene(namaSceneSesudahBuka);
    }

    public bool MintaPindahSceneDariPanelMenang(string namaScene)
    {
        if (!pintuTerbuka || pindahSceneSudahDiminta)
            return false;

        if (!ScenePanelMenangDiizinkan(namaScene))
        {
            Debug.LogError($"Scene '{namaScene}' is not a valid victory-panel destination.", this);
            return false;
        }

        if (PhotonNetwork.InRoom && !PhotonNetwork.IsMasterClient)
            photonView.RPC(nameof(RPC_MintaPindahSceneMenang), RpcTarget.MasterClient, namaScene);
        else if (PhotonNetwork.InRoom)
            DaftarkanPersetujuanMainLagi(PhotonNetwork.LocalPlayer.ActorNumber, namaScene);
        else
            MulaiPindahScene(namaScene);

        return true;
    }

    [PunRPC]
    private void RPC_MintaPindahSceneMenang(string namaScene, PhotonMessageInfo info)
    {
        if (!PhotonNetwork.IsMasterClient ||
            info.Sender == null ||
            !pintuTerbuka ||
            pindahSceneSudahDiminta)
        {
            return;
        }

        if (!ScenePanelMenangDiizinkan(namaScene))
        {
            Debug.LogError($"Rejected invalid victory-panel destination '{namaScene}'.", this);
            return;
        }

        DaftarkanPersetujuanMainLagi(info.Sender.ActorNumber, namaScene);
    }

    public void MintaBatalkanMainLagi()
    {
        if (!PhotonNetwork.InRoom)
        {
            PanelMenang.Instance?.BatalkanPersetujuanMainLagi();
            return;
        }

        if (PhotonNetwork.IsMasterClient)
            BatalkanPersetujuanMainLagi();
        else
            photonView.RPC(nameof(RPC_MintaBatalkanMainLagi), RpcTarget.MasterClient);
    }

    [PunRPC]
    private void RPC_MintaBatalkanMainLagi(PhotonMessageInfo info)
    {
        if (!PhotonNetwork.IsMasterClient || info.Sender == null || pindahSceneSudahDiminta)
            return;

        BatalkanPersetujuanMainLagi();
    }

    private void DaftarkanPersetujuanMainLagi(int actorNumber, string namaScene)
    {
        if (!PhotonNetwork.IsMasterClient || !ScenePanelMenangDiizinkan(namaScene))
            return;

        if (!permintaanMainLagiAktif)
        {
            permintaanMainLagiAktif = true;
            sceneMainLagiDiminta = namaScene;
            persetujuanMainLagi.Clear();
        }
        else if (sceneMainLagiDiminta != namaScene)
        {
            return;
        }

        persetujuanMainLagi.Add(actorNumber);
        string namaPemain = string.Empty;
        foreach (Photon.Realtime.Player pemain in PhotonNetwork.PlayerList)
        {
            if (pemain.ActorNumber != actorNumber) continue;
            namaPemain = pemain.NickName;
            break;
        }

        SinkronkanPersetujuanMainLagi(actorNumber, namaPemain);
    }

    private void SinkronkanPersetujuanMainLagi(int actorTerakhir, string namaPemain)
    {
        Photon.Realtime.Player[] pemain = PhotonNetwork.PlayerList;
        int jumlahSetuju = 0;
        foreach (Photon.Realtime.Player pemainRoom in pemain)
        {
            if (persetujuanMainLagi.Contains(pemainRoom.ActorNumber))
                jumlahSetuju++;
        }

        photonView.RPC(
            nameof(RPC_PerbaruiPersetujuanMainLagi),
            RpcTarget.All,
            actorTerakhir,
            namaPemain,
            jumlahSetuju,
            pemain.Length);

        if (pemain.Length > 0 && jumlahSetuju == pemain.Length)
            MulaiPindahScene(sceneMainLagiDiminta);
    }

    [PunRPC]
    private void RPC_PerbaruiPersetujuanMainLagi(
        int actorTerakhir,
        string namaPemain,
        int jumlahSetuju,
        int jumlahPemain,
        PhotonMessageInfo info)
    {
        if (PhotonNetwork.InRoom && (info.Sender == null || !info.Sender.IsMasterClient))
            return;

        permintaanMainLagiAktif = true;
        PanelMenang.Instance?.TampilkanStatusPersetujuanMainLagi(
            actorTerakhir,
            namaPemain,
            jumlahSetuju,
            jumlahPemain);
    }

    private void BatalkanPersetujuanMainLagi()
    {
        if (!PhotonNetwork.IsMasterClient)
            return;

        permintaanMainLagiAktif = false;
        sceneMainLagiDiminta = null;
        persetujuanMainLagi.Clear();
        photonView.RPC(nameof(RPC_PersetujuanMainLagiDibatalkan), RpcTarget.All);
    }

    [PunRPC]
    private void RPC_PersetujuanMainLagiDibatalkan(PhotonMessageInfo info)
    {
        if (PhotonNetwork.InRoom && (info.Sender == null || !info.Sender.IsMasterClient))
            return;

        permintaanMainLagiAktif = false;
        sceneMainLagiDiminta = null;
        persetujuanMainLagi.Clear();
        PanelMenang.Instance?.BatalkanPersetujuanMainLagi();
    }

    public override void OnPlayerLeftRoom(Photon.Realtime.Player pemainKeluar)
    {
        base.OnPlayerLeftRoom(pemainKeluar);
        if (!PhotonNetwork.IsMasterClient || !permintaanMainLagiAktif || pindahSceneSudahDiminta)
            return;

        persetujuanMainLagi.Remove(pemainKeluar.ActorNumber);
        SinkronkanPersetujuanMainLagi(-1, string.Empty);
    }

    public override void OnMasterClientSwitched(Photon.Realtime.Player masterBaru)
    {
        base.OnMasterClientSwitched(masterBaru);
        if (!PhotonNetwork.IsMasterClient || !permintaanMainLagiAktif || pindahSceneSudahDiminta)
            return;

        BatalkanPersetujuanMainLagi();
    }

    private static bool ScenePanelMenangDiizinkan(string namaScene)
    {
        return (namaScene == "Stage1" || namaScene == "Lobby Scene") &&
               Application.CanStreamedLevelBeLoaded(namaScene);
    }

    private void MulaiPindahScene(string namaScene)
    {
        pindahSceneSudahDiminta = true;
        if (namaScene == "Stage1" && BiomeProgression.Instance != null)
            BiomeProgression.Instance.HapusProgressionTersimpanUntukPermainanBaru();
        ScreenTransition.LoadScene(namaScene);
    }
}