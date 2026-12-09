using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class Stage2GroundSetup : MonoBehaviour
{
    private sealed class Kunang
    {
        public Transform transform;
        public Light cahaya;
        public Vector3 pusat;
        public float fase;
        public float radius;
    }

    private readonly List<Kunang> kunang = new List<Kunang>();
    private Material materialKunang;

    private void Awake()
    {
        TambahkanKunangKunang();

        int layerGround = LayerMask.NameToLayer("Ground");
        if (layerGround < 0)
        {
            Debug.LogError("Layer 'Ground' tidak ditemukan; collider Stage 2 tidak dapat disiapkan.", this);
            enabled = false;
            return;
        }

        int jumlahPermukaan = 0;
        MeshFilter[] meshes = FindObjectsByType<MeshFilter>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (MeshFilter meshFilter in meshes)
        {
            string nama = meshFilter.gameObject.name;
            if (!nama.StartsWith("Tanah.", StringComparison.Ordinal) &&
                !nama.StartsWith("Kumbang_wall", StringComparison.Ordinal))
            {
                continue;
            }

            if (meshFilter.sharedMesh == null)
            {
                Debug.LogError($"Mesh ground '{nama}' tidak memiliki mesh.", meshFilter);
                continue;
            }

            GameObject permukaan = meshFilter.gameObject;
            permukaan.layer = layerGround;
            permukaan.tag = "Ground";

            Collider collider = permukaan.GetComponent<Collider>();
            if (collider == null)
            {
                MeshCollider meshCollider = permukaan.AddComponent<MeshCollider>();
                meshCollider.sharedMesh = meshFilter.sharedMesh;
            }
            else if (collider is MeshCollider meshCollider && meshCollider.sharedMesh == null)
            {
                meshCollider.sharedMesh = meshFilter.sharedMesh;
            }

            jumlahPermukaan++;
        }

        if (jumlahPermukaan == 0)
        {
            Debug.LogError("Tidak menemukan mesh 'Tanah.*' atau 'Kumbang_wall' untuk ground Stage 2.", this);
            return;
        }

        Debug.Log($"Ground Stage 2 siap: {jumlahPermukaan} mesh.", this);
    }

    private void Update()
    {
        float waktu = Time.time;
        foreach (Kunang titik in kunang)
        {
            float sudut = waktu * 0.45f + titik.fase;
            titik.transform.position = titik.pusat + new Vector3(
                Mathf.Cos(sudut) * titik.radius,
                0.25f + Mathf.Sin(waktu * 1.2f + titik.fase) * 0.2f,
                Mathf.Sin(sudut) * titik.radius);

            float pulse = (Mathf.Sin(waktu * 2f + titik.fase) + 1f) * 0.5f;
            if (titik.cahaya != null)
                titik.cahaya.intensity = Mathf.Lerp(0.15f, 0.75f, pulse);
            float ukuran = Mathf.Lerp(0.045f, 0.075f, pulse);
            titik.transform.localScale = Vector3.one * ukuran;
        }
    }

    private void TambahkanKunangKunang()
    {
        GameObject stage = GameObject.Find("STAGE2");
        if (stage == null)
        {
            Debug.LogWarning("Model STAGE2 tidak ditemukan; cahaya kunang-kunang dilewati.", this);
            return;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            Debug.LogError("Shader Universal Render Pipeline/Lit tidak ditemukan untuk kunang-kunang.", this);
            return;
        }

        materialKunang = new Material(shader);
        Color warnaKunang = new Color(0.78f, 1f, 0.58f);
        materialKunang.SetColor("_BaseColor", warnaKunang);
        materialKunang.EnableKeyword("_EMISSION");
        materialKunang.SetColor("_EmissionColor", warnaKunang * 1.5f);

        int jumlah = 0;
        foreach (Transform objek in stage.GetComponentsInChildren<Transform>(true))
        {
            if (!objek.name.StartsWith("Jamur.", StringComparison.Ordinal))
                continue;

            Renderer visual = objek.GetComponentInChildren<Renderer>(true);
            Vector3 pusat = (visual != null ? visual.bounds.center : objek.position)
                + Vector3.up * 0.55f;

            for (int i = 0; i < 2; i++)
            {
                float fase = jumlah * 1.7f + i * Mathf.PI;
                GameObject objekKunang = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                objekKunang.name = $"Kunang-Kunang {objek.name} {i + 1}";
                Destroy(objekKunang.GetComponent<Collider>());
                objekKunang.transform.SetParent(stage.transform, true);

                MeshRenderer rendererKunang = objekKunang.GetComponent<MeshRenderer>();
                rendererKunang.sharedMaterial = materialKunang;

                Light cahaya = null;
                if (i == 0)
                {
                    cahaya = objekKunang.AddComponent<Light>();
                    cahaya.type = LightType.Point;
                    cahaya.color = warnaKunang;
                    cahaya.range = 1.8f;
                    cahaya.shadows = LightShadows.None;
                }

                kunang.Add(new Kunang
                {
                    transform = objekKunang.transform,
                    cahaya = cahaya,
                    pusat = pusat,
                    fase = fase,
                    radius = 0.4f + i * 0.15f
                });
            }

            jumlah++;
        }

        if (jumlah == 0)
            Debug.LogWarning("Tidak menemukan objek 'Jamur.*' di model STAGE2.", this);
    }

    private void OnDestroy()
    {
        if (materialKunang != null)
            Destroy(materialKunang);
    }
}
