
using UnityEngine;

public class PlayerKeyState : MonoBehaviour
{
    [SerializeField] private Transform keyAnchor;
    private KeyPickup keyPickup;

    public bool PunyaKunci { get; private set; }
    public Transform KeyAnchor => keyAnchor;

    public void SetPunyaKunci(bool status)
    {
        PunyaKunci = status;
        if (!status)
            keyPickup = null;
    }

    public void SetKeyPickup(KeyPickup pickup)
    {
        keyPickup = pickup;
    }

    public void KembalikanKunciSaatMati()
    {
        if (PunyaKunci && keyPickup != null)
            keyPickup.MintaKembaliKePosisiAwal(this);
    }
}
