using UnityEngine;

/// <summary>
/// LEVEL 1 - PUSH.
/// Tahan E di dekat objek Pushable: bergerak maju untuk mendorong, mundur untuk menarik.
/// Dragon mengambil kepemilikan (ownership) objek lebih dulu agar fisika dijalankan di client Dragon,
/// lalu PhotonRigidbodyView menyebarkan posisinya ke pemain lain.
/// </summary>
[RequireComponent(typeof(PlayerController))]
public class DragonPushSkill : DragonSkillBase
{
    public override DragonSkillType Tipe => DragonSkillType.Push;

    [SerializeField] private string tagPushable = "Pushable";
    [SerializeField] private float jangkauan = 1.2f;
    [SerializeField, Min(0f)] private float jangkauanPertahankanTarik = 4f;
    [Tooltip("Newton. Kira-kira massa objek x percepatan yang diinginkan.")]
    [SerializeField] private float gayaDorong = 600f;
    [SerializeField] private float kecepatanMaks = 2.5f;
    [SerializeField] private float gayaTarik = 500f;
    [SerializeField, Range(0.1f, 1f)] private float pengaliKecepatanSaatManipulasi = 0.5f;

    private PlayerController pemain;
    private PushableObject target;
    private float arahDorong;
    private bool mendorong;
    private bool menarik;
    private bool aksiAktif;
    private bool arahTarikAktif;
    private bool sudahPeringatan;
    private bool sudahPeringatanKendali;
    private bool sudahLogGaya;
    private float waktuMulaiTarget;

    private void Awake()
    {
        pemain = GetComponent<PlayerController>();
    }

    public override void OnUpdateSkill()
    {
        PushableObject kandidat = null;
        bool dorongKandidat = false;
        bool tarikKandidat = false;
        bool aksiDitekan = Masukan.Ditahan;

        if (aksiDitekan)
        {
            bool ditemukan = Fisik.TryCariTerdekat(tagPushable, jangkauan, out Collider kol);
            if (ditemukan)
            {
                kandidat = kol.GetComponentInParent<PushableObject>();

                if (kandidat == null)
                    PeringatanSekali(kol);
            }
            else if (menarik &&
                     target != null &&
                     Vector3.Distance(target.Body.position, transform.position) <= jangkauanPertahankanTarik)
            {
                kandidat = target;
            }

            if (kandidat != null)
            {
                float arahKeObjek = Mathf.Sign(kandidat.transform.position.x - transform.position.x);
                pemain.AturArahHadap(arahKeObjek);
                dorongKandidat = Masukan.Horizontal == arahKeObjek;
                tarikKandidat = Masukan.Horizontal == -arahKeObjek;
                if (!dorongKandidat && !tarikKandidat)
                    kandidat = null;
            }
        }

        if (target != kandidat && target != null)
        {
            DragonDebug.Log("Push berhenti");
            target.LepasKendali();
        }
        if (target != kandidat)
        {
            sudahPeringatanKendali = false;
            sudahLogGaya = false;
            waktuMulaiTarget = Time.time;
        }

        bool mulaiBaru = target == null && kandidat != null;
        target = kandidat;
        arahDorong = Masukan.Horizontal;
        menarik = target != null && tarikKandidat;
        mendorong = target != null && dorongKandidat;

        if (target != null)
        {
            if (mulaiBaru)
                DragonDebug.Log(menarik
                    ? $"Tarik mulai pada '{target.name}'"
                    : $"Push mulai pada '{target.name}'");
            target.AmbilKendali();
        }
        pemain.KunciArahHadap = aksiDitekan;
        SetMendorong(mendorong || menarik, menarik);
        pemain.PengaliKecepatanGerak = mendorong || menarik
            ? pengaliKecepatanSaatManipulasi
            : 1f;
    }

    public override void OnFixedUpdateSkill()
    {
        if ((!mendorong && !menarik) || target == null)
        {
            sudahLogGaya = false;
            return;
        }

        if (!target.AdaKendali)
        {
            if (!sudahPeringatanKendali)
            {
                DragonDebug.Peringatan(
                    $"Tarikan tertahan: '{target.name}' belum dimiliki Dragon; " +
                    $"kinematic={target.Body.isKinematic}, ownerActor={target.GetComponent<Photon.Pun.PhotonView>().OwnerActorNr}",
                    target);
                sudahPeringatanKendali = true;
            }
            return;
        }

        if (sudahPeringatanKendali)
            DragonDebug.Log($"Ownership '{target.name}' berhasil; kinematic={target.Body.isKinematic}", target);
        sudahPeringatanKendali = false;

        if (!sudahLogGaya && Time.time - waktuMulaiTarget >= 0.25f)
        {
            DragonDebug.Log(
                $"Hasil gaya {(menarik ? "tarik" : "dorong")} '{target.name}': " +
                $"arahX={(menarik ? -pemain.ArahHadap : arahDorong):F0}, kinematic={target.Body.isKinematic}, " +
                $"constraints={target.Body.constraints}, massa={target.Body.mass}, " +
                $"posX={target.Body.position.x:F2}, velocityX={target.Body.linearVelocity.x:F2}",
                target);
            sudahLogGaya = true;
        }

        if (menarik)
            Fisik.TarikTarget(
                target.Body,
                -pemain.ArahHadap,
                gayaTarik,
                kecepatanMaks * pengaliKecepatanSaatManipulasi);
        else
            Fisik.DorongTarget(target.Body, arahDorong, gayaDorong, kecepatanMaks);
    }

    public override void OnKeluar()
    {
        pemain.KunciArahHadap = false;
        pemain.PengaliKecepatanGerak = 1f;
        if (target != null) target.LepasKendali();
        target = null;
        SetMendorong(false, false);
    }

    private void SetMendorong(bool nilai, bool tarik)
    {
        if (aksiAktif != nilai)
        {
            aksiAktif = nilai;
            Jaringan.KirimSkillAktif(Tipe, nilai);
        }

        bool tarikAktif = nilai && tarik;
        if (arahTarikAktif == tarikAktif) return;

        arahTarikAktif = tarikAktif;
        Jaringan.KirimModeTarik(tarikAktif);
    }

    private void PeringatanSekali(Collider kol)
    {
        if (sudahPeringatan) return;
        sudahPeringatan = true;
        Debug.LogWarning($"'{kol.name}' bertag {tagPushable} tetapi tidak punya komponen PushableObject.", kol);
    }
}
