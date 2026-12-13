using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CesiumForUnity;
using Unity.Mathematics;
using UnityEngine;

namespace FABSim.Game
{
    public sealed class BuiltRunway
    {
        public RunwayData Data;
        public double Lat0, Lon0, Hdg, Length, Width, Parada, MidH;
        public double[] Profile;
        public Transform Raiz;

        // Referencial da malha: x a direita do eixo, z ao longo da pista, origem no meio.
        public Vector3 Ponto(double along, double cross, double acima = 0)
        {
            double dz = along - Length / 2;
            return new Vector3((float)cross, (float)(HeightAt(along) - MidH - dz * dz / (2 * RunwayBuilder.RE) + acima), (float)dz);
        }

        public void ToLocal(double latRad, double lonRad, out double along, out double cross)
        {
            double n = (latRad - Lat0) * RunwayBuilder.RE, e = (lonRad - Lon0) * RunwayBuilder.RE * Math.Cos(Lat0);
            along = n * Math.Cos(Hdg) + e * Math.Sin(Hdg);
            cross = -n * Math.Sin(Hdg) + e * Math.Cos(Hdg);
        }

        public bool TryHeight(double latRad, double lonRad, out double h)
        {
            ToLocal(latRad, lonRad, out double a, out double c);
            h = 0;
            if (a < -Parada || a > Length + Parada || Math.Abs(c) > Width / 2 + RunwayBuilder.Shoulder) return false;
            h = HeightAt(a);
            return true;
        }

        public double HeightAt(double along)
        {
            double t = Math.Max(0, Math.Min(1, along / Length)) * (Profile.Length - 1);
            int i = Math.Min((int)t, Profile.Length - 2);
            return Profile[i] + (Profile[i + 1] - Profile[i]) * (t - i);
        }
    }

    public static class RunwayBuilder
    {
        public const double RE = 6371000, Shoulder = 12, Overrun = 60;
        const int Stations = 61;
        const double D2R = Math.PI / 180, R2D = 180 / Math.PI;

        static readonly Dictionary<char, string> Digits = new Dictionary<char, string>
        {
            ['0'] = "abcdef", ['1'] = "bc", ['2'] = "abged", ['3'] = "abgcd", ['4'] = "fgbc", ['5'] = "afgcd", ['6'] = "afgedc", ['7'] = "abc", ['8'] = "abcdefg", ['9'] = "abcdfg",
            ['L'] = "fed", ['C'] = "afed", ['R'] = "abfeg",
        };

        public static async Task<BuiltRunway> Build(Cesium3DTileset terrain, CesiumGeoreference geo, RunwayData rw, double fallback)
        {
            double latA = rw.cabeceira_a.lat * D2R, lonA = rw.cabeceira_a.lon * D2R, latB = rw.cabeceira_b.lat * D2R, lonB = rw.cabeceira_b.lon * D2R;
            double n = (latB - latA) * RE, e = (lonB - lonA) * RE * Math.Cos(latA);
            double L = Math.Sqrt(n * n + e * e), hdg = Math.Atan2(e, n), W = rw.largura_m > 5 ? rw.largura_m : 45;
            var r = new BuiltRunway { Data = rw, Lat0 = latA, Lon0 = lonA, Hdg = hdg, Length = L, Width = W, Parada = Math.Max(Overrun, rw.parada_m) };

            double cl = Math.Cos(latA);
            var points = new double3[Stations * 3];
            for (int i = 0; i < Stations; i++)
            {
                double a = L * i / (Stations - 1);
                for (int k = 0; k < 3; k++)
                {
                    double c = (k - 1) * (W / 2 + Shoulder);
                    double dn = a * Math.Cos(hdg) - c * Math.Sin(hdg), de = a * Math.Sin(hdg) + c * Math.Cos(hdg);
                    points[i * 3 + k] = new double3((lonA + de / (RE * cl)) * R2D, (latA + dn / RE) * R2D, 0);
                }
            }
            var raw = new double[Stations];
            for (int i = 0; i < Stations; i++) raw[i] = double.NegativeInfinity;
            try
            {
                var res = await terrain.SampleHeightMostDetailed(points);
                for (int i = 0; i < points.Length; i++) if (res.sampleSuccess[i]) raw[i / 3] = Math.Max(raw[i / 3], res.longitudeLatitudeHeightPositions[i].z);
            }
            catch (Exception ex) { Debug.LogWarning("[Pista] Amostragem falhou: " + ex.Message); }
            for (int i = 0; i < Stations; i++) if (double.IsInfinity(raw[i])) raw[i] = fallback;

            const int span = 4;
            var env = new double[Stations];
            for (int i = 0; i < Stations; i++)
            {
                double m = double.NegativeInfinity;
                for (int j = Math.Max(0, i - span); j <= Math.Min(Stations - 1, i + span); j++) m = Math.Max(m, raw[j]);
                env[i] = m;
            }
            r.Profile = new double[Stations];
            for (int i = 0; i < Stations; i++)
            {
                double s = 0; int c = 0;
                for (int j = Math.Max(0, i - span); j <= Math.Min(Stations - 1, i + span); j++) { s += env[j]; c++; }
                r.Profile[i] = s / c + 0.4;
            }

            var go = new GameObject("Pista " + rw.ident);
            go.transform.SetParent(geo.transform, false);
            double midLat = latA + L / 2 * Math.Cos(hdg) / RE, midLon = lonA + L / 2 * Math.Sin(hdg) / (RE * cl), midH = r.HeightAt(L / 2);
            var anchor = go.AddComponent<CesiumGlobeAnchor>();
            anchor.adjustOrientationForGlobeWhenMoving = false;
            anchor.longitudeLatitudeHeight = new double3(midLon * R2D, midLat * R2D, midH);
            anchor.rotationEastUpNorth = Quaternion.Euler(0, (float)(hdg * R2D), 0);
            anchor.detectTransformChanges = false;
            r.MidH = midH; r.Raiz = go.transform;
            go.AddComponent<MeshFilter>().sharedMesh = BuildMesh(r);
            var mr = go.AddComponent<MeshRenderer>();
            var mat = new Material(Shader.Find("HDRP/Lit"));
            // Os pixels sao calculados fora da thread principal para a pista nao engasgar o voo.
            var pixels = await Task.Run(() => Pixels(rw, L, W, r.Parada));
            mat.SetTexture("_BaseColorMap", BuildTexture(pixels));
            mat.SetFloat("_Smoothness", 0.15f);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        static Mesh BuildMesh(BuiltRunway r)
        {
            double L = r.Length, P = r.Parada, halfW = r.Width / 2 + Shoulder;
            int extra = 2, rows = Stations + extra * 2;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int i = 0; i < rows; i++)
            {
                double a = i < extra ? -P * (extra - i) / extra : i >= Stations + extra ? L + P * (i - Stations - extra + 1) / extra : L * (i - extra) / (Stations - 1);
                float v = (float)((a + P) / (L + 2 * P));
                Vector3 e = r.Ponto(a, -halfW), d = r.Ponto(a, halfW), fundo = Vector3.down * 25f;
                verts.Add(e + fundo); uvs.Add(new Vector2(0, v));
                verts.Add(e); uvs.Add(new Vector2(0, v));
                verts.Add(d); uvs.Add(new Vector2(1, v));
                verts.Add(d + fundo); uvs.Add(new Vector2(1, v));
                if (i == 0) continue;
                int p = (i - 1) * 4, q = i * 4;
                for (int k = 0; k < 3; k++)
                {
                    tris.Add(p + k); tris.Add(q + k); tris.Add(q + k + 1);
                    tris.Add(p + k); tris.Add(q + k + 1); tris.Add(p + k + 1);
                }
            }
            var mesh = new Mesh { name = "PistaMalha", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        const int TW = 256, TH = 4096;

        static Texture2D BuildTexture(Color32[] px)
        {
            var tex = new Texture2D(TW, TH, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, anisoLevel = 16, filterMode = FilterMode.Trilinear };
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        static Color32[] Pixels(RunwayData rw, double L, double W, double P)
        {
            var px = new Color32[TW * TH];
            var rnd = new System.Random(rw.ident.GetHashCode());
            bool concreto = rw.piso == "CONC";
            double meia = W / 2 + Shoulder, comprimento = L + 2 * P;
            double[] thr = { rw.thr_a_m, rw.thr_b_m };
            for (int y = 0; y < TH; y++)
            {
                double a = (y + 0.5) / TH * comprimento - P;
                for (int x = 0; x < TW; x++)
                {
                    double c = (x + 0.5) / TW * 2 * meia - meia, ac = Math.Abs(c), tom;
                    bool parada = a < 0 || a > L;
                    if (ac > W / 2) tom = 66;
                    else if (parada) tom = 56;
                    else tom = concreto ? 128 : 48;
                    tom += rnd.Next(-5, 6);
                    if (concreto && !parada && ac <= W / 2 && (a % 6 < comprimento / TH || (c + W) % 7.5 < 0.3)) tom -= 25;
                    for (int end = 0; end < 2 && !parada; end++)
                    {
                        double toque = (end == 0 ? a : L - a) - thr[end];
                        if (toque > 150 && toque < 750 && ac > 1.5 && ac < 8)
                            tom *= 1 - 0.45 * Math.Sin((toque - 150) / 600 * Math.PI) * (1 - Math.Abs(ac - 4.5) / 4) * (0.6 + 0.4 * rnd.NextDouble());
                    }
                    var cor = new Color32((byte)tom, (byte)tom, (byte)(tom + 2), 255);
                    if (parada && ac <= W / 2)
                    {
                        double fora = a < 0 ? -a : a - L;
                        if (((fora - ac) % 30 + 30) % 30 < 4) cor = new Color32(196, 160, 40, 255);
                    }
                    px[y * TW + x] = cor;
                }
            }

            var marcas = new List<(double c0, double c1, double a0, double a1)>();
            double escala = Math.Max(0.55, W / 45);
            for (int end = 0; end < 2; end++)
            {
                void Marca(double c0, double c1, double d0, double d1)
                {
                    if (end == 0) marcas.Add((c0, c1, thr[0] + d0, thr[0] + d1));
                    else marcas.Add((-c1, -c0, L - thr[1] - d1, L - thr[1] - d0));
                }
                int listras = W >= 60 ? 16 : W >= 45 ? 12 : W >= 30 ? 8 : W >= 23 ? 6 : 4;
                double passo = (W / 2 - 6.6) / (listras / 2 - 1);
                for (int i = 0; i < listras / 2; i++)
                {
                    double c = 1.8 + i * passo;
                    Marca(c, c + 1.8, 6, 36);
                    Marca(-c - 1.8, -c, 6, 36);
                }

                void Caractere(char ch, double c, double d)
                {
                    if (!Digits.TryGetValue(ch, out string segs)) return;
                    double dw = 3.5 * escala, dh = 9, dt = 1.0 * escala, th = 1.2;
                    foreach (char s in segs)
                    {
                        var q = s == 'a' ? (0, dh - th, dw, dh) : s == 'b' ? (dw - dt, dh / 2, dw, dh) : s == 'c' ? (dw - dt, 0, dw, dh / 2)
                            : s == 'd' ? (0, 0, dw, th) : s == 'e' ? (0, 0, dt, dh / 2) : s == 'f' ? (0, dh / 2, dt, dh) : (0, dh / 2 - th / 2, dw, dh / 2 + th / 2);
                        Marca(c + q.Item1, c + q.Item3, d + q.Item2, d + q.Item4);
                    }
                    if (ch == 'R')
                        for (int k = 0; k < 4; k++) Marca(c + dw * (0.25 + 0.19 * k), c + dw * (0.25 + 0.19 * k) + dt, d + dh / 2 - (k + 1) * dh / 8, d + dh / 2 - k * dh / 8);
                }
                string id = (end == 0 ? rw.cabeceira_a.ident : rw.cabeceira_b.ident) ?? "";
                string numero = new string(Array.FindAll(id.ToCharArray(), char.IsDigit)).PadLeft(2, '0');
                bool letra = id.Length > 0 && char.IsLetter(id[id.Length - 1]);
                if (letra) Caractere(id[id.Length - 1], -1.75 * escala, 48);
                for (int k = 0; k < 2; k++) Caractere(numero[k], (k == 0 ? -4.25 : 0.75) * escala, letra ? 66 : 48);

                double util = L - thr[0] - thr[1];
                double alvo = util >= 2400 ? 400 : util >= 1200 ? 300 : util >= 800 ? 250 : 150, bloco = util >= 2400 ? 45 : 30;
                double dentro = 9 * escala, largo = 6 * escala;
                Marca(dentro, dentro + largo, alvo, alvo + bloco);
                Marca(-dentro - largo, -dentro, alvo, alvo + bloco);
                if (util >= 1500)
                    foreach (var (dist, n) in new[] { (150, 3), (300, 3), (450, 2), (600, 2), (750, 1), (900, 1) })
                    {
                        if (Math.Abs(dist - alvo) < 80 || dist > util / 2 - 100) continue;
                        for (int k = 0; k < n; k++)
                        {
                            double c = dentro + k * 3.3 * escala;
                            Marca(c, c + 1.8 * escala, dist, dist + 22.5);
                            Marca(-c - 1.8 * escala, -c, dist, dist + 22.5);
                        }
                    }

                if (thr[end] > 0)
                {
                    Marca(-W / 2, W / 2, -1.8, 0);
                    for (double fim = -8; fim - 26 > -thr[end]; fim -= 40)
                    {
                        Marca(-0.45, 0.45, fim - 26, fim - 10);
                        for (int k = 0; k < 5; k++) Marca(-(2.5 - k * 0.5), 2.5 - k * 0.5, fim - 10 + k * 2, fim - 8 + k * 2);
                    }
                }
            }
            for (double a = thr[0] + 85; a + 30 < L - thr[1] - 85; a += 50) marcas.Add((-0.45, 0.45, a, a + 30));
            marcas.Add((-W / 2 + 0.6, -W / 2 + 1.5, 0, L));
            marcas.Add((W / 2 - 1.5, W / 2 - 0.6, 0, L));

            void Pintar(double borda, Color32 cor)
            {
                foreach (var m in marcas)
                {
                    int x0 = Mathf.Clamp((int)((m.c0 - borda + meia) / (2 * meia) * TW), 0, TW - 1), x1 = Mathf.Clamp(Math.Max((int)((m.c1 + borda + meia) / (2 * meia) * TW), x0 + 1), 0, TW);
                    int y0 = Mathf.Clamp((int)((m.a0 - borda + P) / comprimento * TH), 0, TH - 1), y1 = Mathf.Clamp(Math.Max((int)((m.a1 + borda + P) / comprimento * TH), y0 + 1), 0, TH);
                    for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) px[y * TW + x] = cor;
                }
            }
            // No concreto a tinta branca leva contorno preto para aparecer.
            if (concreto) Pintar(0.45, new Color32(28, 28, 30, 255));
            Pintar(0, new Color32(232, 232, 228, 255));
            return px;
        }
    }
}
