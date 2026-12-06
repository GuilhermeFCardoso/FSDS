using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace FABSim.Game
{
    // Uma unica camera olhando para tras alimenta os espelhos do arco do canopy, a um quarto dos quadros.
    public sealed class Retrovisor
    {
        const int Largura = 512, Altura = 170;
        readonly Camera camera;

        public Retrovisor(FlightController f, List<Renderer> espelhos)
        {
            var rt = new RenderTexture(Largura, Altura, 24, RenderTextureFormat.ARGB32) { name = "Retrovisor" };
            Mapear(f.Fit.Root.transform, espelhos);
            var mat = new Material(Resources.Load<Material>("FabTela"));
            mat.SetTexture("_UnlitColorMap", rt);
            foreach (var espelho in espelhos)
            {
                var mats = new Material[espelho.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                espelho.sharedMaterials = mats;
                espelho.shadowCastingMode = ShadowCastingMode.Off;
            }

            var go = new GameObject("CameraRetrovisor");
            go.transform.SetParent(f.model, false);
            go.transform.localPosition = f.Fit.EyeLocal + new Vector3(0, 0.38f, -0.7f);
            go.transform.localRotation = Quaternion.Euler(1, 180, 0);
            camera = go.AddComponent<Camera>();
            camera.enabled = false;
            camera.targetTexture = rt;
            camera.fieldOfView = 48;
            camera.nearClipPlane = 0.25f;
            camera.farClipPlane = 60000;
            camera.depth = f.cam.depth - 1;
            var hd = go.AddComponent<HDAdditionalCameraData>();
            hd.customRenderingSettings = true;
            foreach (var campo in new[]
            {
                FrameSettingsField.ShadowMaps, FrameSettingsField.ContactShadows, FrameSettingsField.SSAO, FrameSettingsField.SSR,
                FrameSettingsField.SSGI, FrameSettingsField.Volumetrics, FrameSettingsField.MotionVectors, FrameSettingsField.MotionBlur,
                FrameSettingsField.DepthOfField, FrameSettingsField.Bloom, FrameSettingsField.Distortion, FrameSettingsField.VolumetricClouds,
                FrameSettingsField.SubsurfaceScattering, FrameSettingsField.Refraction, FrameSettingsField.Decals, FrameSettingsField.Water,
                FrameSettingsField.TransparentPrepass, FrameSettingsField.TransparentPostpass, FrameSettingsField.Antialiasing,
            })
            {
                hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)campo] = true;
                hd.renderingPathCustomFrameSettings.SetEnabled(campo, false);
            }
        }

        // UV plano no espaco do aviao, espelhado: cada espelho mostra a faixa da imagem do seu lado, com o horizonte no meio.
        static void Mapear(Transform raiz, List<Renderer> espelhos)
        {
            var pecas = new List<(Mesh mesh, Vector3[] p)>();
            float largura = 0;
            foreach (var espelho in espelhos)
            {
                var filtro = espelho.GetComponent<MeshFilter>();
                var mesh = filtro.sharedMesh = Object.Instantiate(filtro.sharedMesh);
                var m = raiz.worldToLocalMatrix * espelho.transform.localToWorldMatrix;
                var p = mesh.vertices;
                for (int i = 0; i < p.Length; i++) p[i] = m.MultiplyPoint3x4(p[i]);
                pecas.Add((mesh, p));
                // Pecas recortadas de outra malha mantem vertices sem uso: so os dos triangulos contam.
                foreach (int i in mesh.triangles) largura = Mathf.Max(largura, Mathf.Abs(p[i].x));
            }
            int Grupo(float x) => x < -largura / 3 ? 0 : x > largura / 3 ? 2 : 1;
            var centro = new float[3];
            var n = new int[3];
            foreach (var (mesh, p) in pecas)
                foreach (int i in mesh.triangles) { centro[Grupo(p[i].x)] += p[i].y; n[Grupo(p[i].x)]++; }
            float s = 0.48f / largura;
            foreach (var (mesh, p) in pecas)
            {
                var uv = new Vector2[p.Length];
                for (int i = 0; i < p.Length; i++)
                {
                    int g = Grupo(p[i].x);
                    uv[i] = new Vector2(0.5f - p[i].x * s, 0.5f + (p[i].y - centro[g] / Mathf.Max(n[g], 1)) * s * Largura / Altura);
                }
                mesh.uv = uv;
            }
        }

        public void Atualizar(bool visivel) => camera.enabled = visivel && Time.frameCount % 4 == 0;
    }
}
