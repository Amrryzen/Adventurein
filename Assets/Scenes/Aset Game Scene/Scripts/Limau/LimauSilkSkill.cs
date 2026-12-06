using UnityEngine;

/// <summary>
/// LEVEL 3 - GRAPPLING SILK.
/// Tekan C untuk menembak sutra ke arah bidik. Tahan klik kanan untuk membidik dengan mouse.
///  - Mengenai objek bertag "GrapplePoint": Limau otomatis ditarik ke titik tersebut.
///  - Mengenai teman (komponen TargetSutra): teman DITARIK ke Limau (fisikanya dijalankan
///    di client teman, dipicu lewat RPC).
/// Tekan C lagi atau Lompat untuk melepas.
/// </summary>
public class LimauSilkSkill : LimauSkillBase
{
    public override LimauSkillType Tipe => LimauSkillType.GrapplingSilk;

    [Header("Umum")]
    [SerializeField] private float cooldownTembak = 0.4f;
    [SerializeField] private bool lepasDenganLompat = true;

    [Header("Menarik Dragon")]
    [SerializeField] private float kecepatanTarik = 6f;
    [Tooltip("Sutra otomatis lepas saat Dragon sudah sedekat ini.")]
    [SerializeField] private float jarakSelesaiTarik = 1.5f;
    [Tooltip("Batas waktu tarikan sebelum sutra dilepas otomatis.")]
    [SerializeField] private float waktuMaksTarik = 5f;

    [Header("Tarik Limau ke titik")]
    [SerializeField, Min(0.1f)] private float kecepatanTarikLimau = 9f;
    [SerializeField, Min(0.1f)] private float jarakBerhentiDariTitik = 0.35f;

    private bool terpasang;
    private bool menarikTeman;
    private bool menarikLimauKeTitik;
    private Transform temanTransform;
    private TargetSutra jangkar;
    private bool adaJangkar;
    private float waktuPasang;
    private float cooldownSelesai;

    public override void OnUpdateSkill()
    {
        if (terpasang)
        {
            bool lepas = Masukan.DitekanGrapplingSilk ||
                         (lepasDenganLompat && Masukan.LompatDitekan);

            // Jangkar (Dragon Steel Skin) melepas kekokohannya / hilang -> Limau ikut lepas.
            if (adaJangkar && (jangkar == null || !jangkar.SedangKokoh))
                lepas = true;

            // Tarikan selesai: teman sudah dekat / hilang / kelamaan.
            if (menarikTeman &&
                (temanTransform == null ||
                 Vector3.Distance(Sutra.AsalSutra, temanTransform.position) <= jarakSelesaiTarik ||
                 Time.time - waktuPasang > waktuMaksTarik))
                lepas = true;

            if (menarikLimauKeTitik && Time.time - waktuPasang > waktuMaksTarik)
                lepas = true;

            if (lepas) Lepas();
            return;
        }

        if (!Masukan.DitekanGrapplingSilk || Time.time < cooldownSelesai) return;

        Vector2 arah = Masukan.HitungArahBidik(Sutra.AsalSutra);
        if (!Sutra.TryBidik(arah, out LimauSilkHandler.HasilBidik hasil))
        {
            cooldownSelesai = Time.time + cooldownTembak;
            Debug.Log("[Limau] Sutra meleset: tidak ada titik gantung/teman di arah bidik.", this);
            return;
        }

        Pasang(hasil);
    }

    public override void OnFixedUpdateSkill()
    {
        if (menarikLimauKeTitik &&
            Sutra.UpdateTarikanKeTitik(kecepatanTarikLimau, jarakBerhentiDariTitik))
            Lepas();
    }

    public override void OnKeluar()
    {
        if (terpasang) Lepas();
        Sutra.SetKontrolFisika(false);
    }

    private void Pasang(LimauSilkHandler.HasilBidik hasil)
    {
        terpasang = true;
        waktuPasang = Time.time;
        menarikTeman = hasil.teman != null;
        menarikLimauKeTitik = !menarikTeman;
        temanTransform = menarikTeman ? hasil.teman.TitikTambat : null;
        jangkar = hasil.jangkar;
        adaJangkar = jangkar != null;

        if (menarikLimauKeTitik)
            Sutra.MulaiTarikanKeTitik(hasil.titik);

        Jaringan.KirimSutraTerpasang(
            hasil.titik,
            menarikTeman ? hasil.teman.photonView : null,
            menarikTeman ? kecepatanTarik : 0f);
    }

    private void Lepas()
    {
        terpasang = false;
        menarikTeman = false;
        menarikLimauKeTitik = false;
        temanTransform = null;
        jangkar = null;
        adaJangkar = false;
        cooldownSelesai = Time.time + cooldownTembak;

        Sutra.HentikanTarikanKeTitik();
        Jaringan.KirimSutraLepas();
    }
}