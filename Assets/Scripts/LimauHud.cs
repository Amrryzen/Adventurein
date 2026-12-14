using Photon.Pun;
using UnityEngine;

/// <summary>
/// HUD tiga kemampuan Limau, hanya ditampilkan untuk pemain lokal.
/// </summary>
public class LimauHud : MonoBehaviour
{
    [SerializeField] private bool tampil = true;
    [SerializeField] private float ukuran = 78.4f;
    [SerializeField] private float jarak = 14f;
    [SerializeField] private float margin = 30f;

    private PhotonView view;
    private LimauSkillNetwork jaringan;

    private void Awake()
    {
        view = GetComponent<PhotonView>();
        jaringan = GetComponent<LimauSkillNetwork>();
    }

    private void OnGUI()
    {
        if (!tampil || view == null || !view.IsMine || PlayerController.PermainanSelesai) return;

        float skala = ukuran / 56f;
        float lebarSkill = 116f * skala;
        float tinggiSkill = 96f * skala;
        float total = lebarSkill * 3f + jarak * 2f;
        float x = (Screen.width - total) * 0.5f;
        float y = Screen.height - tinggiSkill - margin;

        bool inflate = jaringan != null && jaringan.IsAktif(LimauSkillType.Inflate);
        NatureSkillHudStyle.DrawLeafSkill(
            new Rect(x, y, lebarSkill, tinggiSkill),
            "E",
            "Inflate",
            inflate ? "ACTIVE" : "READY",
            new Color(0.49f, 0.68f, 0.43f),
            inflate ? 1f : 0f,
            inflate);

        bool cahaya = jaringan != null && jaringan.IsAktif(LimauSkillType.Bioluminesensi);
        NatureSkillHudStyle.DrawLeafSkill(
            new Rect(x + lebarSkill + jarak, y, lebarSkill, tinggiSkill),
            "Q",
            "Bioluminescence",
            cahaya ? "ACTIVE" : "READY",
            new Color(0.78f, 0.66f, 0.38f),
            cahaya ? 1f : 0f,
            cahaya);

        bool sutra = jaringan != null && jaringan.IsAktif(LimauSkillType.GrapplingSilk);
        NatureSkillHudStyle.DrawLeafSkill(
            new Rect(x + (lebarSkill + jarak) * 2f, y, lebarSkill, tinggiSkill),
            "C",
            "Grappling Silk",
            sutra ? "ACTIVE" : "READY",
            new Color(0.41f, 0.66f, 0.58f),
            sutra ? 1f : 0f,
            sutra);
    }
}
