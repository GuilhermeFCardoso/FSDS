using System;
using System.Collections.Generic;

namespace FABSim.Core
{
    public enum Reabastecer { Nenhum, Pouso, Tanque }

    public sealed class Aerodromo
    {
        public string Nome;
        public double Lat, Lon;
    }

    public sealed class Desempenho
    {
        public double Velocidade, Altitude, ConsumoKgH, Capacidade, Subida, Reserva;
        public double Alcance(double combustivel) => Math.Max(0, combustivel - Subida - Reserva) / ConsumoKgH * 3600 * Velocidade;
        public double Gasto(double metros) => metros / Velocidade / 3600 * ConsumoKgH;
    }

    public sealed class Perna
    {
        public string De, Para;
        public double Distancia, Tempo, Chegada;
    }

    public sealed class Plano
    {
        public Aerodromo Origem, Destino;
        public double Combustivel;
        public readonly List<Aerodromo> Paradas = new List<Aerodromo>();
        public readonly List<Perna> Pernas = new List<Perna>();
        public Aerodromo Tanque;
        public double Distancia, Tempo, Chegada;
        public bool Viavel;
        public string Aviso = "";
    }

    public static class PlanoVoo
    {
        const double R = 6371008.8, D2R = Math.PI / 180;

        public static double Distancia(Aerodromo a, Aerodromo b)
        {
            double h = Math.Pow(Math.Sin((b.Lat - a.Lat) * D2R / 2), 2) + Math.Cos(a.Lat * D2R) * Math.Cos(b.Lat * D2R) * Math.Pow(Math.Sin((b.Lon - a.Lon) * D2R / 2), 2);
            return 2 * R * Math.Asin(Math.Sqrt(h));
        }

        // Consumo de cruzeiro medido no proprio modelo de voo, em voo nivelado.
        public static Desempenho Medir(AircraftDef ac, double combustivelExtra)
        {
            double v = ac.Id == "a29" ? 130 : ac.Id == "kc390" ? 220 : 240;
            double z = ac.Id == "a29" ? 6000 : ac.Id == "kc390" ? 10000 : 9000;
            var s = FlightModel.SpawnAir(ac, 0, 0, z, 0, 0, v, 0.5);
            FlightModel.Step(s, ac, new Controls { Throttle = s.Throttle, GearDown = false }, 1.0 / 120, 0);
            double cap = ac.FuelMax + combustivelExtra;
            return new Desempenho { Velocidade = v, Altitude = z, ConsumoKgH = s.Flow * 3600, Capacidade = cap, Subida = cap * 0.07, Reserva = cap * 0.1 };
        }

        public static Plano Calcular(Desempenho d, Aerodromo origem, Aerodromo destino, double fracao, Reabastecer modo, IReadOnlyList<Aerodromo> bases)
        {
            var p = new Plano { Origem = origem, Destino = destino, Combustivel = d.Capacidade * fracao };
            double total = Distancia(origem, destino);
            if (total < 1000) { p.Aviso = "Escolha um destino diferente da origem"; return p; }

            if (modo == Reabastecer.Tanque && total > d.Alcance(p.Combustivel))
            {
                // Encontro quando restarem cerca de 35% nos tanques.
                double ate = (p.Combustivel - d.Subida - d.Capacidade * 0.35) / d.ConsumoKgH * 3600 * d.Velocidade;
                double f = Math.Min(0.8, Math.Max(0.15, ate / total));
                p.Tanque = new Aerodromo { Nome = "REVO", Lat = origem.Lat + (destino.Lat - origem.Lat) * f, Lon = origem.Lon + (destino.Lon - origem.Lon) * f };
                double noEncontro = p.Combustivel - d.Subida - d.Gasto(total * f);
                double saida = d.Capacidade * 0.97, chegada = saida - d.Gasto(total * (1 - f));
                p.Pernas.Add(new Perna { De = origem.Nome, Para = "REVO", Distancia = total * f, Tempo = total * f / d.Velocidade, Chegada = noEncontro });
                p.Pernas.Add(new Perna { De = "REVO", Para = destino.Nome, Distancia = total * (1 - f), Tempo = total * (1 - f) / d.Velocidade, Chegada = chegada });
                p.Viavel = noEncontro > 0 && chegada > d.Reserva * 0.5;
                if (!p.Viavel) p.Aviso = noEncontro <= 0 ? "Não há combustível para chegar ao avião tanque" : "Mesmo reabastecido no ar, não alcança o destino: use pousos";
            }
            else
            {
                var atual = origem;
                double tanque = p.Combustivel;
                if (modo == Reabastecer.Pouso)
                {
                    while (Distancia(atual, destino) > d.Alcance(tanque) && p.Paradas.Count < 6)
                    {
                        Aerodromo melhor = null;
                        double falta = Distancia(atual, destino);
                        foreach (var b in bases)
                        {
                            double ida = Distancia(atual, b), resta = Distancia(b, destino);
                            if (ida < 1000 || ida > d.Alcance(tanque) || resta >= falta) continue;
                            falta = resta; melhor = b;
                        }
                        if (melhor == null) break;
                        double trecho = Distancia(atual, melhor);
                        p.Pernas.Add(new Perna { De = atual.Nome, Para = melhor.Nome, Distancia = trecho, Tempo = trecho / d.Velocidade, Chegada = tanque - d.Subida - d.Gasto(trecho) });
                        p.Paradas.Add(melhor);
                        atual = melhor;
                        tanque = d.Capacidade;
                    }
                }
                double fim = Distancia(atual, destino);
                p.Pernas.Add(new Perna { De = atual.Nome, Para = destino.Nome, Distancia = fim, Tempo = fim / d.Velocidade, Chegada = tanque - d.Subida - d.Gasto(fim) });
                p.Viavel = fim <= d.Alcance(tanque);
                if (!p.Viavel) p.Aviso = modo == Reabastecer.Pouso ? "Nenhuma base ao alcance para reabastecer: carregue mais combustível" : "Combustível insuficiente: escolha pouso ou avião tanque";
            }
            foreach (var leg in p.Pernas) { p.Distancia += leg.Distancia; p.Tempo += leg.Tempo; }
            p.Tempo += p.Paradas.Count * 900;
            p.Chegada = p.Pernas[p.Pernas.Count - 1].Chegada;
            return p;
        }
    }
}
