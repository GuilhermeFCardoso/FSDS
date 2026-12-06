using System;

namespace FABSim.Core
{
    // Camadas de motor sintetizadas. Cada uma e um laco sem emenda: os tons fecham um numero inteiro de ciclos.
    public static class SomMotor
    {
        public const int Taxa = 44100;
        const double Duracao = 4;
        static readonly int Amostras = (int)(Taxa * Duracao);

        public enum Tipo { Caca, Transporte, Helice }
        public enum Camada { Ronco, Turbina, Helice, PosCombustao }

        public static Tipo De(string aeronave) => aeronave == "a29" ? Tipo.Helice : aeronave == "kc390" ? Tipo.Transporte : Tipo.Caca;

        public static bool Existe(Tipo t, Camada c) => c == Camada.Helice ? t == Tipo.Helice : c != Camada.PosCombustao || t == Tipo.Caca;

        // O modelo do turboelice zera a rotacao em marcha lenta, mas a helice ligada continua girando.
        public static double Rotacao(Tipo t, double n, double ligado) => t == Tipo.Helice ? n + 0.22 * ligado * (1 - n) : n;

        // n e a rotacao do motor (0 a 1) e ab a pos-combustao.
        public static void Ajuste(Tipo t, Camada c, double n, double ab, out double volume, out double tom)
        {
            double vivo = Math.Min(1, Math.Max(0, n * 6));
            if (c == Camada.Ronco) { volume = vivo * (0.12 + (t == Tipo.Helice ? 0.3 : 0.6) * n * n); tom = 0.72 + 0.45 * n; }
            else if (c == Camada.Turbina) { volume = vivo * (t == Tipo.Helice ? 0.18 + 0.2 * n : 0.32 + 0.28 * n); tom = 0.42 + 0.78 * n; }
            else if (c == Camada.Helice) { volume = vivo * (0.28 + 0.62 * n); tom = 0.42 + 0.62 * n; }
            else { volume = 0.9 * ab; tom = 0.9 + 0.15 * ab; }
            volume *= 0.85;
        }

        public static float[] Gerar(Tipo t, Camada c)
        {
            var d = new double[Amostras];
            var r = new Random(17 + (int)t * 10 + (int)c);
            if (c == Camada.Ronco)
            {
                if (t == Tipo.Caca) { Ruido(d, r, 55, 650, 0.2); Ruido(d, r, 800, 3200, 0.05); }
                else if (t == Tipo.Transporte) { Ruido(d, r, 35, 380, 0.2); Ruido(d, r, 300, 1700, 0.065); }
                else Ruido(d, r, 70, 750, 0.14);
                Turbulencia(d, 1);
            }
            else if (c == Camada.Turbina)
            {
                if (t == Tipo.Caca)
                {
                    Tom(d, 927, 0.022, 0.5); Tom(d, 1850, 0.055, 0.7); Tom(d, 3715, 0.032, 0.9); Tom(d, 5561, 0.012, 1.1);
                    Ruido(d, r, 1700, 2100, 0.05); Ruido(d, r, 3500, 3950, 0.028);
                }
                else if (t == Tipo.Transporte)
                {
                    // Pas do fan de alto desvio: serra grave de muitos harmonicos.
                    for (int k = 1; k <= 14; k++) Tom(d, 117.5 * k, 0.055 / Math.Pow(k, 0.65), 0.25, r.NextDouble() * 6.28);
                    Tom(d, 1421, 0.035, 0.6); Tom(d, 2843, 0.016, 0.8);
                    Ruido(d, r, 1250, 1600, 0.05);
                }
                else { Tom(d, 2611, 0.03, 0.6); Tom(d, 4176, 0.016, 0.8); Ruido(d, r, 2350, 2850, 0.03); }
                Turbulencia(d, 0.35);
            }
            else if (c == Camada.Helice)
            {
                const double Pas = 141.5, Eixo = Pas / 5;
                for (int k = 1; k <= 12; k++) Tom(d, Pas * k, 0.21 / Math.Pow(k, 1.1), 0.12, r.NextDouble() * 6.28);
                Tom(d, Eixo, 0.035, 0); Tom(d, Eixo * 2, 0.025, 0, 1.3);
                var sopro = new double[Amostras];
                Ruido(sopro, r, 150, 1300, 0.2);
                for (int i = 0; i < Amostras; i++) d[i] += sopro[i] * Math.Pow(0.5 + 0.5 * Math.Cos(2 * Math.PI * Math.Round(Pas * Duracao) / Amostras * i), 3) * 1.4;
                Turbulencia(d, 0.3);
            }
            else
            {
                Ruido(d, r, 22, 170, 0.27); Ruido(d, r, 200, 900, 0.07);
                for (int e = 0; e < 150; e++)
                {
                    int ini = r.Next(Amostras), tam = 90 + r.Next(260);
                    double forca = 0.1 + 0.35 * r.NextDouble();
                    for (int i = 0; i < tam; i++) d[(ini + i) % Amostras] += (r.NextDouble() * 2 - 1) * forca * Math.Exp(-5.0 * i / tam);
                }
                Turbulencia(d, 1.2);
            }
            var s = new float[Amostras];
            for (int i = 0; i < Amostras; i++) s[i] = (float)Math.Tanh(d[i]);
            return s;
        }

        public static float[] Vento()
        {
            var d = new double[Amostras];
            Ruido(d, new Random(5), 110, 900, 0.17);
            Turbulencia(d, 0.7);
            return Array.ConvertAll(d, v => (float)Math.Tanh(v));
        }

        static void Tom(double[] d, double hz, double amp, double vibrato, double fase = 0)
        {
            double w = 2 * Math.PI * Math.Round(hz * Duracao) / Amostras, wv = 2 * Math.PI * 23 / Amostras;
            for (int i = 0; i < d.Length; i++) d[i] += amp * Math.Sin(w * i + fase + vibrato * Math.Sin(wv * i + hz));
        }

        static void Turbulencia(double[] d, double forca)
        {
            double w = 2 * Math.PI / Amostras;
            for (int i = 0; i < d.Length; i++)
                d[i] *= 1 + forca * (0.1 * Math.Sin(w * 3 * i) + 0.07 * Math.Sin(w * 11 * i + 2) + 0.05 * Math.Sin(w * 31 * i + 4));
        }

        // Ruido em faixa, com o fim cruzado no comeco para o laco nao estalar; soma em d com o valor eficaz pedido.
        static void Ruido(double[] d, Random r, double grave, double agudo, double eficaz)
        {
            int n = Amostras, x = Taxa / 2;
            var b = new double[n + x];
            double ka = 1 - Math.Exp(-2 * Math.PI * agudo / Taxa), kg = 1 - Math.Exp(-2 * Math.PI * grave / Taxa);
            double a1 = 0, a2 = 0, g1 = 0, g2 = 0;
            for (int i = -Taxa; i < b.Length; i++)
            {
                a1 += (r.NextDouble() * 2 - 1 - a1) * ka;
                a2 += (a1 - a2) * ka;
                g1 += (a2 - g1) * kg;
                double alto = a2 - g1;
                g2 += (alto - g2) * kg;
                if (i >= 0) b[i] = alto - g2;
            }
            var laco = new double[n];
            double soma = 0;
            for (int i = 0; i < n; i++)
            {
                double k = i < x ? i / (double)x * Math.PI / 2 : Math.PI / 2;
                laco[i] = b[i] * Math.Sin(k) + (i < x ? b[n + i] * Math.Cos(k) : 0);
                soma += laco[i] * laco[i];
            }
            double ganho = eficaz / Math.Sqrt(soma / n);
            for (int i = 0; i < n; i++) d[i] += laco[i] * ganho;
        }
    }
}
