using System.Collections;
using UnityEngine;

public class CameraIkut : MonoBehaviour
{
    private static Transform target;

    [SerializeField] private float tinggiOffset = 2f;
    [SerializeField, Min(0f)] private float penurunanTinggiKamera = 0.5f;
    [SerializeField] private float halus = 6f;
    [SerializeField] private float sudutTurun;
    [SerializeField, Min(0.1f)] private float durasiIntro = 6f;
    [SerializeField, Min(0.1f)] private float durasiKembaliIntro = 1.2f;
    [SerializeField, Min(0.1f)] private float durasiSorotGerbang = 0.6f;
    [SerializeField, Min(0f)] private float durasiTahanGerbang = 1.2f;
    [SerializeField, Min(0f)] private float offsetHorizontalIntro = 3f;
    [SerializeField, Min(0f)] private float tinggiFokusPemain = 1f;
    [SerializeField, Min(0.1f)] private float jarakGerbang = 7f;
    [SerializeField, Min(0f)] private float offsetSampingGerbang = 4f;
    [SerializeField] private float tinggiKameraGerbang = 2.5f;
    [SerializeField] private float tinggiFokusGerbang = 1f;

    private bool sedangCutscene;
    private bool inputDikunciSebelumnya;
    private Transform gerbangMenungguCutscene;
    public static void Daftar(Transform t)
    {
        target = t;
    }

    public static void Hapus(Transform t)
    {
        if (target == t)
            target = null;
    }

    private float posisiZ;
    private Vector3 posisiAwalKamera;
    private Quaternion rotasiFollow;

    private void Awake()
    {
        posisiZ = transform.position.z;
        posisiAwalKamera = transform.position;
        rotasiFollow = Quaternion.Euler(sudutTurun, 0f, 0f);
    }

    private IEnumerator Start()
    {
        GameObject home = GameObject.Find("Home");
        if (home == null)
            yield break;

        inputDikunciSebelumnya = PlayerController.InputDikunci;
        PlayerController.InputDikunci = true;
        sedangCutscene = true;

        float waktuTunggu = 10f;
        while ((target == null || target.gameObject.scene != gameObject.scene) && waktuTunggu > 0f)
        {
            waktuTunggu -= Time.unscaledDeltaTime;
            yield return null;
        }

        if (target == null || target.gameObject.scene != gameObject.scene)
        {
            Debug.LogWarning("Cutscene awal dilewati karena player lokal belum terdaftar.", this);
            ScreenTransition.IntroSelesai();
            SelesaikanCutscene();
            yield break;
        }

        Quaternion arahMinusX = Quaternion.LookRotation(Vector3.left, Vector3.up);
        Vector3 posisiHome = new Vector3(
            home.transform.position.x,
            home.transform.position.y,
            target.position.z
        );
        transform.SetPositionAndRotation(posisiHome, arahMinusX);

        Vector3 posisiAkhirIntro = new Vector3(
            target.position.x - offsetHorizontalIntro,
            target.position.y + tinggiOffset - penurunanTinggiKamera,
            target.position.z
        );
        yield return GerakkanKamera(posisiAkhirIntro, arahMinusX, durasiIntro);

        if (target != null)
        {
            Quaternion arahPlayer = Quaternion.LookRotation(
                target.position + Vector3.up * tinggiFokusPemain - transform.position,
                Vector3.up
            );
            yield return GerakkanKamera(transform.position, arahPlayer, durasiSorotGerbang);
        }

        yield return GerakkanKamera(posisiAwalKamera, rotasiFollow, durasiKembaliIntro);
        ScreenTransition.IntroSelesai();
        SelesaikanCutscene();
    }

    private void LateUpdate()
    {
        if (target == null || sedangCutscene)
            return;

        transform.position = Vector3.Lerp(
            transform.position,
            PosisiIkut(target),
            halus * Time.deltaTime
        );
        transform.rotation = Quaternion.Euler(sudutTurun, 0f, 0f);
    }

    public void MulaiCutsceneGerbang(Transform gerbang)
    {
        if (gerbang == null)
            return;

        if (sedangCutscene)
        {
            gerbangMenungguCutscene = gerbang;
            return;
        }

        inputDikunciSebelumnya = PlayerController.InputDikunci;
        PlayerController.InputDikunci = true;
        sedangCutscene = true;
        StartCoroutine(CutsceneGerbang(gerbang));
    }

    private IEnumerator CutsceneGerbang(Transform gerbang)
    {
        Vector3 posisiSebelum = transform.position;
        Quaternion rotasiSebelum = transform.rotation;
        Vector3 posisiSorot = gerbang.position
            + Vector3.left * offsetSampingGerbang
            + Vector3.back * jarakGerbang
            + Vector3.up * tinggiKameraGerbang;
        Vector3 titikFokus = gerbang.position + Vector3.up * tinggiFokusGerbang;
        Quaternion rotasiSorot = Quaternion.LookRotation(titikFokus - posisiSorot, Vector3.up);

        yield return GerakkanKamera(posisiSorot, rotasiSorot, durasiSorotGerbang);
        yield return TungguRealtime(durasiTahanGerbang);
        yield return GerakkanKamera(posisiSebelum, rotasiSebelum, durasiSorotGerbang);
        SelesaikanCutscene();
    }

    private IEnumerator GerakkanKamera(Vector3 posisiTujuan, Quaternion rotasiTujuan, float durasi)
    {
        Vector3 posisiAwal = transform.position;
        Quaternion rotasiAwal = transform.rotation;
        float waktu = 0f;
        float durasiAman = Mathf.Max(0.01f, durasi);

        while (waktu < durasiAman)
        {
            waktu = Mathf.Min(waktu + Time.unscaledDeltaTime, durasiAman);
            float t = Mathf.SmoothStep(0f, 1f, waktu / durasiAman);
            transform.SetPositionAndRotation(
                Vector3.Lerp(posisiAwal, posisiTujuan, t),
                Quaternion.Slerp(rotasiAwal, rotasiTujuan, t)
            );
            yield return null;
        }

        transform.SetPositionAndRotation(posisiTujuan, rotasiTujuan);
    }

    private static IEnumerator TungguRealtime(float durasi)
    {
        float sisa = durasi;
        while (sisa > 0f)
        {
            sisa -= Time.unscaledDeltaTime;
            yield return null;
        }
    }

    private Vector3 PosisiIkut(Transform pemain)
    {
        return new Vector3(
            pemain.position.x,
            pemain.position.y + tinggiOffset - penurunanTinggiKamera,
            posisiZ
        );
    }

    private void SelesaikanCutscene()
    {
        sedangCutscene = false;
        PlayerController.InputDikunci = inputDikunciSebelumnya;

        if (gerbangMenungguCutscene != null)
        {
            Transform gerbang = gerbangMenungguCutscene;
            gerbangMenungguCutscene = null;
            MulaiCutsceneGerbang(gerbang);
        }
    }

    private void OnDisable()
    {
        if (!sedangCutscene)
            return;

        sedangCutscene = false;
        PlayerController.InputDikunci = inputDikunciSebelumnya;
    }
}