using System;
using System.Collections.Generic;
using System.Linq;
using CesiumForUnity;
using Unity.Mathematics;
using UnityEngine;

namespace FABSim.Game
{
    // Auxilios luminosos da pista conforme o ROTAER, mais taxis e patios do OpenStreetMap.
    public static class Balizamento
    {
        const double D2R = Math.PI / 180, R2D = 180 / Math.PI;
        static readonly Color Branca = new Color(1f, 0.92f, 0.76f), Ambar = new Color(1f, 0.62f, 0.1f), Verde = new Color(0.15f, 1f, 0.45f),
            Vermelha = new Color(1f, 0.08f, 0.05f), Azul = new Color(0.15f, 0.35f, 1f), Patio = new Color(1f, 0.78f, 0.45f);

        public static void Pista(BuiltRunway r, bool acesas)
        {
            var rw = r.Data;
            double L = r.Length, W = r.Width, trecho = Math.Min(600, L / 2);
            var papi = new Luzes();
            var l = new Luzes { Ganho = 1.8f };
            for (int e = 0; e < 2; e++)
            {
                double thr = e == 0 ? rw.thr_a_m : rw.thr_b_m, rampa = e == 0 ? rw.papi_a : rw.papi_b;
                int als = e == 0 ? rw.als_a : rw.als_b;
                // d: distancia a partir da cabeceira deste lado; c: positivo a direita de quem pousa nele.
                Vector3 P(double d, double c, double h = 0.5) => r.Ponto(e == 0 ? thr + d : L - thr - d, e == 0 ? c : -c, h);
                var frente = e == 0 ? Vector3.back : Vector3.forward;

                if (rampa > 0)
                    for (int k = 0; k < 4; k++)
                        papi.Add(P(300, -(W / 2 + 15 + k * 9), 1), Branca * 1.6f, 1.6f, 3f, frente, (float)((rampa + 0.5 - k / 3.0) * D2R));
                if (!acesas) continue;

                for (double c = -W / 2; c <= W / 2 + 0.1; c += 3)
                {
                    l.Add(P(0, c), Verde, 1.2f, 2.2f, frente);
                    l.Add(r.Ponto(e == 0 ? L : 0, c, 0.5), Vermelha, 1.2f, 2.2f, frente);
                }
                if (rw.zona_toque)
                    for (double d = 30; d <= 900; d += 60)
                        foreach (double c in new[] { -12, -10.5, -9, 9, 10.5, 12 }) l.Add(P(d, c, 0.2), Branca, 0.5f, 1.4f, frente);
                if (rw.eixo)
                    for (double a = 15; a < L; a += 15)
                    {
                        double resta = e == 0 ? L - a : a;
                        var cor = resta < 300 || (resta < 900 && (int)(resta / 15) % 2 == 0) ? Vermelha : Branca;
                        l.Add(r.Ponto(a, 0, 0.2), cor, 0.5f, 1.4f, frente);
                    }

                if (als == 0) continue;
                double alcance = als == 2 ? 900 : 420;
                for (double d = 30; d <= alcance; d += 30)
                {
                    for (int c = -2; c <= 2; c++) l.Add(P(-d, c, 1), Branca, 1f, 2f, frente);
                    if (als == 2 && d > 270) l.Add(P(-d, 0, 1.5), Color.white * 3, 2.5f, 4f, frente, -(float)((alcance - d) / alcance + 0.001));
                    if (als == 2 && rw.zona_toque && d <= 270)
                        foreach (int c in new[] { -12, -10, 10, 12 }) l.Add(P(-d, c, 1), Vermelha, 1f, 2f, frente);
                }
                for (double c = -15; c <= 15; c += 1.5) l.Add(P(-Math.Min(300, alcance), c, 1), Branca, 1f, 2f, frente);
            }

            if (acesas)
                for (double a = 0; a <= L; a += 60)
                    foreach (double c in new[] { -W / 2 - 1, W / 2 + 1 })
                    {
                        bool indo = a > L - trecho, voltando = a < trecho;
                        if (!indo && !voltando) { l.Add(r.Ponto(a, c, 0.4), Branca * 0.8f, 1.2f, 2.2f); continue; }
                        l.Add(r.Ponto(a, c, 0.4), indo ? Ambar : Branca, 1.2f, 2.2f, Vector3.back);
                        l.Add(r.Ponto(a, c, 0.4), voltando ? Ambar : Branca, 1.2f, 2.2f, Vector3.forward);
                    }

            if (papi.Total > 0) papi.Criar("PAPI", r.Raiz);
            if (l.Total > 0) l.Criar("Luzes", r.Raiz);
        }

        public static async void Patios(Cesium3DTileset terreno, List<BuiltRunway> pistas)
        {
            var cantos = pistas.SelectMany(r => new[] { r.Data.cabeceira_a, r.Data.cabeceira_b }).ToList();
            var vias = await MapaVetorial.Area(14, cantos.Min(c => c.lat) - 0.006, cantos.Min(c => c.lon) - 0.006, cantos.Max(c => c.lat) + 0.006, cantos.Max(c => c.lon) + 0.006, "aeroway");
            var referencia = pistas[0];
            if (vias == null || referencia.Raiz == null) return;

            var pontos = new List<(double lat, double lon, Color cor, float metros, float pixels, double altura)>();
            bool NaPista(double lat, double lon) => pistas.Any(r =>
            {
                r.ToLocal(lat * D2R, lon * D2R, out double a, out double c);
                return a > -20 && a < r.Length + 20 && Math.Abs(c) < r.Width / 2 + 5;
            });
            (double lat, double lon)? farol = null;
            foreach (var via in vias)
            {
                bool patio = via.Classe == "apron";
                if (!patio && via.Classe != "taxiway") continue;
                foreach (var linha in via.Partes)
                    foreach (var (lat, lon, dn, de) in MapaVetorial.Percorrer(linha, patio ? 50 : 30))
                    {
                        if (!via.Dentro(lat, lon)) continue;
                        if (patio) { pontos.Add((lat, lon, Patio, 3.5f, 2.5f, 10)); farol ??= (lat, lon); continue; }
                        foreach (int lado in new[] { -11, 11 })
                        {
                            double la = lat - de * lado / RunwayBuilder.RE * R2D, lo = lon + dn * lado / (RunwayBuilder.RE * Math.Cos(lat * D2R)) * R2D;
                            if (!NaPista(la, lo)) pontos.Add((la, lo, Azul, 0.8f, 1.6f, 0.5));
                        }
                    }
            }
            if (farol is { } f)
            {
                pontos.Add((f.lat, f.lon, Color.white * 3, 3f, 4f, 30));
                pontos.Add((f.lat, f.lon, Verde * 3, 3f, 4f, 30));
            }
            if (pontos.Count == 0) return;

            var alturas = await terreno.SampleHeightMostDetailed(pontos.Select(p => new double3(p.lon, p.lat, 0)).ToArray());
            if (referencia.Raiz == null) return;
            var l = new Luzes();
            for (int i = 0; i < pontos.Count; i++)
            {
                if (!alturas.sampleSuccess[i]) continue;
                var p = pontos[i];
                referencia.ToLocal(p.lat * D2R, p.lon * D2R, out double a, out double c);
                double dz = a - referencia.Length / 2;
                var pos = new Vector3((float)c, (float)(alturas.longitudeLatitudeHeightPositions[i].z + p.altura - referencia.MidH - (dz * dz + c * c) / (2 * RunwayBuilder.RE)), (float)dz);
                // Os dois ultimos pontos sao o farol rotativo: lampejos alternados branco e verde.
                float modo = farol != null && i >= pontos.Count - 2 ? -(i == pontos.Count - 1 ? 0.5f : 0.001f) : 0;
                l.Add(pos, p.cor, p.metros, p.pixels, default, modo);
            }
            if (l.Total > 0) l.Criar("Patios", referencia.Raiz);
        }
    }
}
