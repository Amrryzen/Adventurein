using Photon.Pun;
using UnityEngine;

/// <summary>Leaf-shaped skill HUD for the local Dragon player.</summary>
public class DragonHud : MonoBehaviour
{
    [SerializeField] private bool tampil = true;
    [SerializeField] private float ukuran = 78.4f;
    [SerializeField] private float jarak = 14f;
    [SerializeField] private float margin = 30f;

    private PhotonView view;
    private DragonSkillNetwork jaringan;
    private DragonDestroySkill smash;
    private DragonSteelSkinSkill baja;

    private void Awake()
    {
        view = GetComponent<PhotonView>();
        jaringan = GetComponent<DragonSkillNetwork>();
        smash = GetComponent<DragonDestroySkill>();
        baja = GetComponent<DragonSteelSkinSkill>();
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

        bool push = jaringan != null && jaringan.IsAktif(DragonSkillType.Push);
        bool menarik = jaringan != null && jaringan.ModeTarikAktif;
        NatureSkillHudStyle.DrawLeafSkill(
            new Rect(x, y, lebarSkill, tinggiSkill),
            "E",
            "Push",
            push ? menarik ? "PULLING" : "PUSHING" : "READY",
            new Color(0.49f, 0.68f, 0.43f),
            push ? 1f : 0f,
            push);

        float isiSmash = 0f;
        Color warnaSmash = new Color(0.79f, 0.48f, 0.27f);
        bool mengisi = smash != null && smash.Mengisi;
        if (smash != null)
        {
            if (mengisi)
            {
                isiSmash = smash.IsiNormal;
                if (isiSmash >= 0.99f)
                    warnaSmash = Color.Lerp(warnaSmash, Color.yellow, Mathf.PingPong(Time.time * 6f, 1f));
            }
            else
            {
                isiSmash = 1f - smash.CooldownNormal;
                warnaSmash.a = 0.55f;
            }
        }
        string statusSmash = mengisi
            ? "CHARGING"
            : smash != null && smash.CooldownNormal > 0.01f
                ? "RECOVERING"
                : "READY";
        NatureSkillHudStyle.DrawLeafSkill(
            new Rect(x + lebarSkill + jarak, y, lebarSkill, tinggiSkill),
            "Q",
            "Smash",
            statusSmash,
            warnaSmash,
            isiSmash,
            mengisi);

        bool aktif = baja != null && baja.Aktif;
        float stamina = baja != null ? baja.StaminaNormal : 0f;
        Color warnaBaja = stamina < 0.25f
            ? new Color(1f, 0.35f, 0.3f)
            : new Color(0.65f, 0.72f, 0.49f);
        bool parry = baja != null && baja.JendelaParryAktif;
        NatureSkillHudStyle.DrawLeafSkill(
            new Rect(x + (lebarSkill + jarak) * 2f, y, lebarSkill, tinggiSkill),
            "C",
            "Steel Skin",
            parry ? "PARRY" : aktif ? "ACTIVE" : "READY",
            warnaBaja,
            stamina,
            aktif || parry,
            parry);
    }
}

internal static class NatureSkillHudStyle
{
    private static GUIStyle gayaTombol;
    private static GUIStyle gayaNama;
    private static GUIStyle gayaStatus;
    private static Texture2D teksturDaun;

    public static void DrawLeafSkill(
        Rect rect,
        string tombol,
        string nama,
        string status,
        Color warna,
        float isi,
        bool aktif,
        bool parry = false)
    {
        float skala = rect.width / 116f;
        SiapkanGaya(skala);
        float pulse = aktif ? 0.84f + Mathf.PingPong(Time.unscaledTime * 0.55f, 0.16f) : 0f;
        Color leafColor = aktif
            ? Color.Lerp(warna, Color.white, pulse * 0.1f)
            : Color.Lerp(warna, new Color(0.3f, 0.37f, 0.27f), 0.38f);
        Rect leaf = new Rect(rect.center.x - 40f * skala, rect.y + 2f * skala,
            80f * skala, 44f * skala);

        DrawLeaf(new Rect(leaf.x + 1f * skala, leaf.y + 2f * skala, leaf.width, leaf.height),
            new Color(0.015f, 0.03f, 0.02f, 0.45f), -4f);
        if (aktif)
        {
            Color glow = leafColor;
            glow.a = 0.18f + pulse * 0.08f;
            DrawLeaf(new Rect(leaf.x - 3f * skala, leaf.y - 2f * skala,
                leaf.width + 6f * skala, leaf.height + 4f * skala), glow, -4f);
        }
        DrawLeaf(leaf, leafColor, -4f);

        Rect keyRect = new Rect(leaf.x, leaf.y + 7f * skala, leaf.width, 25f * skala);
        LabelWithShadow(keyRect, tombol, gayaTombol, skala);

        Rect track = new Rect(rect.center.x - 17f * skala, rect.y + 49f * skala,
            34f * skala, 2f * skala);
        Kotak(track, new Color(0.05f, 0.1f, 0.06f, 0.7f));
        Kotak(new Rect(track.x, track.y, track.width * Mathf.Clamp01(isi), track.height),
            aktif ? leafColor : Color.Lerp(leafColor, Color.white, 0.12f));

        gayaNama.fontSize = Mathf.RoundToInt((nama.Length > 12 ? 12f : 14f) * skala);
        LabelWithShadow(new Rect(rect.x, rect.y + 52f * skala, rect.width, 22f * skala),
            nama, gayaNama, skala);
        gayaStatus.normal.textColor = parry
            ? new Color(1f, 0.88f, 0.57f)
            : aktif ? leafColor : new Color(0.72f, 0.78f, 0.67f);
        LabelWithShadow(new Rect(rect.x, rect.y + 76f * skala, rect.width, 15f * skala),
            status, gayaStatus, skala);
    }

    private static void Kotak(Rect rect, Color warna)
    {
        Color warnaSebelumnya = GUI.color;
        GUI.color = warna;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = warnaSebelumnya;
    }

    private static void LabelWithShadow(Rect rect, string text, GUIStyle style, float skala)
    {
        Color sebelumnya = GUI.color;
        GUI.color = new Color(0.015f, 0.025f, 0.018f, 0.8f);
        GUI.Label(new Rect(rect.x, rect.y + skala, rect.width, rect.height), text, style);
        GUI.color = Color.white;
        GUI.Label(rect, text, style);
        GUI.color = sebelumnya;
    }

    public static void DrawLeaf(Rect rect, Color warna, float rotasi)
    {
        if (teksturDaun == null)
        {
            const int lebar = 96;
            const int tinggi = 56;
            teksturDaun = new Texture2D(lebar, tinggi, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Color[] piksel = new Color[lebar * tinggi];
            for (int y = 0; y < tinggi; y++)
            for (int x = 0; x < lebar; x++)
            {
                float t = x / (lebar - 1f);
                float ny = y / (tinggi - 1f) * 2f - 1f;
                float tebalDaun = 0.5f * Mathf.Pow(Mathf.Sin(Mathf.PI * t), 0.78f);
                float tepi = tebalDaun - Mathf.Abs(ny);
                float alpha = Mathf.SmoothStep(0f, 1f, tepi * tinggi + 0.5f);
                piksel[y * lebar + x] = new Color(1f, 1f, 1f, alpha);
            }

            teksturDaun.SetPixels(piksel);
            teksturDaun.Apply();
        }

        Matrix4x4 matrixSebelumnya = GUI.matrix;
        Color warnaSebelumnya = GUI.color;
        GUIUtility.RotateAroundPivot(rotasi, rect.center);
        GUI.color = warna;
        GUI.DrawTexture(rect, teksturDaun);
        GUI.color = new Color(warna.r * 0.58f, warna.g * 0.58f, warna.b * 0.58f, warna.a * 0.75f);
        GUI.DrawTexture(new Rect(rect.x + rect.width * 0.13f, rect.center.y - rect.height * 0.018f,
            rect.width * 0.74f, Mathf.Max(1f, rect.height * 0.035f)), Texture2D.whiteTexture);
        GUI.color = warnaSebelumnya;
        GUI.matrix = matrixSebelumnya;
    }

    private static void SiapkanGaya(float skala)
    {
        if (gayaTombol == null)
        {
            gayaTombol = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold
            };
            gayaNama = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                clipping = TextClipping.Clip
            };
            gayaStatus = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                clipping = TextClipping.Clip
            };
            gayaTombol.normal.textColor = Color.white;
            gayaNama.normal.textColor = new Color(0.95f, 0.94f, 0.84f);
            gayaStatus.normal.textColor = new Color(0.72f, 0.78f, 0.67f);
        }

        gayaTombol.fontSize = Mathf.RoundToInt(16f * skala);
        gayaNama.fontSize = Mathf.RoundToInt(14f * skala);
        gayaStatus.fontSize = Mathf.RoundToInt(9f * skala);
    }
}
