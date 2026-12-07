using Photon.Pun;
using UnityEngine;

/// <summary>
/// HUD tiga kemampuan Limau, hanya ditampilkan untuk pemain lokal.
/// </summary>
public class LimauHud : MonoBehaviour
{
    [SerializeField] private bool tampil = true;
    [SerializeField] private float ukuran = 56f;
    [SerializeField] private float jarak = 10f;
    [SerializeField] private float margin = 24f;

    private PhotonView view;
    private LimauSkillNetwork jaringan;
    private GUIStyle gayaTombol;
    private GUIStyle gayaNama;

    private void Awake()
    {
        view = GetComponent<PhotonView>();
        jaringan = GetComponent<LimauSkillNetwork>();
    }

    private void OnGUI()
    {
        if (!tampil || view == null || !view.IsMine || PlayerController.PermainanSelesai) return;

        SiapkanGaya();

        float total = ukuran * 3f + jarak * 2f;
        float x = (Screen.width - total) * 0.5f;
        float y = Screen.height - ukuran - margin;

        bool inflate = jaringan != null && jaringan.IsAktif(LimauSkillType.Inflate);
        Slot(new Rect(x, y, ukuran, ukuran), "E", "INFLATE",
            new Color(0.3f, 0.9f, 0.6f), inflate ? 1f : 0f, inflate);

        bool cahaya = jaringan != null && jaringan.IsAktif(LimauSkillType.Bioluminesensi);
        Slot(new Rect(x + ukuran + jarak, y, ukuran, ukuran), "Q", "CAHAYA",
            new Color(1f, 0.85f, 0.25f), cahaya ? 1f : 0f, cahaya);

        bool sutra = jaringan != null && jaringan.IsAktif(LimauSkillType.GrapplingSilk);
        Slot(new Rect(x + (ukuran + jarak) * 2f, y, ukuran, ukuran), "C", "SUTRA",
            new Color(0.2f, 0.8f, 1f), sutra ? 1f : 0f, sutra);
    }

    private void Slot(Rect r, string tombol, string nama, Color warna, float isi, bool aktif)
    {
        Kotak(r, new Color(0f, 0f, 0f, 0.55f));

        float tinggiIsi = r.height * Mathf.Clamp01(isi);
        Kotak(new Rect(r.x, r.yMax - tinggiIsi, r.width, tinggiIsi), warna);

        if (aktif) Bingkai(r, warna, 3f);

        GUI.Label(new Rect(r.x, r.y + 2f, r.width, 22f), tombol, gayaTombol);
        GUI.Label(new Rect(r.x, r.yMax - 16f, r.width, 16f), nama, gayaNama);
    }

    private static void Kotak(Rect r, Color warna)
    {
        Color lama = GUI.color;
        GUI.color = warna;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = lama;
    }

    private static void Bingkai(Rect r, Color warna, float tebal)
    {
        Kotak(new Rect(r.x, r.y, r.width, tebal), warna);
        Kotak(new Rect(r.x, r.yMax - tebal, r.width, tebal), warna);
        Kotak(new Rect(r.x, r.y, tebal, r.height), warna);
        Kotak(new Rect(r.xMax - tebal, r.y, tebal, r.height), warna);
    }

    private void SiapkanGaya()
    {
        if (gayaTombol != null) return;

        gayaTombol = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.UpperCenter,
            fontSize = 16,
            fontStyle = FontStyle.Bold
        };
        gayaTombol.normal.textColor = Color.white;

        gayaNama = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.LowerCenter,
            fontSize = 10,
            fontStyle = FontStyle.Bold
        };
        gayaNama.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
    }
}
