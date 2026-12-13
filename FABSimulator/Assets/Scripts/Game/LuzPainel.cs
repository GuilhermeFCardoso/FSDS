using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace FABSim.Game
{
    // Iluminacao propria do painel: redesenha as pecas em volta dele com a propria textura, sem depender de luz.
    public static class LuzPainel
    {
        static readonly Regex Fora = new Regex("seat|glass|vidro|mirror", RegexOptions.IgnoreCase);
        static readonly Regex Cabine = new Regex(@"^Cockpit\d*$");

        public static List<GameObject> Criar(Transform model, Vector3 painel, float escala)
        {
            var luzes = new List<GameObject>();
            var shader = Resources.Load<Shader>("FabPainel");
            var cache = new Dictionary<Material, Material>();
            var apagado = new Material(shader);
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>())
            {
                var mesh = r.GetComponent<MeshFilter>()?.sharedMesh;
                if (!r.enabled || mesh == null) continue;
                var caixa = Caixa(model.worldToLocalMatrix * r.localToWorldMatrix, mesh.bounds);
                Vector3 d = caixa.center - painel, t = caixa.size;
                // No A-29 a cabine inteira e uma peca so, grande demais para a caixa: entra pelo nome do material.
                bool cabine = System.Array.Exists(r.sharedMaterials, m => m != null && Cabine.IsMatch(m.name));
                if (!cabine && (Mathf.Max(t.x, t.y, t.z) > 1.5f * escala || Mathf.Abs(d.x) > 0.65f * escala || d.y < -0.65f * escala || d.y > 0.4f * escala || d.z < -escala || d.z > 0.4f * escala)) continue;

                var originais = r.sharedMaterials;
                var mats = new Material[originais.Length];
                bool algum = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    mats[i] = apagado;
                    var m = originais[i];
                    if (m == null || Fora.IsMatch(m.name)) continue;
                    if (!cache.TryGetValue(m, out var luz))
                    {
                        string mapa = m.HasProperty("baseColorTexture") ? "baseColorTexture" : m.HasProperty("diffuseTexture") ? "diffuseTexture" : "_BaseColorMap";
                        string cor = mapa == "baseColorTexture" ? "baseColorFactor" : mapa == "diffuseTexture" ? "diffuseFactor" : "_BaseColor";
                        var tex = m.HasProperty(mapa) ? m.GetTexture(mapa) : null;
                        if (tex != null)
                        {
                            luz = new Material(shader);
                            luz.SetTexture("_Mapa", tex);
                            var st = m.HasProperty(mapa + "_ST") ? m.GetVector(mapa + "_ST") : new Vector4(1, 1, 0, 0);
                            luz.SetTextureScale("_Mapa", new Vector2(st.x, st.y));
                            luz.SetTextureOffset("_Mapa", new Vector2(st.z, st.w));
                            // Painel pintado de claro (A-29) acenderia como uma placa inteira.
                            luz.SetColor("_Cor", (m.HasProperty(cor) ? m.GetColor(cor) : Color.white) * (cabine ? 0.15f : 1));
                        }
                        cache[m] = luz;
                    }
                    if (luz != null) { mats[i] = luz; algum = true; }
                }
                if (!algum) continue;

                var go = new GameObject("LuzPainel");
                go.transform.SetParent(r.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var copia = go.AddComponent<MeshRenderer>();
                copia.sharedMaterials = mats;
                copia.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                luzes.Add(go);
            }
            return luzes;
        }

        static Bounds Caixa(Matrix4x4 m, Bounds b)
        {
            var saida = new Bounds(m.MultiplyPoint3x4(b.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
                saida.Encapsulate(m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))));
            return saida;
        }
    }
}
