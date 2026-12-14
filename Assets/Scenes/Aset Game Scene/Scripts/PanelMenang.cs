using System.Collections;
using Photon.Pun;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class PanelMenang : MonoBehaviourPunCallbacks
{
    public static PanelMenang Instance { get; private set; }

    [SerializeField] private GameObject panel;
    [SerializeField] private TextMeshProUGUI teks;
    [SerializeField] private MenuPause menu;
    [SerializeField] private string pesan = "Kalian menang!";
    [SerializeField] private string sceneMainLagi = "Stage1";
    [SerializeField] private string sceneLobby = "Lobby Scene";
    [SerializeField] private float jedaKeLobby = 7f;
    [SerializeField, Min(0.01f)] private float durasiPopUpStage3 = 0.45f;
    [SerializeField, Range(0.5f, 1f)] private float skalaAwalPopUp = 0.86f;

    [SerializeField] private GameObject panelStage3;
    [SerializeField] private GameObject panelKonfirmasiPlayAgain;
    [SerializeField] private Button tombolPlayAgain;
    [SerializeField] private Button tombolSetujuPlayAgain;
    [SerializeField] private Button tombolBatalPlayAgain;
    [SerializeField] private Button tombolKeLobi;
    [SerializeField] private TextMeshProUGUI teksKonfirmasiPlayAgain;
    private RectTransform rectPanelStage3;
    private CanvasGroup canvasGroupPanelStage3;
    private Vector3 skalaNormalPanelStage3;
    private Coroutine animasiPopUpStage3;
    private DoorController pintuFinal;
    private bool uiStage3Siap;
    private bool tampil;
    private bool sedangMemuat;
    private bool menuMenanganiKeluar;
    private bool permintaanRestartBersama;
    private bool sudahSetujuRestart;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        PlayerController.PermainanSelesai = false;
        if (SceneManager.GetActiveScene().name == "Stage3")
            SiapkanUIStage3();
        else if (panel != null)
            panel.SetActive(false);
    }

    private void OnDestroy()
    {
        LepasListenerUIStage3();
        if (Instance == this)
            Instance = null;

        PlayerController.PermainanSelesai = false;
    }

    public void Tampil(DoorController pintu = null)
    {
        if (SceneManager.GetActiveScene().name != "Stage3")
        {
            TampilLama();
            return;
        }

        if (tampil) return;
        if (!uiStage3Siap)
        {
            Debug.LogError("Panel kemenangan Stage 3 belum terhubung ke tombol UI.", this);
            return;
        }

        pintuFinal = pintu != null ? pintu : FindFirstObjectByType<DoorController>();
        tampil = true;
        permintaanRestartBersama = false;
        sudahSetujuRestart = false;
        PlayerController.PermainanSelesai = true;
        PlayerController.InputDikunci = true;
        panelKonfirmasiPlayAgain.SetActive(false);
        canvasGroupPanelStage3.alpha = 0f;
        canvasGroupPanelStage3.interactable = false;
        canvasGroupPanelStage3.blocksRaycasts = true;
        rectPanelStage3.localScale = skalaNormalPanelStage3 * skalaAwalPopUp;
        panelStage3.SetActive(true);
        panelStage3.transform.SetAsLastSibling();
        animasiPopUpStage3 = StartCoroutine(AnimasiPopUpStage3());

        if (GameAudio.Instance != null)
            GameAudio.Instance.PlayWin();
    }

    private void TampilLama()
    {
        if (PlayerController.PermainanSelesai) return;

        PlayerController.PermainanSelesai = true;
        if (teks != null)
            teks.text = pesan;
        if (panel != null)
            panel.SetActive(true);
        if (GameAudio.Instance != null)
            GameAudio.Instance.PlayWin();
        StartCoroutine(KeLobiLama());
    }

    private IEnumerator KeLobiLama()
    {
        yield return new WaitForSeconds(jedaKeLobby);
        if (menu != null)
            menu.KeLobby();
        else if (PhotonNetwork.InRoom)
            PhotonNetwork.LeaveRoom();
        else
            ScreenTransition.LoadScene(sceneLobby);
    }

    private void SiapkanUIStage3()
    {
        if (panelStage3 == null || panelKonfirmasiPlayAgain == null ||
            tombolPlayAgain == null || tombolKeLobi == null ||
            tombolSetujuPlayAgain == null || tombolBatalPlayAgain == null)
        {
            Debug.LogError("UI kemenangan Stage 3 belum lengkap. Periksa P_Menang dan BG_P_Acc_Playagain.", this);
            return;
        }

        rectPanelStage3 = panelStage3.GetComponent<RectTransform>();
        if (rectPanelStage3 == null)
        {
            Debug.LogError("P_Menang harus memiliki RectTransform untuk animasi pop-up.", this);
            return;
        }

        canvasGroupPanelStage3 = panelStage3.GetComponent<CanvasGroup>();
        if (canvasGroupPanelStage3 == null)
            canvasGroupPanelStage3 = panelStage3.AddComponent<CanvasGroup>();
        skalaNormalPanelStage3 = rectPanelStage3.localScale;

        panelStage3.SetActive(false);
        panelKonfirmasiPlayAgain.SetActive(false);
        if (teksKonfirmasiPlayAgain != null)
            teksKonfirmasiPlayAgain.text = "Start a new run from the beginning?";

        tombolPlayAgain.onClick.AddListener(BukaKonfirmasiPlayAgain);
        tombolKeLobi.onClick.AddListener(KeLobi);
        tombolSetujuPlayAgain.onClick.AddListener(MainLagi);
        tombolBatalPlayAgain.onClick.AddListener(BatalPlayAgain);
        uiStage3Siap = true;
    }

    private IEnumerator AnimasiPopUpStage3()
    {
        float durasi = Mathf.Max(0.01f, durasiPopUpStage3);
        float waktu = 0f;
        Vector3 skalaAwal = skalaNormalPanelStage3 * skalaAwalPopUp;

        while (waktu < durasi)
        {
            waktu = Mathf.Min(waktu + Time.unscaledDeltaTime, durasi);
            float t = Mathf.SmoothStep(0f, 1f, waktu / durasi);
            rectPanelStage3.localScale = Vector3.Lerp(skalaAwal, skalaNormalPanelStage3, t);
            canvasGroupPanelStage3.alpha = t;
            yield return null;
        }

        rectPanelStage3.localScale = skalaNormalPanelStage3;
        canvasGroupPanelStage3.alpha = 1f;
        canvasGroupPanelStage3.interactable = true;
        animasiPopUpStage3 = null;
    }

    private void LepasListenerUIStage3()
    {
        if (tombolPlayAgain != null)
            tombolPlayAgain.onClick.RemoveListener(BukaKonfirmasiPlayAgain);
        if (tombolKeLobi != null)
            tombolKeLobi.onClick.RemoveListener(KeLobi);
        if (tombolSetujuPlayAgain != null)
            tombolSetujuPlayAgain.onClick.RemoveListener(MainLagi);
        if (tombolBatalPlayAgain != null)
            tombolBatalPlayAgain.onClick.RemoveListener(BatalPlayAgain);
    }

    private void BukaKonfirmasiPlayAgain()
    {
        if (!tampil || sedangMemuat || permintaanRestartBersama ||
            panelKonfirmasiPlayAgain == null) return;
        permintaanRestartBersama = false;
        sudahSetujuRestart = false;
        if (teksKonfirmasiPlayAgain != null)
            teksKonfirmasiPlayAgain.text = "Start a new run from the beginning?";
        tombolSetujuPlayAgain.interactable = true;
        tombolBatalPlayAgain.interactable = true;
        panelKonfirmasiPlayAgain.SetActive(true);
        panelKonfirmasiPlayAgain.transform.SetAsLastSibling();
    }

    private void BatalPlayAgain()
    {
        if (sedangMemuat || panelKonfirmasiPlayAgain == null) return;
        if (permintaanRestartBersama && PhotonNetwork.InRoom && pintuFinal != null)
        {
            tombolSetujuPlayAgain.interactable = false;
            tombolBatalPlayAgain.interactable = false;
            if (teksKonfirmasiPlayAgain != null)
                teksKonfirmasiPlayAgain.text = "Cancelling the restart request...";
            pintuFinal.MintaBatalkanMainLagi();
            return;
        }

        panelKonfirmasiPlayAgain.SetActive(false);
        panelStage3.transform.SetAsLastSibling();
    }

    public void TampilkanStatusPersetujuanMainLagi(
        int actorTerakhir,
        string namaPemain,
        int jumlahSetuju,
        int jumlahPemain)
    {
        permintaanRestartBersama = true;
        panelKonfirmasiPlayAgain.SetActive(true);
        panelKonfirmasiPlayAgain.transform.SetAsLastSibling();

        if (sudahSetujuRestart)
        {
            if (teksKonfirmasiPlayAgain != null)
                teksKonfirmasiPlayAgain.text = $"Waiting for all players to agree ({jumlahSetuju}/{jumlahPemain})...";
            tombolSetujuPlayAgain.interactable = false;
            tombolBatalPlayAgain.interactable = false;
            return;
        }

        string pengaju = string.IsNullOrEmpty(namaPemain) ? "The players" : namaPemain;
        if (teksKonfirmasiPlayAgain != null)
        {
            teksKonfirmasiPlayAgain.text = actorTerakhir < 0
                ? $"Restart approval: {jumlahSetuju}/{jumlahPemain}. Do you agree?"
                : $"{pengaju} wants to start over. Approve? ({jumlahSetuju}/{jumlahPemain})";
        }
        tombolSetujuPlayAgain.interactable = true;
        tombolBatalPlayAgain.interactable = true;
    }

    public void BatalkanPersetujuanMainLagi()
    {
        permintaanRestartBersama = false;
        sudahSetujuRestart = false;
        if (panelKonfirmasiPlayAgain != null)
            panelKonfirmasiPlayAgain.SetActive(false);
        if (panelStage3 != null)
            panelStage3.transform.SetAsLastSibling();
        if (tombolSetujuPlayAgain != null)
            tombolSetujuPlayAgain.interactable = true;
        if (tombolBatalPlayAgain != null)
            tombolBatalPlayAgain.interactable = true;
    }

    private void MainLagi()
    {
        if (sedangMemuat) return;

        if (pintuFinal == null)
            pintuFinal = FindFirstObjectByType<DoorController>();

        if (pintuFinal != null)
        {
            if (PhotonNetwork.InRoom)
            {
                sudahSetujuRestart = true;
                permintaanRestartBersama = true;
                if (teksKonfirmasiPlayAgain != null)
                    teksKonfirmasiPlayAgain.text = "Waiting for all players to agree...";
                tombolSetujuPlayAgain.interactable = false;
                tombolBatalPlayAgain.interactable = false;
            }

            if (pintuFinal.MintaPindahSceneDariPanelMenang(sceneMainLagi))
            {
                if (!PhotonNetwork.InRoom)
                    sedangMemuat = true;
                return;
            }

            sudahSetujuRestart = false;
            permintaanRestartBersama = false;
            if (teksKonfirmasiPlayAgain != null)
                teksKonfirmasiPlayAgain.text = "Start a new run from the beginning?";
            tombolSetujuPlayAgain.interactable = true;
            tombolBatalPlayAgain.interactable = true;
            return;
        }

        if (PhotonNetwork.InRoom)
        {
            Debug.LogError("Play Again in a Photon room requires the Stage 3 door for unanimous approval.");
            return;
        }

        if (!Application.CanStreamedLevelBeLoaded(sceneMainLagi))
        {
            Debug.LogError($"Scene '{sceneMainLagi}' is not included in the build settings.");
            return;
        }

        sedangMemuat = true;
        PlayerController.PermainanSelesai = false;
        ScreenTransition.LoadScene(sceneMainLagi);
    }

    private void KeLobi()
    {
        if (sedangMemuat) return;
        sedangMemuat = true;
        PlayerController.PermainanSelesai = false;

        if (PhotonNetwork.InRoom && menu != null)
        {
            menuMenanganiKeluar = true;
            menu.KeLobby();
        }
        else if (PhotonNetwork.InRoom)
            PhotonNetwork.LeaveRoom();
        else
            ScreenTransition.LoadScene(sceneLobby);
    }

    public override void OnLeftRoom()
    {
        base.OnLeftRoom();
        if (menuMenanganiKeluar)
            return;

        PlayerController.PermainanSelesai = false;
        ScreenTransition.LoadScene(sceneLobby);
    }
}
