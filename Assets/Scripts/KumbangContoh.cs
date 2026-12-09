using System.Collections.Generic;
using UnityEngine;

public class KumbangContoh : EnemyAIBase
{
    private const float TinggiRaycastGround = 50f;
    private const float JarakRaycastGround = 100f;
    private const float ToleransiWallX = 0.25f;
    private const float ToleransiWallY = 0.5f;
    private const float BatasSnapGround = 2f;
    private const float BatasSnapWaypoint = 3f;

    [SerializeField] private float kecepatanPatroli = 1.5f;
    [SerializeField] private float kecepatanKabur = 3.5f;
    [SerializeField, Min(0f)] private float durasiKaburMinimal = 2f;
    [SerializeField] private float tinggiPatroli = 3f;
    [SerializeField] private float lebarPatroli = 3f;
    [SerializeField, Min(0f)] private float jarakAmanDariGround = 0.03f;
    [SerializeField] private Transform[] waypointPatroli;
    [SerializeField] private Renderer[] wallCrawl;

    private Vector3[] waypoint = new Vector3[6];
    private int waypointAktif;
    private float mulaiJalanPukul;
    private float kaburSampai;
    private int layerGroundMask;
    private float offsetPivotGround;

    protected override void Awake()
    {
        base.Awake();
        Collider colliderKumbang = GetComponent<Collider>();
        offsetPivotGround = colliderKumbang != null
            ? Mathf.Max(0f, transform.position.y - colliderKumbang.bounds.min.y)
            : 0f;
        SiapkanWallCrawl();

        int layerGround = LayerMask.NameToLayer("Ground");
        if (layerGround < 0)
        {
            Debug.LogError("Layer 'Ground' tidak ditemukan; kumbang tidak dapat mengikuti permukaan.", this);
            return;
        }

        layerGroundMask = 1 << layerGround;
    }

    protected override bool MencariPlayer
    {
        get { return !SedangKabur(); }
    }

    protected override void AturArahGerak(Vector3 arah)
    {
        if (arah.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        Vector3 arahNormal = arah.normalized;
        Vector3 atas = Vector3.up;
        if (Mathf.Abs(Vector3.Dot(arahNormal, atas)) > 0.99f ||
            (SedangMelewatiWall(transform.position) && Mathf.Abs(arahNormal.y) > Mathf.Abs(arahNormal.x)))
        {
            atas = Vector3.back;
        }

        transform.rotation = Quaternion.LookRotation(arahNormal, atas);
    }

    protected override void OnAIStarted()
    {
        Vector3 bawah = PosisiAwal;
        Vector3 atas = bawah + Vector3.up * tinggiPatroli;
        waypoint = new[]
        {
            atas,
            atas + Vector3.right * lebarPatroli,
            atas,
            atas - Vector3.right * lebarPatroli,
            atas,
            bawah
        };
        waypointAktif = 0;
    }

    protected override void Patroli()
    {
        if (SedangKabur())
        {
            IkutiRute(kecepatanKabur, false);
            return;
        }

        if (Time.time < mulaiJalanPukul)
        {
            AturGerakan(AnimasiIdle);
            return;
        }

        IkutiRute(kecepatanPatroli, true);
    }

    private void LateUpdate()
    {
        if (!PunyaOtoritas ||
            SedangMelewatiWall(transform.position) ||
            !CobaPosisiDiAtasGround(transform.position, out Vector3 posisiGround))
        {
            return;
        }

        if (Mathf.Abs(posisiGround.y - transform.position.y) <= BatasSnapGround)
        {
            transform.position = posisiGround;
        }
    }

    private void IkutiRute(float kecepatan, bool jedaDiWaypoint)
    {
        if (waypointPatroli != null && waypointPatroli.Length > 0)
        {
            waypointAktif %= waypointPatroli.Length;
            for (int i = 0; i < waypointPatroli.Length; i++)
            {
                if (waypointPatroli[waypointAktif] != null)
                {
                    break;
                }

                waypointAktif = (waypointAktif + 1) % waypointPatroli.Length;
            }

            Transform waypointAktifTransform = waypointPatroli[waypointAktif];
            if (waypointAktifTransform != null)
            {
                Vector3 tujuan = waypointAktifTransform.position;
                if (!SedangMelewatiWall(tujuan) &&
                    CobaPosisiDiAtasGround(tujuan, out Vector3 tujuanGround) &&
                    Mathf.Abs(tujuanGround.y - tujuan.y) <= BatasSnapWaypoint)
                {
                    tujuan = tujuanGround;
                }

                Vector2 posisiXY = new Vector2(transform.position.x, transform.position.y);
                Vector2 tujuanXY = new Vector2(tujuan.x, tujuan.y);
                if (Vector2.Distance(posisiXY, tujuanXY) <= 0.08f)
                {
                    transform.position = new Vector3(tujuan.x, tujuan.y, transform.position.z);
                    AturGerakan(AnimasiIdle);
                    waypointAktif = (waypointAktif + 1) % waypointPatroli.Length;
                    if (jedaDiWaypoint)
                    {
                        mulaiJalanPukul = Time.time + Random.Range(2f, 3f);
                    }

                    return;
                }

                BergerakMenuju(tujuan, kecepatan);
                return;
            }
        }

        waypointAktif %= waypoint.Length;
        Vector3 waypointTujuan = waypoint[waypointAktif];
        if (!SedangMelewatiWall(waypointTujuan) &&
            CobaPosisiDiAtasGround(waypointTujuan, out Vector3 waypointGround) &&
            Mathf.Abs(waypointGround.y - waypointTujuan.y) <= BatasSnapWaypoint)
        {
            waypointTujuan = waypointGround;
        }

        if (Vector3.Distance(transform.position, waypointTujuan) <= 0.08f)
        {
            transform.position = waypointTujuan;
            AturGerakan(AnimasiIdle);
            waypointAktif = (waypointAktif + 1) % waypoint.Length;
            if (jedaDiWaypoint)
            {
                mulaiJalanPukul = Time.time + Random.Range(2f, 3f);
            }

            return;
        }

        BergerakMenuju(waypointTujuan, kecepatan);
    }

    private bool CobaPosisiDiAtasGround(Vector3 posisiSampel, out Vector3 posisiGround)
    {
        posisiGround = posisiSampel;
        if (layerGroundMask == 0)
        {
            return false;
        }

        Vector3 asalRaycast = new Vector3(
            posisiSampel.x,
            posisiSampel.y + TinggiRaycastGround,
            transform.position.z);
        if (!Physics.Raycast(
                asalRaycast,
                Vector3.down,
                out RaycastHit hit,
                JarakRaycastGround,
                layerGroundMask,
                QueryTriggerInteraction.Ignore))
        {
            return false;
        }

        posisiGround = new Vector3(
            posisiSampel.x,
            hit.point.y + offsetPivotGround + jarakAmanDariGround,
            transform.position.z);
        return true;
    }

    protected override void Kejar(Vector3 tujuan)
    {
        BergerakMenuju(tujuan, KecepatanKejar);
    }

    protected override int PilihAnimasiGerak(Vector3 arah)
    {
        if (SedangMelewatiWall(transform.position) || Mathf.Abs(arah.y) > Mathf.Abs(arah.x))
        {
            return AnimasiCrawl;
        }

        return AnimasiWalk;
    }

    private bool SedangKabur()
    {
        if (LimauAura.TryCariPengusir(transform.position, out _))
        {
            kaburSampai = Time.time + durasiKaburMinimal;
            return true;
        }

        return Time.time < kaburSampai;
    }

    private void SiapkanWallCrawl()
    {
        if (wallCrawl != null && wallCrawl.Length > 0)
        {
            return;
        }

        Renderer[] semuaRenderer = FindObjectsByType<Renderer>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        List<Renderer> daftarWall = new List<Renderer>();
        for (int i = 0; i < semuaRenderer.Length; i++)
        {
            Renderer rendererObjek = semuaRenderer[i];
            if (rendererObjek != null &&
                rendererObjek.gameObject.name.StartsWith("Kumbang_wall", System.StringComparison.Ordinal))
            {
                daftarWall.Add(rendererObjek);
            }
        }

        wallCrawl = daftarWall.ToArray();
    }

    private bool SedangMelewatiWall(Vector3 posisi)
    {
        if (wallCrawl == null || wallCrawl.Length == 0)
        {
            return false;
        }

        for (int i = 0; i < wallCrawl.Length; i++)
        {
            Renderer wall = wallCrawl[i];
            if (wall == null || !wall.gameObject.activeInHierarchy)
            {
                continue;
            }

            Bounds batas = wall.bounds;
            if (posisi.x >= batas.min.x - ToleransiWallX &&
                posisi.x <= batas.max.x + ToleransiWallX &&
                posisi.y >= batas.min.y - ToleransiWallY &&
                posisi.y <= batas.max.y + ToleransiWallY)
            {
                return true;
            }
        }

        return false;
    }
}
