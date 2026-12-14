using System;
using System.Collections;
using System.Collections.Generic;
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class ScreenTransition : MonoBehaviour, IOnEventCallback
{
    private const byte EventIrisTutup = 191;

    [Header("Iris")]
    [SerializeField, Min(0f)] private float durasiTahanTutup = 2f;
    [SerializeField, Min(0.01f)] private float durasiTutup = 0.8f;
    [SerializeField, Range(0.01f, 1f)] private float radiusAwalTutup = 0.5f;
    [SerializeField, Min(0.01f)] private float durasiBuka = 0.4f;
    [SerializeField] private Vector2 pusatIris = new Vector2(0.5f, 0.5f);

    [Header("Letterbox")]
    [SerializeField] private List<string> sceneDenganIntro = new List<string> { "Stage1", "Stage3" };
    [SerializeField, Min(0.1f)] private float rasioLetterbox = 2.39f;
    [SerializeField, Min(0f)] private float durasiLetterboxMasuk = 1f;
    [SerializeField, Min(0f)] private float durasiLetterboxKeluar = 0.6f;

    public static event Action SetelahIrisTutup;
    public static event Action SetelahIrisBuka;

    private enum ModeMuat
    {
        TidakAda,
        Lokal,
        PhotonMaster
    }

    private static ScreenTransition instance;

    private Canvas canvas;
    private Image gambarIris;
    private Image barAtas;
    private Image barBawah;
    private Material materialIris;
    private Coroutine coroutineIris;
    private Coroutine coroutineLetterbox;
    private ModeMuat modeMuat;
    private string sceneTujuan;
    private string sceneAktif;
    private bool sceneLoadedDiproses;
    private bool transisiBerjalan;
    private bool menungguIntroSelesai;
    private bool introSelesaiDiminta;
    private bool keluarLetterboxDimulai;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void BuatOtomatis()
    {
        PastikanInstance();
    }

    private static ScreenTransition PastikanInstance()
    {
        if (instance != null)
            return instance;

        instance = FindFirstObjectByType<ScreenTransition>();
        if (instance != null)
            return instance;

        GameObject objek = new GameObject(nameof(ScreenTransition));
        return instance = objek.AddComponent<ScreenTransition>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        if (transform.parent != null)
            transform.SetParent(null, true);
        DontDestroyOnLoad(gameObject);

        PhotonNetwork.AutomaticallySyncScene = true;
        PlayerController.InputDikunci = true;
        BuatCanvas();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += SaatSceneDimuat;
        PhotonNetwork.AddCallbackTarget(this);
    }

    private void Start()
    {
        StartCoroutine(BukaSceneAwal());
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= SaatSceneDimuat;
        PhotonNetwork.RemoveCallbackTarget(this);
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
        if (materialIris != null)
            Destroy(materialIris);
    }

    private IEnumerator BukaSceneAwal()
    {
        yield return null;
        if (!sceneLoadedDiproses)
            SaatSceneDimuat(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private void BuatCanvas()
    {
        GameObject objekCanvas = new GameObject("Canvas Screen Transition", typeof(RectTransform), typeof(Canvas));
        objekCanvas.transform.SetParent(transform, false);
        canvas = objekCanvas.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 999;

        Shader shader = Shader.Find("UI/IrisUI");
        if (shader == null)
        {
            Debug.LogError("Shader UI/IrisUI tidak ditemukan. Tambahkan IrisUI ke Always Included Shaders.", this);
        }
        else
        {
            materialIris = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            materialIris.SetFloat("_Radius", 0f);
            materialIris.SetVector("_Center", new Vector4(pusatIris.x, pusatIris.y, 0f, 0f));
        }

        gambarIris = BuatGambar("Iris", objekCanvas.transform);
        gambarIris.color = Color.black;
        gambarIris.material = materialIris;

        barAtas = BuatGambar("Letterbox Atas", objekCanvas.transform);
        barBawah = BuatGambar("Letterbox Bawah", objekCanvas.transform);
        barAtas.color = Color.black;
        barBawah.color = Color.black;
        AturAnchorBar(barAtas.rectTransform, true);
        AturAnchorBar(barBawah.rectTransform, false);
        barAtas.gameObject.SetActive(false);
        barBawah.gameObject.SetActive(false);
    }

    private static Image BuatGambar(string nama, Transform induk)
    {
        GameObject objek = new GameObject(nama, typeof(RectTransform), typeof(Image));
        objek.transform.SetParent(induk, false);

        RectTransform rect = objek.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image gambar = objek.GetComponent<Image>();
        gambar.raycastTarget = false;
        return gambar;
    }

    private static void AturAnchorBar(RectTransform rect, bool atas)
    {
        rect.anchorMin = atas ? new Vector2(0f, 1f) : Vector2.zero;
        rect.anchorMax = atas ? Vector2.one : new Vector2(1f, 0f);
        rect.pivot = atas ? new Vector2(0.5f, 1f) : new Vector2(0.5f, 0f);
        rect.sizeDelta = Vector2.zero;
    }

    public static void LoadScene(string namaScene)
    {
        ScreenTransition transisi = PastikanInstance();
        if (string.IsNullOrWhiteSpace(namaScene))
        {
            Debug.LogError("Nama scene untuk transisi tidak boleh kosong.");
            return;
        }
        if (transisi.transisiBerjalan)
        {
            Debug.LogWarning("Transisi scene sedang berjalan; permintaan baru diabaikan.");
            return;
        }

        if (PhotonNetwork.InRoom)
        {
            if (!PhotonNetwork.IsMasterClient)
            {
                Debug.LogError("ScreenTransition.LoadScene di room hanya boleh dipanggil master client.");
                return;
            }
            if (!PhotonNetwork.AutomaticallySyncScene)
            {
                Debug.LogError("PhotonNetwork.AutomaticallySyncScene harus true untuk transisi scene.");
                return;
            }

            RaiseEventOptions opsi = new RaiseEventOptions { Receivers = ReceiverGroup.Others };
            if (!PhotonNetwork.RaiseEvent(EventIrisTutup, null, opsi, SendOptions.SendReliable))
            {
                Debug.LogError("Gagal mengirim event IrisTutup ke client Photon.");
                return;
            }

            transisi.modeMuat = ModeMuat.PhotonMaster;
        }
        else
        {
            transisi.modeMuat = ModeMuat.Lokal;
        }

        transisi.sceneTujuan = namaScene;
        transisi.KunciInput();
        transisi.MulaiIrisTutup();
    }

    public static void IrisTutup()
    {
        ScreenTransition transisi = PastikanInstance();
        if (transisi.transisiBerjalan)
            return;

        transisi.modeMuat = ModeMuat.TidakAda;
        transisi.sceneTujuan = null;
        transisi.KunciInput();
        transisi.MulaiIrisTutup();
    }

    public static void IrisBuka()
    {
        ScreenTransition transisi = PastikanInstance();
        transisi.MulaiIrisBuka(SceneManager.GetActiveScene().name);
    }

    public static void LetterboxMasuk(float rasioTarget = 2.39f, float durasi = 1f)
    {
        PastikanInstance().MulaiLetterbox(true, rasioTarget, durasi, false);
    }

    public static void LetterboxKeluar(float durasi = 0.6f)
    {
        PastikanInstance().MulaiLetterbox(false, 2.39f, durasi, false);
    }

    public static void IntroSelesai()
    {
        if (instance == null || !instance.AdaIntro(instance.sceneAktif))
            return;

        instance.introSelesaiDiminta = true;
        if (instance.menungguIntroSelesai && !instance.keluarLetterboxDimulai)
            instance.MulaiLetterbox(false, instance.rasioLetterbox, instance.durasiLetterboxKeluar, true);
    }

    private void MulaiIrisTutup()
    {
        HentikanIrisAktif();
        transisiBerjalan = true;
        gambarIris.gameObject.SetActive(true);
        AturRadius(Mathf.Clamp01(radiusAwalTutup));
        coroutineIris = StartCoroutine(AnimasiTutup());
    }

    private IEnumerator AnimasiTutup()
    {
        yield return TungguRealtime(durasiTahanTutup);
        yield return AnimasiRadius(radiusAwalTutup, 0f, durasiTutup);
        AturRadius(0f);
        coroutineIris = null;
        SetelahIrisTutup?.Invoke();

        if (modeMuat == ModeMuat.Lokal)
        {
            modeMuat = ModeMuat.TidakAda;
            SceneManager.LoadScene(sceneTujuan);
        }
        else if (modeMuat == ModeMuat.PhotonMaster)
        {
            modeMuat = ModeMuat.TidakAda;
            PhotonNetwork.LoadLevel(sceneTujuan);
        }
    }

    private IEnumerator AnimasiRadius(float dari, float ke, float durasi)
    {
        float waktu = 0f;
        float durasiAman = Mathf.Max(0.01f, durasi);
        while (waktu < durasiAman)
        {
            waktu = Mathf.Min(waktu + Time.unscaledDeltaTime, durasiAman);
            float t = Mathf.SmoothStep(0f, 1f, waktu / durasiAman);
            AturRadius(Mathf.Lerp(dari, ke, t));
            yield return null;
        }
        AturRadius(ke);
    }

    private void MulaiIrisBuka(string namaScene)
    {
        HentikanIrisAktif();
        sceneAktif = namaScene;
        transisiBerjalan = true;
        KunciInput();
        gambarIris.gameObject.SetActive(true);
        AturRadius(0f);
        coroutineIris = StartCoroutine(AnimasiBuka(namaScene));
    }

    private IEnumerator AnimasiBuka(string namaScene)
    {
        yield return AnimasiRadius(0f, 1f, durasiBuka);
        AturRadius(1f);
        gambarIris.gameObject.SetActive(false);
        coroutineIris = null;
        SetelahIrisBuka?.Invoke();

        if (AdaIntro(namaScene))
        {
            menungguIntroSelesai = true;
            if (introSelesaiDiminta)
                MulaiLetterbox(false, rasioLetterbox, durasiLetterboxKeluar, true);
            else
                MulaiLetterbox(true, rasioLetterbox, durasiLetterboxMasuk, false);
        }
        else
        {
            transisiBerjalan = false;
            PlayerController.InputDikunci = false;
        }
    }

    private void SaatSceneDimuat(Scene scene, LoadSceneMode mode)
    {
        sceneLoadedDiproses = true;
        sceneTujuan = null;
        modeMuat = ModeMuat.TidakAda;
        introSelesaiDiminta = false;
        menungguIntroSelesai = false;
        keluarLetterboxDimulai = false;

        HentikanIrisAktif();
        HentikanLetterboxAktif();
        SembunyikanLetterbox();
        MulaiIrisBuka(scene.name);
    }

    public void OnEvent(EventData photonEvent)
    {
        if (photonEvent.Code != EventIrisTutup || !PhotonNetwork.InRoom || PhotonNetwork.IsMasterClient)
            return;

        modeMuat = ModeMuat.TidakAda;
        sceneTujuan = null;
        KunciInput();
        MulaiIrisTutup();
    }

    private void MulaiLetterbox(bool masuk, float rasio, float durasi, bool bukaInput)
    {
        HentikanLetterboxAktif();
        if (masuk)
        {
            barAtas.gameObject.SetActive(true);
            barBawah.gameObject.SetActive(true);
        }

        coroutineLetterbox = StartCoroutine(AnimasiLetterbox(masuk, rasio, durasi, bukaInput));
    }

    private IEnumerator AnimasiLetterbox(bool masuk, float rasio, float durasi, bool bukaInput)
    {
        RectTransform atas = barAtas.rectTransform;
        RectTransform bawah = barBawah.rectTransform;
        float waktu = 0f;
        float durasiAman = Mathf.Max(0.01f, durasi);
        float tinggi = TinggiBar(rasio);

        if (masuk)
        {
            atas.anchoredPosition = new Vector2(0f, tinggi);
            bawah.anchoredPosition = new Vector2(0f, -tinggi);
        }
        else if (!barAtas.gameObject.activeSelf)
        {
            coroutineLetterbox = null;
            if (bukaInput)
                SelesaikanIntro();
            yield break;
        }

        Vector2 posisiAtasAwal = atas.anchoredPosition;
        Vector2 posisiBawahAwal = bawah.anchoredPosition;
        while (waktu < durasiAman)
        {
            waktu = Mathf.Min(waktu + Time.unscaledDeltaTime, durasiAman);
            float t = Mathf.SmoothStep(0f, 1f, waktu / durasiAman);
            tinggi = TinggiBar(rasio);
            atas.sizeDelta = new Vector2(0f, tinggi);
            bawah.sizeDelta = new Vector2(0f, tinggi);

            float yAtasAkhir = masuk ? 0f : tinggi;
            float yBawahAkhir = masuk ? 0f : -tinggi;
            atas.anchoredPosition = new Vector2(0f, Mathf.Lerp(posisiAtasAwal.y, yAtasAkhir, t));
            bawah.anchoredPosition = new Vector2(0f, Mathf.Lerp(posisiBawahAwal.y, yBawahAkhir, t));
            yield return null;
        }

        if (masuk)
        {
            atas.anchoredPosition = Vector2.zero;
            bawah.anchoredPosition = Vector2.zero;
        }
        else
        {
            SembunyikanLetterbox();
        }

        coroutineLetterbox = null;
        if (bukaInput)
            SelesaikanIntro();
    }

    private float TinggiBar(float rasioTarget)
    {
        float rasio = rasioTarget > 0f ? rasioTarget : 2.39f;
        return Mathf.Max(0f, (Screen.height - Screen.width / rasio) * 0.5f);
    }

    private void SembunyikanLetterbox()
    {
        barAtas.gameObject.SetActive(false);
        barBawah.gameObject.SetActive(false);
        barAtas.rectTransform.anchoredPosition = Vector2.zero;
        barBawah.rectTransform.anchoredPosition = Vector2.zero;
    }

    private void SelesaikanIntro()
    {
        menungguIntroSelesai = false;
        introSelesaiDiminta = false;
        keluarLetterboxDimulai = false;
        transisiBerjalan = false;
        PlayerController.InputDikunci = false;
    }

    private bool AdaIntro(string namaScene)
    {
        return sceneDenganIntro != null && sceneDenganIntro.Contains(namaScene);
    }

    private void KunciInput()
    {
        PlayerController.InputDikunci = true;
    }

    private void AturRadius(float radius)
    {
        if (materialIris != null)
            materialIris.SetFloat("_Radius", radius);
    }

    private void HentikanIrisAktif()
    {
        if (coroutineIris == null)
            return;
        StopCoroutine(coroutineIris);
        coroutineIris = null;
    }

    private void HentikanLetterboxAktif()
    {
        if (coroutineLetterbox == null)
            return;
        StopCoroutine(coroutineLetterbox);
        coroutineLetterbox = null;
    }

    private static IEnumerator TungguRealtime(float durasi)
    {
        float waktu = 0f;
        while (waktu < durasi)
        {
            waktu += Time.unscaledDeltaTime;
            yield return null;
        }
    }
}
