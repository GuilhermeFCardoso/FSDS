using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CesiumForUnity;
using Unity.Mathematics;
using UnityEngine;

namespace FABSim.Game
{
    // Luzes noturnas: distribuicao pela imagem Black Marble (NASA GIBS), ruas do OpenStreetMap (OpenFreeMap) perto do aviao.
    public sealed class Cidades : MonoBehaviour
    {
        const double D2R = Math.PI / 180, R = 6371000, Grau = 0.25;
        const int Luz = 8;
        static readonly Color Sodio = new Color(1f, 0.66f, 0.28f), Branca = new Color(1f, 0.86f, 0.62f), Led = new Color(0.78f, 0.87f, 1f);

        class Celula { public bool Perto; public GameObject Go; }

        readonly Dictionary<(int, int), Celula> celulas = new Dictionary<(int, int), Celula>();
        readonly Dictionary<string, Task<Color32[]>> blocos = new Dictionary<string, Task<Color32[]>>();
        FlightController f;
        double desvio;

        void Start() => Laco();

        static double Metros(double lat1, double lon1, double lat2, double lon2) => Rota.Dist(lat1, lon1, lat2, lon2);

        async void Laco()
        {
            f = GetComponent<FlightController>();
            while (this != null && !f.Ready) await Awaitable.WaitForSecondsAsync(0.5f);
            if (this == null) return;
            var s = f.S;
            double lat0 = s.Lat / D2R, lon0 = s.Lon / D2R;
            var ortometrica = await Altitudes(10, lat0, lon0, 0);
            desvio = ortometrica == null ? 0 : s.Z - s.Diag.Agl - ortometrica(lat0, lon0);
            while (this != null)
            {
                double lat = f.S.Lat / D2R, lon = f.S.Lon / D2R;
                foreach (var k in celulas.Keys.Where(k => Metros(lat, lon, (k.Item1 + 0.5) * Grau, (k.Item2 + 0.5) * Grau) > 220000).ToList()) Remover(k);
                (int, int) alvo = default; double melhor = double.MaxValue; bool perto = false;
                int ci = (int)Math.Floor(lat / Grau), cj = (int)Math.Floor(lon / Grau);
                for (int i = ci - 7; i <= ci + 7; i++)
                    for (int j = cj - 8; j <= cj + 8; j++)
                    {
                        double d = Metros(lat, lon, (i + 0.5) * Grau, (j + 0.5) * Grau);
                        if (d > 180000 || d >= melhor) continue;
                        bool p = d < 55000;
                        if (celulas.TryGetValue((i, j), out var c) && (c.Perto == p || (c.Perto && d < 80000))) continue;
                        melhor = d; alvo = (i, j); perto = p;
                    }
                if (melhor == double.MaxValue) await Awaitable.WaitForSecondsAsync(3);
                else await Construir(alvo, perto);
            }
        }

        void Remover((int, int) k)
        {
            var go = celulas[k].Go;
            celulas.Remove(k);
            if (go == null) return;
            foreach (var m in go.GetComponentsInChildren<MeshFilter>()) Destroy(m.sharedMesh);
            Destroy(go);
        }

        async Task Construir((int i, int j) k, bool perto)
        {
            double s = k.i * Grau, w = k.j * Grau, lat = s + Grau / 2, lon = w + Grau / 2;
            var luz = await Mosaico(Luz, s, w, t => $"https://gibs.earthdata.nasa.gov/wmts/epsg3857/best/VIIRS_Black_Marble/default/2016-01-01/GoogleMapsCompatible_Level8/8/{t.y}/{t.x}.png");
            var alt = await Altitudes(perto ? 10 : 8, s, w, Grau);
            if (this == null) return;
            if (celulas.ContainsKey((k.i, k.j))) Remover((k.i, k.j));
            var cel = celulas[(k.i, k.j)] = new Celula { Perto = perto };
            if (luz == null || alt == null) return;

            double h0 = alt(lat, lon) + desvio, cl = Math.Cos(lat * D2R);
            Vector3 Local(double la, double lo, double acima)
            {
                double x = (lo - lon) * D2R * R * cl, z = (la - lat) * D2R * R;
                return new Vector3((float)x, (float)(alt(la, lo) + desvio + acima - h0 - (x * x + z * z) / (2 * R)), (float)z);
            }
            // O aerodromo tem o proprio balizamento: nada de casas sobre as pistas.
            var pistas = BaseDb.All.Where(b => Metros(lat, lon, b.lat, b.lon) < 30000).SelectMany(b => b.pistas).ToArray();
            bool NoAerodromo(double la, double lo)
            {
                foreach (var p in pistas)
                {
                    double m = D2R * R, c = Math.Cos(p.cabeceira_a.lat * D2R);
                    double n = (p.cabeceira_b.lat - p.cabeceira_a.lat) * m, e = (p.cabeceira_b.lon - p.cabeceira_a.lon) * m * c;
                    double pn = (la - p.cabeceira_a.lat) * m, pe = (lo - p.cabeceira_a.lon) * m * c, len = Math.Sqrt(n * n + e * e);
                    double ao = (pn * n + pe * e) / len, fora = (pe * n - pn * e) / len;
                    if (ao > -500 && ao < len + 500 && Math.Abs(fora) < 140) return true;
                }
                return false;
            }
            double Brilho(double la, double lo) => NoAerodromo(la, lo) ? 0 : Math.Max(0, Math.Min(1, (luz(la, lo).r - 55) / 200.0));

            var pontos = await Task.Run(() =>
            {
                var l = new Luzes();
                var rnd = new System.Random(k.i * 4096 + k.j);
                double dlon = 360.0 / (256 << Luz), dlat = dlon * cl;
                for (double la = s; la < s + Grau; la += dlat)
                    for (double lo = w; lo < w + Grau; lo += dlon)
                    {
                        double b = Brilho(la + dlat / 2, lo + dlon / 2);
                        if (b <= 0.03) continue;
                        double quantos = perto ? Math.Pow(b, 1.4) * 45 : b * b * 6;
                        for (int n = (int)(quantos + rnd.NextDouble()); n > 0; n--)
                        {
                            double pa = la + rnd.NextDouble() * dlat, po = lo + rnd.NextDouble() * dlon, t = rnd.NextDouble();
                            if (NoAerodromo(pa, po)) continue;
                            var cor = (t < 0.6 ? Sodio : t < 0.85 ? Branca : Led) * (float)(0.25 + 0.6 * rnd.NextDouble());
                            l.Add(Local(pa, po, 25), cor, perto ? 6 : 45, perto ? 1.3f : 1.2f);
                        }
                    }
                return l;
            });
            if (this == null || !celulas.ContainsKey((k.i, k.j))) return;
            cel.Go = new GameObject($"Cidade {k.i} {k.j}");
            cel.Go.transform.SetParent(f.georeference.transform, false);
            var anchor = cel.Go.AddComponent<CesiumGlobeAnchor>();
            anchor.adjustOrientationForGlobeWhenMoving = false;
            anchor.longitudeLatitudeHeight = new double3(lon, lat, h0);
            anchor.rotationEastUpNorth = Quaternion.identity;
            anchor.detectTransformChanges = false;
            if (pontos.Total > 0) pontos.Criar("Casas", cel.Go.transform);
            if (perto) Vias(k, cel, Local, Brilho);
        }

        async void Vias((int i, int j) k, Celula cel, Func<double, double, double, Vector3> local, Func<double, double, double> brilho)
        {
            double s = k.i * Grau, w = k.j * Grau;
            var vias = await MapaVetorial.Area(11, s, w, s + Grau, w + Grau, "transportation");
            if (vias == null || this == null) return;
            var pontos = await Task.Run(() =>
            {
                var l = new Luzes();
                var rnd = new System.Random(k.i * 4096 + k.j);
                foreach (var via in vias)
                {
                    bool rodovia = via.Classe == "motorway" || via.Classe == "trunk";
                    if (!rodovia && via.Classe != "primary" && via.Classe != "secondary" && via.Classe != "tertiary") continue;
                    if (via.Tunel == "tunnel") continue;
                    foreach (var linha in via.Partes)
                        foreach (var (la, lo, _, _) in MapaVetorial.Percorrer(linha, 45))
                        {
                            // Fora da mancha urbana as estradas brasileiras nao tem iluminacao.
                            if (!via.Dentro(la, lo) || la < s || la >= s + Grau || lo < w || lo >= w + Grau || brilho(la, lo) < 0.12) continue;
                            l.Add(local(la, lo, 22), (rodovia || rnd.NextDouble() < 0.6 ? Sodio : Led) * (rodovia ? 1f : 0.75f), 8, 1.5f);
                        }
                }
                return l;
            });
            if (this != null && cel.Go != null && pontos.Total > 0) pontos.Criar("Vias", cel.Go.transform);
        }

        async Task<Func<double, double, double>> Altitudes(int z, double s, double w, double tamanho)
        {
            var px = await Mosaico(z, s, w, t => $"https://s3.amazonaws.com/elevation-tiles-prod/terrarium/{z}/{t.x}/{t.y}.png", tamanho);
            if (px == null) return null;
            return (la, lo) => { var c = px(la, lo); return Math.Max(0, c.r * 256 + c.g + c.b / 256.0 - 32768); };
        }

        static (double x, double y) Mercator(int z, double lat, double lon) =>
            ((lon + 180) / 360 * (1 << z), (1 - Math.Log(Math.Tan(Math.PI / 4 + lat * D2R / 2)) / Math.PI) / 2 * (1 << z));

        // Baixa os blocos que cobrem a celula e devolve um leitor de pixel por latitude/longitude.
        async Task<Func<double, double, Color32>> Mosaico(int z, double s, double w, Func<(int x, int y), string> url, double tamanho = Grau)
        {
            var (x0, y0) = Mercator(z, s + tamanho, w);
            var (x1, y1) = Mercator(z, s, w + tamanho);
            var mapa = new Dictionary<(int, int), Color32[]>();
            for (int x = (int)x0; x <= (int)x1; x++)
                for (int y = (int)y0; y <= (int)y1; y++)
                {
                    var px = await Bloco(url((x, y)));
                    if (px == null) return null;
                    mapa[(x, y)] = px;
                }
            return (la, lo) =>
            {
                var (x, y) = Mercator(z, la, lo);
                int tx = Math.Max((int)x0, Math.Min((int)x1, (int)x)), ty = Math.Max((int)y0, Math.Min((int)y1, (int)y));
                int c = Math.Max(0, Math.Min(255, (int)((x - tx) * 256))), l = Math.Max(0, Math.Min(255, (int)((y - ty) * 256)));
                return mapa[(tx, ty)][(255 - l) * 256 + c];
            };
        }

        Task<Color32[]> Bloco(string url)
        {
            if (blocos.TryGetValue(url, out var t) && !(t.IsCompleted && t.Result == null)) return t;
            return blocos[url] = Baixar();

            async Task<Color32[]> Baixar()
            {
                var bytes = await Rede.Bytes(url);
                if (bytes == null) return null;
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
                tex.LoadImage(bytes);
                var px = tex.GetPixels32();
                Destroy(tex);
                return px;
            }
        }
    }
}
