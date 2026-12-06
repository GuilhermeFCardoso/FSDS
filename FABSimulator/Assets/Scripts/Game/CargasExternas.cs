using System.Collections.Generic;
using UnityEngine;

namespace FABSim.Game
{
    public sealed partial class AircraftRig
    {
        sealed class Ponto
        {
            public string Id, Arma = "", NoModelo;
            public Vector3 Topo;
            public float Suporte, DescidaTrilho;
            public GameObject Nova;
            public readonly List<Renderer> Fixas = new List<Renderer>(), Trilho = new List<Renderer>();
            public bool Missil, Bomba;
        }

        // Na ordem em que as cargas sao disparadas ou soltas.
        readonly List<Ponto> pontos = new List<Ponto>();

        Ponto NovoPonto(string id, Vector3 topo, float suporte = 0)
        {
            var p = new Ponto { Id = id, Topo = topo, Suporte = suporte };
            pontos.Add(p);
            return p;
        }

        static void Juntar(List<Renderer> destino, List<Transform> pecas)
        {
            foreach (var t in pecas) destino.Add(t.GetComponent<Renderer>());
        }

        void PontosA29()
        {
            foreach (var (id, lado) in new[] { ("P1", -1), ("P5", 1) })
            {
                var p = NovoPonto(id, new Vector3(lado * 3.43f, -.03f, 1.34f), .08f);
                p.NoModelo = "casulo-foguetes-70";
                Juntar(p.Fixas, Nodes(lado < 0 ? "wing_l.001" : "wing_r.001"));
                foreach (var m in lado < 0 ? "ikmoqsu" : "jlnprtv") Juntar(p.Fixas, Nodes("mod_" + m));
            }
            foreach (var (id, x, y, z, tanque) in new[] { ("P2", -2.45f, -.1f, 1.5f, "break_extra_1"), ("P4", 2.45f, -.1f, 1.5f, "break_extra_3"), ("P3", 0f, -.3f, 1f, "break_extra_4") })
            {
                var p = NovoPonto(id, new Vector3(x, y, z), id == "P3" ? .05f : 0);
                p.NoModelo = "tanque-300l";
                Juntar(p.Fixas, Nodes(tanque));
            }
        }

        void PontosF39E()
        {
            var pilone = Find("Object_23");
            if (pilone == null) return;
            // Coordenadas do arquivo: x para o nariz, y para a asa esquerda, z para cima.
            Vector3 Arq(float x, float y, float z) => root.InverseTransformPoint(pilone.transform.TransformPoint(new Vector3(-x, y, z)));
            foreach (var (id, y) in new[] { ("P1", 4.24f), ("P2", -4.24f) }) NovoPonto(id, Arq(-1.6f, y, -.3f));
            foreach (var (id, y) in new[] { ("P3", 2.92f), ("P4", -2.92f) }) NovoPonto(id, Arq(-.65f, y, -.72f));
            foreach (var (id, y) in new[] { ("P7", .95f), ("P8", -.95f) }) NovoPonto(id, Arq(-1.3f, y, -.5f));
            foreach (var (id, lado, trilhos) in new[] { ("P5", 1, new[] { "Object_33", "Object_37" }), ("P6", -1, new[] { "Object_34", "Object_38" }) })
            {
                var p = NovoPonto(id, Arq(-.15f, 1.94f * lado, -.55f));
                p.DescidaTrilho = p.Topo.y - Arq(-.15f, 1.94f * lado, -.72f).y;
                Juntar(p.Trilho, Nodes(trilhos));
                foreach (var no in new[] { "Object_14", "Object_20" }) Juntar(p.Trilho, Island(no, 1, -1.7f, 1.45f, lado > 0 ? 1.8f : -2.1f, lado > 0 ? 2.1f : -1.8f, -.83f, -.48f));
            }
            NovoPonto("P9", Arq(.15f, 0, -.92f));
            var sensor = NovoPonto("P10", Arq(2.7f, -.67f, -.8f));
            sensor.NoModelo = "casulo-sensor";
            Juntar(sensor.Fixas, Nodes("Object_63", "Object_64", "Object_8"));
            Juntar(sensor.Fixas, Island("Object_23", 1, 1.6f, 3.75f, -.8f, -.52f, -.95f, -.55f));
            Juntar(sensor.Fixas, Island("Object_13", 1, 3.74f, 3.87f, -.81f, -.48f, -1.19f, -.98f));
        }

        public void Armar(IReadOnlyDictionary<string, string> escolhas)
        {
            foreach (var p in pontos)
            {
                string id = escolhas.TryGetValue(p.Id, out var e) ? e : "";
                if (id == p.Arma && (p.Nova != null || id == "" || id == p.NoModelo)) { Mostrar(p, true); continue; }
                p.Arma = id;
                if (p.Nova != null) Object.Destroy(p.Nova);
                p.Nova = null;
                var categoria = GameData.Arma(id)?.categoria ?? "";
                p.Missil = categoria.StartsWith("ar-ar");
                p.Bomba = categoria.Contains("bomba");
                if (id != "" && id != p.NoModelo)
                {
                    p.Nova = ModeloCarga.Criar(id, root);
                    p.Nova.transform.localPosition = p.Topo + Vector3.down * (p.Suporte + ModeloCarga.Raio(id) + (p.Missil ? p.DescidaTrilho : 0));
                    if (p.Suporte > 0) ModeloCarga.Suporte(p.Nova.transform, p.Suporte);
                }
                Mostrar(p, true);
            }
        }

        public void Gastar(int misseis, int bombas, bool alijado)
        {
            int m = -misseis, b = -bombas;
            foreach (var p in pontos) { if (p.Missil) m++; if (p.Bomba) b++; }
            foreach (var p in pontos) Mostrar(p, !alijado && !(p.Missil && m-- > 0) && !(p.Bomba && b-- > 0));
        }

        static void Mostrar(Ponto p, bool presente)
        {
            if (p.Nova != null && p.Nova.activeSelf != presente) p.Nova.SetActive(presente);
            foreach (var r in p.Fixas) r.enabled = presente && p.Arma == p.NoModelo;
            foreach (var r in p.Trilho) r.enabled = p.Arma == "" || p.Missil;
        }
    }
}
