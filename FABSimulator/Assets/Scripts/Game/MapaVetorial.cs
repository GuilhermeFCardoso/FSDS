using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace FABSim.Game
{
    public sealed class Feicao
    {
        public string Classe, Tunel;
        public readonly List<List<(double lat, double lon)>> Partes = new List<List<(double, double)>>();
        public double S, W, N, E;
        // Os blocos se sobrepoem nas bordas: cada ponto pertence a um bloco so.
        public bool Dentro(double lat, double lon) => lat >= S && lat < N && lon >= W && lon < E;
    }

    // Blocos vetoriais do OpenStreetMap servidos pelo OpenFreeMap (formato Mapbox Vector Tile).
    public static class MapaVetorial
    {
        [Serializable] class TileJson { public string[] tiles; }
        static Task<string> modelo;
        static string pasta;

        static (int x, int y) Indice(int z, double lat, double lon) =>
            ((int)((lon + 180) / 360 * (1 << z)), (int)((1 - Math.Log(Math.Tan(Math.PI / 4 + lat * Math.PI / 360)) / Math.PI) / 2 * (1 << z)));

        public static async Task<List<Feicao>> Area(int z, double s, double w, double n, double e, string camada)
        {
            var (x0, y0) = Indice(z, n, w);
            var (x1, y1) = Indice(z, s, e);
            var lista = new List<Feicao>();
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                {
                    var bytes = await Bytes(z, x, y);
                    if (bytes == null) return null;
                    int bx = x, by = y;
                    lista.AddRange(await Task.Run(() => Ler(bytes, z, bx, by, camada)));
                }
            return lista;
        }

        static async Task<byte[]> Bytes(int z, int x, int y)
        {
            if (pasta == null) pasta = Path.Combine(Application.persistentDataPath, "mapa");
            var arquivo = Path.Combine(pasta, $"{z}_{x}_{y}.pbf");
            if (File.Exists(arquivo)) return File.ReadAllBytes(arquivo);
            if (modelo == null || (modelo.IsCompleted && modelo.Result == null)) modelo = Modelo();
            var url = await modelo;
            if (url == null) return null;
            var bytes = await Rede.Bytes(url.Replace("{z}", z.ToString()).Replace("{x}", x.ToString()).Replace("{y}", y.ToString()));
            if (bytes == null) return null;
            Directory.CreateDirectory(pasta);
            File.WriteAllBytes(arquivo, bytes);
            return bytes;
        }

        static async Task<string> Modelo()
        {
            var json = await Rede.Texto(UnityWebRequest.Get("https://tiles.openfreemap.org/planet"));
            return json == null ? null : JsonUtility.FromJson<TileJson>(json).tiles?[0];
        }

        struct Pb
        {
            public byte[] B;
            public int P, Fim;
            public bool Mais => P < Fim;

            public ulong Varint()
            {
                ulong v = 0;
                for (int desloc = 0; ; desloc += 7)
                {
                    byte b = B[P++];
                    v |= (ulong)(b & 127) << desloc;
                    if (b < 128) return v;
                }
            }

            public int Campo(out Pb sub, out ulong valor)
            {
                ulong chave = Varint();
                sub = default; valor = 0;
                switch ((int)(chave & 7))
                {
                    case 0: valor = Varint(); break;
                    case 2: int n = (int)Varint(); sub = new Pb { B = B, P = P, Fim = P + n }; P += n; break;
                    case 5: P += 4; break;
                    default: P += 8; break;
                }
                return (int)(chave >> 3);
            }

            public string Texto() => Encoding.UTF8.GetString(B, P, Fim - P);
        }

        static List<Feicao> Ler(byte[] bytes, int z, int x, int y, string camada)
        {
            var lista = new List<Feicao>();
            var bloco = new Pb { B = bytes, Fim = bytes.Length };
            while (bloco.Mais)
            {
                if (bloco.Campo(out var layer, out _) != 3) continue;
                string nome = null;
                var chaves = new List<string>();
                var valores = new List<string>();
                var feicoes = new List<Pb>();
                double extensao = 4096;
                while (layer.Mais)
                {
                    int campo = layer.Campo(out var sub, out var v);
                    if (campo == 1) nome = sub.Texto();
                    else if (campo == 2) feicoes.Add(sub);
                    else if (campo == 3) chaves.Add(sub.Texto());
                    else if (campo == 4)
                    {
                        string texto = null;
                        while (sub.Mais) if (sub.Campo(out var s, out _) == 1) texto = s.Texto();
                        valores.Add(texto);
                    }
                    else if (campo == 5) extensao = v;
                }
                if (nome != camada) continue;

                double escala = 1 << z;
                double Lon(double px) => (x + px / extensao) / escala * 360 - 180;
                double Lat(double py) => Math.Atan(Math.Sinh(Math.PI * (1 - 2 * (y + py / extensao) / escala))) * 180 / Math.PI;
                foreach (var origem in feicoes)
                {
                    var fe = origem;
                    var f = new Feicao { S = Lat(extensao), N = Lat(0), W = Lon(0), E = Lon(extensao) };
                    Pb tags = default, geo = default;
                    while (fe.Mais)
                    {
                        int campo = fe.Campo(out var sub, out _);
                        if (campo == 2) tags = sub;
                        else if (campo == 4) geo = sub;
                    }
                    while (tags.Mais)
                    {
                        string chave = chaves[(int)tags.Varint()], valor = valores[(int)tags.Varint()];
                        if (chave == "class") f.Classe = valor;
                        else if (chave == "brunnel") f.Tunel = valor;
                    }
                    int cx = 0, cy = 0;
                    List<(double, double)> parte = null;
                    int Delta(ref Pb g) { uint u = (uint)g.Varint(); return (int)(u >> 1) ^ -(int)(u & 1); }
                    while (geo.Mais)
                    {
                        uint comando = (uint)geo.Varint();
                        int tipo = (int)(comando & 7), quantos = (int)(comando >> 3);
                        if (tipo == 7) { parte?.Add(parte[0]); continue; }
                        for (int i = 0; i < quantos; i++)
                        {
                            cx += Delta(ref geo); cy += Delta(ref geo);
                            if (tipo == 1) f.Partes.Add(parte = new List<(double, double)>());
                            parte.Add((Lat(cy), Lon(cx)));
                        }
                    }
                    lista.Add(f);
                }
            }
            return lista;
        }

        // Pontos a cada "passo" metros ao longo de uma linha, com o vetor unitario (norte, leste) do trecho.
        public static IEnumerable<(double lat, double lon, double dn, double de)> Percorrer(List<(double lat, double lon)> linha, double passo)
        {
            const double M = 6371000 * Math.PI / 180;
            double resto = 0;
            for (int i = 1; i < linha.Count; i++)
            {
                var (a, b) = (linha[i - 1], linha[i]);
                double n = (b.lat - a.lat) * M, e = (b.lon - a.lon) * M * Math.Cos(a.lat * Math.PI / 180), len = Math.Sqrt(n * n + e * e), d = resto;
                for (; d < len; d += passo)
                    yield return (a.lat + (b.lat - a.lat) * d / len, a.lon + (b.lon - a.lon) * d / len, n / len, e / len);
                resto = d - len;
            }
        }
    }
}
