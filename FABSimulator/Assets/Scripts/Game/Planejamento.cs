using System;
using System.Collections.Generic;
using System.Globalization;
using FABSim.Core;

namespace FABSim.Game
{
    // Escolhas do plano de voo livre; o saguao edita e o voo consome.
    public static class Planejamento
    {
        public static string Origem = "SBAN", Destino = "SBGL";
        public static Aerodromo OrigemPonto, DestinoPonto;
        public static double Fracao = 1;
        public static Reabastecer Modo = Reabastecer.Pouso;
        static List<Aerodromo> bases;

        // FAB_PLANO=origem,destino,modo: usado pelos testes automaticos, como FAB_AC.
        static Planejamento()
        {
            var p = Environment.GetEnvironmentVariable("FAB_PLANO")?.Split(',');
            if (p == null || p.Length != 3) return;
            Aerodromo Livre(string t, string nome)
            {
                var c = t.Split(':');
                return c.Length == 2 ? new Aerodromo { Nome = nome, Lat = double.Parse(c[0], CultureInfo.InvariantCulture), Lon = double.Parse(c[1], CultureInfo.InvariantCulture) } : null;
            }
            OrigemPonto = Livre(p[0], "PONTO A"); DestinoPonto = Livre(p[1], "PONTO B");
            if (OrigemPonto == null) Origem = p[0];
            if (DestinoPonto == null) Destino = p[1];
            Enum.TryParse(p[2], out Modo);
        }

        static Aerodromo Achar(string n) => Bases.Find(b => b.Nome == n) ?? Bases[0];
        public static Aerodromo OrigemAd => OrigemPonto ?? Achar(Origem);
        public static Aerodromo DestinoAd => DestinoPonto ?? Achar(Destino);

        public static void Escolher(bool origem, string icao, double lat, double lon)
        {
            var ponto = icao != null ? null : new Aerodromo { Nome = origem ? "PONTO A" : "PONTO B", Lat = lat, Lon = lon };
            if (origem) { OrigemPonto = ponto; if (icao != null) Origem = icao; }
            else { DestinoPonto = ponto; if (icao != null) Destino = icao; }
        }

        public static string Descrever(Aerodromo a) => Bases.Contains(a) ? a.Nome + " · " + BaseDb.Find(a.Nome).nome : $"{a.Nome} · {a.Lat:0.00}°, {a.Lon:0.00}°";

        public static List<Aerodromo> Bases
        {
            get
            {
                if (bases != null) return bases;
                bases = new List<Aerodromo>();
                foreach (var b in BaseDb.All) bases.Add(new Aerodromo { Nome = b.icao, Lat = b.lat, Lon = b.lon });
                bases.Sort((a, b) => string.CompareOrdinal(a.Nome, b.Nome));
                return bases;
            }
        }

        public static bool PodeTanque => GameSession.AircraftId == "f39e";
        public static Desempenho Desempenho => PlanoVoo.Medir(AircraftDb.Get(GameSession.AircraftId).Prepare(), GameSession.ExtraFuel());

        public static Plano Calcular()
        {
            if (Modo == Reabastecer.Tanque && !PodeTanque) Modo = Reabastecer.Pouso;
            return PlanoVoo.Calcular(Desempenho, OrigemAd, DestinoAd, Fracao, Modo, Bases);
        }

        public static void Mover(int campo, int d)
        {
            if (campo == 0 || campo == 1)
            {
                if (campo == 0) OrigemPonto = null; else DestinoPonto = null;
                int i = Bases.FindIndex(b => b.Nome == (campo == 0 ? Origem : Destino));
                string novo = Bases[(i + d + Bases.Count) % Bases.Count].Nome;
                if (campo == 0) Origem = novo; else Destino = novo;
            }
            else if (campo == 2) Fracao = Math.Round(Math.Min(1, Math.Max(0.4, Fracao + d * 0.1)), 1);
            else
            {
                int n = PodeTanque ? 3 : 2;
                Modo = (Reabastecer)(((int)Modo + d + n) % n);
            }
        }

        public static string NomeModo(Reabastecer m) => m == Reabastecer.Pouso ? "Pousos em bases" : m == Reabastecer.Tanque ? "Avião tanque KC-390" : "Sem reabastecer";
    }
}
