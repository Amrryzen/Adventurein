using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public sealed class DeteksiSilkCamera : MonoBehaviour
{
    private readonly HashSet<Collider> colliderPemainLokal = new();
    private PlayerController pemainLokal;
    private CameraIkut kameraIkut;

    private void OnTriggerEnter(Collider other)
    {
        PlayerController pemain = other.GetComponentInParent<PlayerController>();
        PhotonView view = pemain != null ? pemain.photonView : null;
        if (pemain == null || view == null || !view.IsMine)
            return;

        if (pemainLokal == null && colliderPemainLokal.Count > 0)
            PulihkanKamera();

        if (pemainLokal != null && pemainLokal != pemain)
            return;

        if (!colliderPemainLokal.Add(other))
            return;

        pemainLokal = pemain;
        if (kameraIkut == null)
        {
            Camera kamera = Camera.main;
            kameraIkut = kamera != null ? kamera.GetComponent<CameraIkut>() : null;
        }

        if (kameraIkut == null)
        {
            Debug.LogWarning("Silk camera detector could not find CameraIkut on the main camera.", this);
            return;
        }

        kameraIkut.AturZoomSilk(true);
    }

    private void OnTriggerExit(Collider other)
    {
        PlayerController pemain = other.GetComponentInParent<PlayerController>();
        if (pemain != pemainLokal || !colliderPemainLokal.Remove(other))
            return;

        if (colliderPemainLokal.Count == 0)
            PulihkanKamera();
    }

    private void Update()
    {
        if (pemainLokal == null && colliderPemainLokal.Count > 0)
            PulihkanKamera();
    }

    private void OnDisable()
    {
        PulihkanKamera();
    }

    private void PulihkanKamera()
    {
        if (kameraIkut != null)
            kameraIkut.AturZoomSilk(false);

        colliderPemainLokal.Clear();
        pemainLokal = null;
        kameraIkut = null;
    }
}
