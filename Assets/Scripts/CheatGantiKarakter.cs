#if UNITY_EDITOR || DEVELOPMENT_BUILD
using Photon.Pun;
using UnityEngine;

/// <summary>
/// CHEAT TES: ganti karakter lokal secara instan saat Play (F5 = Dragon, F6 = Limau).
/// Membuat dirinya sendiri otomatis (tanpa perlu dipasang). Hanya ada di Editor/Development build.
/// Pijakan dipertahankan saat karakter diganti karena pivot dan collider prefab berbeda.
/// </summary>
public class CheatGantiKarakter : MonoBehaviour
{
    [SerializeField] private KeyCode tombolDragon = KeyCode.F5;
    [SerializeField] private KeyCode tombolLimau = KeyCode.F6;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Buat()
    {
        if (FindFirstObjectByType<CheatGantiKarakter>() != null) return;

        GameObject objek = new GameObject("CheatGantiKarakter");
        objek.AddComponent<CheatGantiKarakter>();
        DontDestroyOnLoad(objek);
    }

    private void Update()
    {
        if (!PhotonNetwork.InRoom) return;

        if (Input.GetKeyDown(tombolDragon)) Ganti("PlayerDragon");
        else if (Input.GetKeyDown(tombolLimau)) Ganti("Limau");
    }

    private void Ganti(string nama)
    {
        PlayerController lama = UtilJaringan.AmbilPemainLokal(true);
        if (lama == null || lama.gameObject.name.StartsWith(nama)) return;

        CapsuleCollider colliderLama = lama.GetComponent<CapsuleCollider>();
        if (colliderLama == null)
        {
            Debug.LogError("[Cheat] Player lama tidak memiliki CapsuleCollider.", lama);
            return;
        }

        Physics.SyncTransforms();
        Vector3 posisi = lama.transform.position;
        Quaternion rotasi = lama.transform.rotation;
        float kakiLamaY = colliderLama.bounds.min.y;

        PhotonNetwork.Destroy(lama.gameObject);
        KarakterPemain.Set(nama);

        string jalurPrefab = nama == "PlayerDragon" ? "PlayerPrefabs/PlayerDragon" : nama;
        GameObject baru = PhotonNetwork.Instantiate(
            jalurPrefab,
            posisi,
            rotasi,
            0,
            SpawnPemain.BuatDataInstansiasiPemain()
        );
        PlayerController pemain = baru.GetComponent<PlayerController>();
        if (pemain == null)
        {
            Debug.LogError($"[Cheat] Prefab '{nama}' tidak punya PlayerController.", baru);
            return;
        }

        CapsuleCollider colliderBaru = baru.GetComponent<CapsuleCollider>();
        Rigidbody badanBaru = baru.GetComponent<Rigidbody>();
        if (colliderBaru == null || badanBaru == null)
        {
            Debug.LogError($"[Cheat] Prefab '{nama}' tidak memiliki collider atau Rigidbody.", baru);
            PhotonNetwork.Destroy(baru);
            return;
        }

        Physics.SyncTransforms();
        float koreksiY = kakiLamaY - colliderBaru.bounds.min.y;
        Vector3 posisiBaru = baru.transform.position + Vector3.up * koreksiY;
        badanBaru.position = posisiBaru;
        Physics.SyncTransforms();

        // Titik respawn = titik spawn asli (sama seperti SpawnPemain), bukan tempat cheat dipakai.
        Transform titik = CariTitikRespawn();
        if (titik != null)
            pemain.AturTitikRespawn(titik.position + Vector3.up * koreksiY, titik.rotation);
        else
            pemain.AturTitikRespawn(posisiBaru, rotasi);

        Debug.Log($"[Cheat] Karakter diganti ke {nama}");
    }

    private static Transform CariTitikRespawn()
    {
        SpawnPemain spawn = FindFirstObjectByType<SpawnPemain>(FindObjectsInactive.Include);
        if (spawn == null || spawn.titikSpawn == null || spawn.titikSpawn.Length == 0) return null;

        int i = (PhotonNetwork.LocalPlayer.ActorNumber - 1) % spawn.titikSpawn.Length;
        return spawn.titikSpawn[i];
    }

    private void OnGUI()
    {
        if (!PhotonNetwork.InRoom) return;
        GUI.Label(new Rect(10f, Screen.height - 28f, 320f, 22f), "[F5] PlayerDragon   [F6] Limau");
    }
}
#endif