using System.Collections.Generic;
using UnityEngine;

namespace FABSim.Game
{
    // Os arquivos dos avioes nao trazem armamento avulso: cada carga e um solido de revolucao com aletas.
    public static class ModeloCarga
    {
        const int Lados = 16;
        static readonly Dictionary<Color, Material> tintas = new Dictionary<Color, Material>();
        static readonly Dictionary<string, List<(Mesh malha, Material tinta)>> prontos = new Dictionary<string, List<(Mesh, Material)>>();

        static readonly Color Branco = new Color(.62f, .64f, .66f), Cinza = new Color(.36f, .39f, .42f), Escuro = new Color(.04f, .045f, .05f),
            Oliva = new Color(.12f, .14f, .07f), Amarelo = new Color(.75f, .55f, .04f), Tanque = new Color(.34f, .38f, .41f);

        public static float Raio(string id)
        {
            switch (id)
            {
                case "iris-t": return .064f;
                case "a-darter": return .083f;
                case "maa-1b": return .076f;
                case "meteor": return .089f;
                case "mk81": return .115f;
                case "mk83": return .178f;
                case "casulo-foguetes-70": return .13f;
                case "casulo-sensor": return .17f;
                case "tanque-1100l": return .28f;
                case "tanque-300l": return .21f;
                default: return .137f;
            }
        }

        public static GameObject Criar(string id, Transform parent)
        {
            var go = new GameObject("Carga_" + id);
            go.transform.SetParent(parent, false);
            foreach (var (malha, tinta) in Partes(id)) Anexar(go.transform, malha, tinta);
            return go;
        }

        public static void Suporte(Transform carga, float altura)
        {
            var raio = carga.name.Substring(6);
            Anexar(carga, Caixa(new Vector3(.05f, altura + .03f, .55f), new Vector3(0, Raio(raio) + altura / 2, 0)), Tinta(Cinza));
        }

        static void Anexar(Transform parent, Mesh malha, Material tinta)
        {
            var p = new GameObject(malha.name);
            p.transform.SetParent(parent, false);
            p.AddComponent<MeshFilter>().sharedMesh = malha;
            p.AddComponent<MeshRenderer>().sharedMaterial = tinta;
        }

        static Material Tinta(Color c)
        {
            if (tintas.TryGetValue(c, out var m) && m != null) return m;
            m = new Material(Resources.Load<Material>("FabMetal"));
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Metallic", .15f);
            m.SetFloat("_Smoothness", .35f);
            return tintas[c] = m;
        }

        static List<(Mesh, Material)> Partes(string id)
        {
            if (prontos.TryGetValue(id, out var l) && l[0].malha != null) return l;
            l = new List<(Mesh, Material)>();
            float r = Raio(id);
            void Corpo(Color c, params float[] zr) => l.Add((Torno(zr), Tinta(c)));
            void Aletas(Color c, float z0, float z1, float ponta0, float ponta1, float env, float giro = 45) => l.Add((Aleta(r * .9f, env, z0, z1, ponta0, ponta1, giro), Tinta(c)));
            switch (id)
            {
                case "iris-t":
                case "a-darter":
                case "maa-1b":
                case "meteor":
                    float h = id == "meteor" ? 1.82f : id == "maa-1b" ? 1.4f : 1.48f;
                    var cor = id == "a-darter" ? Cinza : Branco;
                    Corpo(cor, -h, 0, -h, r, h - .32f, r);
                    Corpo(Escuro, h - .32f, r, h - .14f, r * .8f, h, 0);
                    Aletas(cor, -h + .02f, -h + .34f, -h + .02f, -h + .16f, r * 2.1f);
                    if (id == "iris-t") Aletas(cor, -.55f, .55f, -.4f, .15f, r * .8f);
                    if (id == "maa-1b") Aletas(cor, h - .72f, h - .52f, h - .72f, h - .66f, r * 1.4f);
                    if (id == "meteor")
                        foreach (var lado in new[] { -1, 1 })
                            l.Add((Caixa(new Vector3(.08f, .1f, 1.5f), new Vector3(lado * r * 1.05f, -r * .6f, -.35f)), Tinta(Cinza)));
                    Corpo(Amarelo, .72f, r * 1.04f, .8f, r * 1.04f);
                    break;
                case "mk81":
                case "mk82":
                case "mk83":
                case "gbu-12":
                    float s = r / .137f;
                    Corpo(Oliva, -1.1f * s, 0, -1.1f * s, r * .45f, -.25f * s, r, .55f * s, r, .88f * s, r * .65f, 1.1f * s, 0);
                    Corpo(Amarelo, .52f * s, r * 1.03f, .6f * s, r * 1.01f);
                    Aletas(Oliva, -1.15f * s, -.65f * s, -1.15f * s, -.9f * s, r * (id == "gbu-12" ? 1.5f : .9f));
                    if (id != "gbu-12") break;
                    Corpo(Cinza, 1f * s, r * .35f, 1.62f * s, r * .35f, 1.62f * s, r * .55f, 1.8f * s, r * .5f, 1.86f * s, 0);
                    Aletas(Cinza, 1.18f * s, 1.45f * s, 1.18f * s, 1.28f * s, r * .8f);
                    break;
                case "casulo-foguetes-70":
                    Corpo(Cinza, -.82f, 0, -.7f, r * .75f, -.5f, r, .75f, r, .8f, r * .96f);
                    Corpo(Escuro, .8f, r * .96f, .8f, 0);
                    for (int i = 0; i < 7; i++)
                    {
                        var o = i == 0 ? Vector3.zero : Quaternion.Euler(0, 0, i * 60) * Vector3.up * r * .62f;
                        l.Add((Torno(new[] { .8f, r * .24f, .86f, r * .22f, .84f, 0 }, o), Tinta(Branco)));
                    }
                    break;
                case "casulo-sensor":
                    Corpo(Cinza, -1.05f, 0, -.95f, r * .75f, -.75f, r, .7f, r, .75f, r * .9f);
                    Corpo(Escuro, .75f, r * .9f, .95f, r * .8f, 1.06f, r * .45f, 1.1f, 0);
                    break;
                default:
                    float t = id == "tanque-1100l" ? 2.05f : 1.45f;
                    Corpo(Tanque, -t, 0, -t * .75f, r * .6f, -t * .4f, r, t * .45f, r, t * .75f, r * .72f, t * .93f, r * .32f, t, 0);
                    Aletas(Tanque, -t * .92f, -t * .65f, -t * .94f, -t * .8f, r * .55f);
                    break;
            }
            return prontos[id] = l;
        }

        // Perfil em pares (z, raio); repetir um par cria uma aresta viva.
        static Mesh Torno(float[] zr, Vector3 desvio = default)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            for (int k = 0; k + 3 < zr.Length; k += 2)
            {
                int b = v.Count;
                for (int i = 0; i <= Lados; i++)
                {
                    float a = i * Mathf.PI * 2 / Lados, c = Mathf.Cos(a), s = Mathf.Sin(a);
                    v.Add(desvio + new Vector3(c * zr[k + 1], s * zr[k + 1], zr[k]));
                    v.Add(desvio + new Vector3(c * zr[k + 3], s * zr[k + 3], zr[k + 2]));
                }
                for (int i = 0; i < Lados; i++)
                {
                    int q = b + i * 2;
                    t.AddRange(new[] { q, q + 2, q + 1, q + 1, q + 2, q + 3 });
                }
            }
            return Malha("Corpo", v, t);
        }

        static Mesh Aleta(float raiz, float env, float z0, float z1, float ponta0, float ponta1, float giro)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i < 4; i++)
            {
                var d = Quaternion.Euler(0, 0, giro + i * 90) * Vector3.right;
                foreach (var verso in new[] { false, true })
                {
                    int b = v.Count;
                    v.Add(d * raiz + Vector3.forward * z0); v.Add(d * raiz + Vector3.forward * z1);
                    v.Add(d * (raiz + env) + Vector3.forward * ponta1); v.Add(d * (raiz + env) + Vector3.forward * ponta0);
                    t.AddRange(verso ? new[] { b, b + 2, b + 1, b, b + 3, b + 2 } : new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
                }
            }
            return Malha("Aletas", v, t);
        }

        static Mesh Caixa(Vector3 tamanho, Vector3 centro)
        {
            var cubo = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var v = new List<Vector3>();
            foreach (var p in cubo.vertices) v.Add(centro + Vector3.Scale(p, tamanho));
            return Malha("Caixa", v, new List<int>(cubo.triangles));
        }

        static Mesh Malha(string nome, List<Vector3> v, List<int> t)
        {
            var m = new Mesh { name = nome };
            m.SetVertices(v); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }
    }
}
