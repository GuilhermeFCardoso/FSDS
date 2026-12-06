using System;
using System.Collections.Generic;
using System.Globalization;
using FABSim.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace FABSim.Game
{
    // Trafego aereo real (ADS-B): pode ser designado e identificado, mas nao recebe disparo.
    public sealed class Trafego
    {
        [Serializable] class Aeronave { public string hex, flight, t, category; public double lat, lon, alt_baro, alt_geom, gs, track, baro_rate, seen_pos; }
        [Serializable] class Resposta { public Aeronave[] ac, aircraft; }

        public sealed class Voo
        {
            public string Id, Nome, Tipo, Categoria;
            public V3 Pos, Vel;
            public double Rumo;
            public CivilUnit Unidade;
            internal V3 Alvo, VelAlvo;
            internal double Curva, RumoLido;
            internal float Medido, Visto;
            internal GameObject Visual;
        }

        const double Intervalo = 12, RaioNm = 110, Mostra = 60000, Some = 70000, Pes = 0.3048, No = 0.514444;
        const int MaximoVisiveis = 30;
        static readonly string[] Fontes =
        {
            "https://api.adsb.lol/v2/lat/{0}/lon/{1}/dist/{2}",
            "https://opendata.adsb.fi/api/v2/lat/{0}/lon/{1}/dist/{2}",
        };
        public const string Credito = "Tráfego real: adsb.lol (ODbL) / adsb.fi";

        readonly Combate k;
        readonly FlightController f;
        readonly Dictionary<string, Voo> voos = new Dictionary<string, Voo>();
        readonly List<string> velhos = new List<string>();
        readonly Dictionary<string, Stack<GameObject>> pool = new Dictionary<string, Stack<GameObject>>();
        float proxima = 3;
        bool pedindo;
        int fonte, visiveis;

        public IReadOnlyCollection<Voo> Voos => voos.Values;
        public int Total => voos.Count;

        public Trafego(Combate k, FlightController f) { this.k = k; this.f = f; }

        public void Atualizar(float dt)
        {
            proxima -= Time.unscaledDeltaTime;
            if (proxima <= 0 && !pedindo) Pedir();
            velhos.Clear();
            bool criou = false;
            var jogador = k.Sess.Pl.Pos;
            foreach (var v in voos.Values)
            {
                float sumido = Time.unscaledTime - v.Visto;
                double d = Cm.Dist(v.Pos, jogador);
                // Falhas de cobertura do ADS-B duram muito: perto do jogador o aviao segue a rota estimada por mais tempo.
                if (sumido > 240 || sumido > 90 && d > 15000) { velhos.Add(v.Id); continue; }
                Mover(v, dt, d);
                if (d < Mostra && v.Visual == null && !criou && visiveis < MaximoVisiveis) { v.Visual = Pegar(v); criou = true; visiveis++; }
                else if (d > Some && v.Visual != null) Devolver(v);
                if (v.Visual == null) continue;
                v.Visual.transform.position = k.World(v.Pos);
                var dir = Combate.Dir(v.Vel);
                if (dir.sqrMagnitude > 1) v.Visual.transform.rotation = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0, 0, (float)(-Math.Atan(v.Curva * v.Vel.Length / 9.81) * 57.3));
            }
            foreach (var id in velhos) { var v = voos[id]; Devolver(v); v.Unidade.Gone = true; k.Sess.Civis.Remove(v.Unidade); voos.Remove(id); }
        }

        // O aviao nunca salta para a leitura nova: ajusta a velocidade ate alcancar a posicao estimada.
        static void Mover(Voo v, float dt, double distancia)
        {
            if (Time.unscaledTime - v.Medido < 20)
            {
                double c = Math.Cos(v.Curva * dt), s = Math.Sin(v.Curva * dt);
                v.VelAlvo = new V3(v.VelAlvo.X * c + v.VelAlvo.Y * s, v.VelAlvo.Y * c - v.VelAlvo.X * s, v.VelAlvo.Z);
            }
            else { v.Curva = 0; v.VelAlvo.Z *= Math.Exp(-dt / 10); }
            v.Alvo += v.VelAlvo * dt;
            var erro = v.Alvo - v.Pos;
            if (erro.Length > 10000 && distancia > 25000) { v.Pos = v.Alvo; v.Vel = v.VelAlvo; erro = default; }
            var ajuste = erro * 0.125;
            double limite = v.VelAlvo.Length * 0.25;
            if (ajuste.Length > limite) ajuste = ajuste * (limite / ajuste.Length);
            v.Vel += (v.VelAlvo + ajuste - v.Vel) * (1 - Math.Exp(-dt / 2));
            v.Pos += v.Vel * dt;
            v.Rumo = (Math.Atan2(v.Vel.X, v.Vel.Y) * 180 / Math.PI + 360) % 360;
            v.Unidade.Pos = v.Pos; v.Unidade.Vel = v.Vel;
        }

        static string Modelo(Voo v) => v.Categoria == "A7" ? "EUA_MH60" : v.Categoria == "A1" ? "NARCO_Cessna172" : v.Categoria == "A2" ? "NARCO_Cessna421" : Aviao(v.Tipo ?? "");

        static string Aviao(string t)
        {
            if (t == "P8") return "EUA_P8";
            if (t.StartsWith("B3")) return "CIV_B38M";
            if (t.StartsWith("B73")) return "CIV_B738";
            if (t.StartsWith("E1") || t.StartsWith("E2") || t.StartsWith("E7") || t.StartsWith("CRJ")) return "CIV_E175";
            if (t.StartsWith("B74") || t.StartsWith("B76") || t.StartsWith("B77") || t.StartsWith("B78") || t.StartsWith("A33") || t.StartsWith("A34") || t.StartsWith("A35")) return "CIV_B789";
            return "CIV_A320";
        }

        static float Comprimento(string t)
        {
            switch (t)
            {
                case "A318": return 31.4f;
                case "A319": case "A19N": return 33.8f;
                case "A321": case "A21N": return 44.5f;
                case "B737": case "B37M": return 33.6f;
                case "B739": case "B39M": return 42.2f;
                case "E170": return 29.9f;
                case "E190": case "E290": return 36.2f;
                case "E195": return 38.7f;
                case "E295": return 41.5f;
                case "B788": return 56.7f;
                case "B78X": return 68.3f;
            }
            if (string.IsNullOrEmpty(t)) return 37.6f;
            if (t.StartsWith("B77") || t.StartsWith("B74") || t.StartsWith("A35")) return 70;
            if (t.StartsWith("A33") || t.StartsWith("A34")) return 62;
            if (t.StartsWith("B76")) return 55;
            if (t.StartsWith("AT7") || t.StartsWith("AT4")) return 27;
            return ModelFit.Table[Aviao(t)].Length;
        }

        GameObject Pegar(Voo v)
        {
            string modelo = Modelo(v);
            GameObject go;
            if (pool.TryGetValue(modelo, out var livres) && livres.Count > 0) go = livres.Pop();
            else
            {
                go = new GameObject("Trafego " + modelo);
                ModelFit.Spawn(modelo, go.transform);
            }
            go.name = "Trafego " + modelo;
            go.transform.localScale = Vector3.one * (modelo == Aviao(v.Tipo ?? "") ? Comprimento(v.Tipo) / ModelFit.Table[modelo].Length : 1);
            go.SetActive(true);
            return go;
        }

        void Devolver(Voo v)
        {
            if (v.Visual == null) return;
            string modelo = Modelo(v);
            v.Visual.SetActive(false);
            if (!pool.TryGetValue(modelo, out var livres)) pool[modelo] = livres = new Stack<GameObject>();
            livres.Push(v.Visual);
            v.Visual = null;
            visiveis--;
        }

        void Pedir()
        {
            pedindo = true;
            double lat = f.S.Lat * 180 / Math.PI, lon = f.S.Lon * 180 / Math.PI;
            string url = string.Format(CultureInfo.InvariantCulture, Fontes[fonte], Math.Round(lat, 3), Math.Round(lon, 3), RaioNm);
            var req = UnityWebRequest.Get(url);
            req.timeout = 8;
            req.SetRequestHeader("User-Agent", "FABSimulator/1.0");
            req.SendWebRequest().completed += _ =>
            {
                pedindo = false;
                proxima = (float)Intervalo;
                if (req.result == UnityWebRequest.Result.Success) Ler(req.downloadHandler.text);
                else Debug.LogWarning($"[Trafego] {req.error}");
                // As fontes tem coberturas diferentes: alternar entre elas soma as duas.
                fonte = (fonte + 1) % Fontes.Length;
                req.Dispose();
            };
        }

        void Ler(string json)
        {
            var r = JsonUtility.FromJson<Resposta>(json.Replace("\"alt_baro\":\"ground\"", "\"alt_baro\":-100000"));
            var lista = r.ac != null && r.ac.Length > 0 ? r.ac : r.aircraft;
            if (lista == null) return;
            foreach (var a in lista)
            {
                if ((a.lat == 0 && a.lon == 0) || a.gs < 40) continue;
                voos.TryGetValue(a.hex, out var v);
                if (a.alt_baro < -1000) { if (v != null) v.VelAlvo.Z = 0; continue; }
                float medido = Time.unscaledTime - (float)a.seen_pos;
                // As duas fontes se alternam: leitura mais velha que a ja aplicada puxaria o aviao para tras.
                if (v != null && medido <= v.Medido + 0.5f) { v.Visto = Time.unscaledTime; continue; }
                double alt = (a.alt_geom != 0 ? a.alt_geom : a.alt_baro) * Pes, rumo = a.track * Math.PI / 180;
                var vel = new V3(Math.Sin(rumo) * a.gs * No, Math.Cos(rumo) * a.gs * No, a.baro_rate * Pes / 60);
                var pos = k.ToEnu(a.lat * Math.PI / 180, a.lon * Math.PI / 180, alt) + vel * a.seen_pos;
                if (v == null)
                {
                    string nome = (a.flight ?? "").Trim();
                    nome = nome.Length > 0 ? nome : a.hex;
                    voos[a.hex] = v = new Voo { Id = a.hex, Nome = nome, Tipo = a.t, Categoria = a.category, Pos = pos, Vel = vel, RumoLido = rumo, Medido = medido };
                    v.Unidade = new CivilUnit { Id = -voos.Count, Name = nome, Tipo = a.t, Pos = pos, Vel = vel, R = 18 };
                    k.Sess.Civis.Add(v.Unidade);
                }
                else
                {
                    double intervalo = medido - v.Medido;
                    v.Curva = intervalo > 2 && intervalo < 40 ? Cm.Clamp(Math.IEEERemainder(rumo - v.RumoLido, 2 * Math.PI) / intervalo, -0.05, 0.05) : 0;
                }
                v.Alvo = pos; v.VelAlvo = vel; v.RumoLido = rumo; v.Medido = medido;
                v.Visto = Time.unscaledTime;
            }
        }
    }
}
