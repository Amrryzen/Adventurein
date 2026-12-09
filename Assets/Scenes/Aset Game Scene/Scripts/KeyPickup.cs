using Photon.Pun;
using UnityEngine;

public class KeyPickup : MonoBehaviourPun
{
    private bool sudahDiambil;
    private PlayerController playerDekat;
    private int pemegangViewID;
    private Transform parentAwal;
    private Vector3 posisiLokalAwal;
    private Quaternion rotasiLokalAwal;
    private Vector3 skalaLokalAwal;
    private Collider[] colliders;
    private bool[] statusColliderAwal;
    private Light[] lights;
    private bool[] statusLightAwal;
    private KeyAnimation animasiKunci;
    private bool animasiKunciAktifAwal;
    private Rigidbody keyRb;
    private bool rigidbodyKinematicAwal;
    private bool rigidbodyGravityAwal;
    [SerializeField] private float jarakAmbil = 2f;

    private void Awake()
    {
        parentAwal = transform.parent;
        posisiLokalAwal = transform.localPosition;
        rotasiLokalAwal = transform.localRotation;
        skalaLokalAwal = transform.localScale;

        colliders = GetComponentsInChildren<Collider>(true);
        statusColliderAwal = new bool[colliders.Length];
        for (int i = 0; i < colliders.Length; i++)
            statusColliderAwal[i] = colliders[i].enabled;

        lights = GetComponentsInChildren<Light>(true);
        statusLightAwal = new bool[lights.Length];
        for (int i = 0; i < lights.Length; i++)
            statusLightAwal[i] = lights[i].enabled;

        animasiKunci = GetComponent<KeyAnimation>();
        animasiKunciAktifAwal = animasiKunci != null && animasiKunci.enabled;

        keyRb = GetComponent<Rigidbody>();
        if (keyRb != null)
        {
            rigidbodyKinematicAwal = keyRb.isKinematic;
            rigidbodyGravityAwal = keyRb.useGravity;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        PlayerController player =
            other.GetComponentInParent<PlayerController>();

        if (player == null || !player.photonView.IsMine)
            return;

        playerDekat = player;
    }

    private void OnTriggerExit(Collider other)
    {
        PlayerController player =
            other.GetComponentInParent<PlayerController>();

        if (player != null && player == playerDekat)
            playerDekat = null;
    }

    private void Update()
    {
        if (sudahDiambil || playerDekat == null)
        {
            if (sudahDiambil)
                return;

            foreach (PlayerController pemain in FindObjectsByType<PlayerController>(FindObjectsSortMode.None))
            {
                if (pemain == null || !pemain.photonView.IsMine)
                    continue;

                float jarakX = Mathf.Abs(pemain.transform.position.x - transform.position.x);
                float jarakY = Mathf.Abs(pemain.transform.position.y - transform.position.y);
                if (jarakX <= jarakAmbil && jarakY <= jarakAmbil)
                {
                    playerDekat = pemain;
                    break;
                }
            }

            if (playerDekat == null)
                return;
        }

        if (!Input.GetKeyDown(KeyCode.F))
            return;

        PlayerController player = playerDekat;
        PlayerKeyState state =
            player.GetComponent<PlayerKeyState>();

        if (state == null || state.PunyaKunci || sudahDiambil)
            return;

        DragonDebug.Log($"Ambil kunci: Tekan SPACE oleh {DragonDebug.Label(player.photonView)}");

        if (GameAudio.Instance != null)
            GameAudio.Instance.PlayKeyPickup();

        photonView.RPC(
            nameof(RPC_AmbilKunci),
            RpcTarget.AllBuffered,
            player.photonView.ViewID
        );
    }

    [PunRPC]
    private void RPC_AmbilKunci(int playerViewID, PhotonMessageInfo info)
    {
        if (info.Sender == null)
            return;

        PhotonView playerView = PhotonView.Find(playerViewID);
        if (playerView == null) return;
        if (playerView.OwnerActorNr != info.Sender.ActorNumber)
            return;

        PlayerKeyState state = playerView.GetComponent<PlayerKeyState>();
        if (state == null)
        {
            Debug.LogError("PlayerKeyState tidak ditemukan pada pemain yang mengambil kunci.", playerView);
            return;
        }

        Transform anchor = state.KeyAnchor;
        if (anchor == null)
            anchor = CariTransformBernama(playerView.transform, "KeyAnchor");

        if (anchor == null)
        {
            Debug.LogError("KeyAnchor tidak ditemukan pada prefab pemain.", playerView);
            return;
        }

        sudahDiambil = true;
        pemegangViewID = playerViewID;
        state.SetPunyaKunci(true);
        state.SetKeyPickup(this);

        for (int i = 0; i < colliders.Length; i++)
            if (colliders[i] != null) colliders[i].enabled = false;

        if (keyRb != null) keyRb.isKinematic = true;

        if (animasiKunci != null)
            animasiKunci.enabled = false;
        foreach (Light cahaya in lights)
            if (cahaya != null) cahaya.enabled = false;
        transform.localScale = transform.localScale * 0.4f;

        transform.SetParent(anchor);
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
    }

    public void MintaKembaliKePosisiAwal(PlayerKeyState pemegang)
    {
        if (pemegang == null)
            return;

        PhotonView pemegangView = pemegang.GetComponent<PhotonView>();
        if (pemegangView == null ||
            !pemegangView.IsMine ||
            pemegangView.ViewID != pemegangViewID)
            return;

        if (!PhotonNetwork.InRoom)
        {
            RPC_KembalikanKunciKePosisiAwal(pemegangView.ViewID);
            return;
        }

        photonView.RPC(
            nameof(RPC_MintaKembalikanKunci),
            RpcTarget.MasterClient,
            pemegangView.ViewID);
    }

    [PunRPC]
    private void RPC_MintaKembalikanKunci(
        int playerViewID,
        PhotonMessageInfo info)
    {
        if (!PhotonNetwork.IsMasterClient ||
            info.Sender == null ||
            playerViewID != pemegangViewID)
            return;

        PhotonView playerView = PhotonView.Find(playerViewID);
        if (playerView == null ||
            playerView.OwnerActorNr != info.Sender.ActorNumber)
            return;

        photonView.RPC(
            nameof(RPC_KembalikanKunciKePosisiAwal),
            RpcTarget.AllBuffered,
            playerViewID);
    }

    [PunRPC]
    private void RPC_KembalikanKunciKePosisiAwal(int playerViewID)
    {
        if (pemegangViewID != playerViewID)
            return;

        PhotonView playerView = PhotonView.Find(playerViewID);
        if (playerView != null)
        {
            PlayerKeyState state = playerView.GetComponent<PlayerKeyState>();
            if (state != null)
                state.SetPunyaKunci(false);
        }

        transform.SetParent(parentAwal, false);
        transform.localPosition = posisiLokalAwal;
        transform.localRotation = rotasiLokalAwal;
        transform.localScale = skalaLokalAwal;

        for (int i = 0; i < colliders.Length; i++)
            if (colliders[i] != null) colliders[i].enabled = statusColliderAwal[i];

        for (int i = 0; i < lights.Length; i++)
            if (lights[i] != null) lights[i].enabled = statusLightAwal[i];

        if (animasiKunci != null)
            animasiKunci.enabled = animasiKunciAktifAwal;

        if (keyRb != null)
        {
            keyRb.isKinematic = rigidbodyKinematicAwal;
            keyRb.useGravity = rigidbodyGravityAwal;
            keyRb.linearVelocity = Vector3.zero;
            keyRb.angularVelocity = Vector3.zero;
        }

        pemegangViewID = 0;
        sudahDiambil = false;
        playerDekat = null;
    }

    private static Transform CariTransformBernama(Transform induk, string nama)
    {
        foreach (Transform child in induk.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == nama)
                return child;
        }

        return null;
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private GUIStyle gayaPrompt;

    private void OnGUI()
    {
        if (sudahDiambil || playerDekat == null)
            return;

        if (gayaPrompt == null)
        {
            gayaPrompt = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter
            };
        }

        GUI.Box(new Rect(Screen.width / 2f - 140f, Screen.height - 100f, 280f, 40f), "");
        GUI.Label(
            new Rect(Screen.width / 2f - 130f, Screen.height - 92f, 260f, 28f),
            "<b>Tekan F untuk mengambil kunci</b>",
            gayaPrompt
        );
    }
#endif
}
