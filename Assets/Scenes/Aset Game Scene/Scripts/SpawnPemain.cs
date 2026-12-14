using Photon.Pun;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SpawnPemain : MonoBehaviour
{
    private const string PrefabDragonPath = "PlayerPrefabs/PlayerDragon";
    private const float TinggiPemainStage2 = 4.05f;
    private const float PengaliKecepatanStage2 = 2f;
    private const float RadiusColliderStage2 = 0.633f;
    private const float PengaliLompatanStage2 = 2f;
    private const float SkalaPemainStage3 = 4f;
    private const float PengaliKecepatanStage3 = 3f;
    private const float PengaliLompatanStage3 = 2f;

    public Transform[] titikSpawn;
    public string namaPrefab = "Player";

    private void Start()
    {
        int i = (PhotonNetwork.LocalPlayer.ActorNumber - 1) % titikSpawn.Length;
        Transform spawn = titikSpawn[i];
        string prefabKarakter = KarakterPemain.Ambil(PhotonNetwork.LocalPlayer, namaPrefab);

        if (!PhotonNetwork.LocalPlayer.CustomProperties.ContainsKey(KarakterPemain.Kunci))
        {
            // Default multiplayer: pemain pertama Dragon, pemain berikutnya Limau.
            // Peran tetap stabil menurut ActorNumber selama scene berpindah.
            prefabKarakter = PhotonNetwork.LocalPlayer.ActorNumber % 2 == 1
                ? "PlayerDragon"
                : "Limau";
        }

        string jalurPrefab = prefabKarakter == "Dragon" || prefabKarakter == "PlayerDragon"
            ? PrefabDragonPath
            : prefabKarakter;
        GameObject pemain = PhotonNetwork.Instantiate(
            jalurPrefab,
            spawn.position,
            spawn.rotation,
            0,
            BuatDataInstansiasiPemain()
        );

        PlayerController playerController =
            pemain.GetComponent<PlayerController>();

        if (playerController == null)
        {
            Debug.LogError(
                $"Prefab '{prefabKarakter}' tidak memiliki PlayerController.",
                pemain
            );
            return;
        }

        playerController.AturTitikRespawn(spawn.position, spawn.rotation);
    }

    public static object[] BuatDataInstansiasiPemain()
    {
        string namaScene = SceneManager.GetActiveScene().name;
        if (namaScene == "Stage3")
        {
            return new object[]
            {
                PlayerController.DataSkalaPemain,
                SkalaPemainStage3,
                PengaliKecepatanStage3,
                PengaliLompatanStage3
            };
        }

        if (namaScene == "Stage2")
        {
            return new object[]
            {
                TinggiPemainStage2,
                PengaliKecepatanStage2,
                RadiusColliderStage2,
                PengaliLompatanStage2
            };
        }

        return null;
    }
}