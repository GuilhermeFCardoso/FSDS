using System;
using System.Collections.Generic;
using System.Globalization;
using FABSim.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace FABSim.Game
{
    // Trafego aereo real (ADS-B) como figurantes: nao entram no combate e nao podem ser alvos.
    public sealed class Trafego
    {
        [Serializable] class Aeronave { public string hex, flight, t, category; public double lat, lon, alt_baro, alt_geom, gs, track, baro_rate, seen_pos; }
        [Serializable] class Resposta { public Aeronave[] ac, aircraft; }

        public sealed class Voo
        {
            public string Id, Nome, Tipo, Categoria;
            public V3 Pos, Vel;
            public double Rumo;
            internal V3 Alvo, Desvio;
            internal float Atualizado, Visto;
            internal GameObject Visual;
        }

        const double Intervalo = 12, RaioNm = 110, Visivel = 45000, Pes = 0.3048, No = 0.514444;
        const int MaximoVisiveis = 24;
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
            foreach (var v in voos.Values)
            {
                if (Time.unscaledTime - v.Visto > 45) { velhos.Add(v.Id); continue; }
                v.Alvo += v.Vel * dt;
                // A correcao de cada leitura nova e diluida em alguns segundos, para o aviao nao saltar.
                v.Desvio *= Math.Exp(-dt / 3);
                v.Pos = v.Alvo + v.Desvio;
                bool perto = Cm.Dist(v.Pos, k.Sess.Pl.Pos) < Visivel;
                // Um modelo novo por quadro, para a chegada de uma leva nao travar o jogo.
                if (perto && v.Visual == null && !criou && visiveis < MaximoVisiveis) { v.Visual = Pegar(v); criou = true; visiveis++; }
                else if (!perto && v.Visual != null) Devolver(v);
                if (v.Visual == null) continue;
                v.Visual.transform.position = k.World(v.Pos);
                var dir = Combate.Dir(v.Vel);
                if (dir.sqrMagnitude > 1) v.Visual.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            }
            foreach (var id in velhos) { Devolver(voos[id]); voos.Remove(id); }
        }

        static string Modelo(Voo v) => v.Categoria == "A7" ? "EUA_MH60" : v.Categoria == "A1" ? "NARCO_Cessna172" : v.Categoria == "A2" ? "NARCO_Cessna421" : "EUA_P8";

        static float Comprimento(string tipo)
        {
            if (string.IsNullOrEmpty(tipo)) return 38;
            if (tipo.StartsWith("B77") || tipo.StartsWith("B74")) return 72;
            if (tipo.StartsWith("A33") || tipo.StartsWith("A35") || tipo.StartsWith("B78") || tipo.StartsWith("B76")) return 60;
            if (tipo == "A321" || tipo == "A21N") return 44.5f;
            if (tipo.StartsWith("AT7") || tipo.StartsWith("AT4")) return 27;
            if (tipo.StartsWith("E1") || tipo.StartsWith("E2")) return 36;
            return 38;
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
            go.transform.localScale = Vector3.one * (modelo == "EUA_P8" ? Comprimento(v.Tipo) / 39.5f : 1);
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
                if (a.alt_baro < -1000 || (a.lat == 0 && a.lon == 0) || a.gs < 40) continue;
                double alt = (a.alt_geom != 0 ? a.alt_geom : a.alt_baro) * Pes, rumo = a.track * Math.PI / 180;
                var vel = new V3(Math.Sin(rumo) * a.gs * No, Math.Cos(rumo) * a.gs * No, a.baro_rate * Pes / 60);
                var pos = k.ToEnu(a.lat * Math.PI / 180, a.lon * Math.PI / 180, alt) + vel * a.seen_pos;
                if (!voos.TryGetValue(a.hex, out var v))
                {
                    string nome = (a.flight ?? "").Trim();
                    voos[a.hex] = v = new Voo { Id = a.hex, Nome = nome.Length > 0 ? nome : a.hex, Tipo = a.t, Categoria = a.category };
                    v.Pos = pos;
                }
                v.Desvio = v.Pos - pos;
                if (v.Desvio.Length > 5000) v.Desvio = default;
                v.Alvo = pos; v.Vel = vel; v.Rumo = a.track;
                v.Visto = Time.unscaledTime;
            }
        }
    }
}
