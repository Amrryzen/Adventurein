using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PopupPersetujuanRestart : MonoBehaviour
{
    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text teksInfo;
    [SerializeField] private Button setujuButton;
    [SerializeField] private Button batalButton;

    private bool sedangTampil;

    private void Awake()
    {
        if (panel != null)
            panel.SetActive(false);
    }

    private void OnEnable()
    {
        setujuButton.onClick.AddListener(PersetujuanRestart.Setujui);
        batalButton.onClick.AddListener(PersetujuanRestart.Batal);
        PersetujuanRestart.OnBerubah += Segarkan;
        Segarkan();
    }

    private void OnDisable()
    {
        setujuButton.onClick.RemoveListener(PersetujuanRestart.Setujui);
        batalButton.onClick.RemoveListener(PersetujuanRestart.Batal);
        PersetujuanRestart.OnBerubah -= Segarkan;

        if (sedangTampil)
            PlayerController.InputDikunci = MenuPauseSederhana.PauseTerbuka;
        sedangTampil = false;
    }

    private void Segarkan()
    {
        bool tampil = PersetujuanRestart.Aktif && !PersetujuanRestart.SedangMemuat;
        panel.SetActive(tampil);

        if (tampil != sedangTampil)
        {
            sedangTampil = tampil;
            // Saat popup hilang, input tetap terkunci kalau pause menu sedang terbuka.
            PlayerController.InputDikunci = tampil || MenuPauseSederhana.PauseTerbuka;
        }

        if (!tampil) return;

        PersetujuanRestart.Hitung(out int setuju, out int total);
        bool perluKeputusan = !PersetujuanRestart.SayaSetuju;
        setujuButton.gameObject.SetActive(perluKeputusan);

        teksInfo.text = perluKeputusan
            ? $"Ada pemain yang meminta restart stage.\nSetuju? ({setuju}/{total})"
            : $"Menunggu pemain lain... ({setuju}/{total})";
    }
}