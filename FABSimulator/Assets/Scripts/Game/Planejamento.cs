using System;
using System.Collections.Generic;
using FABSim.Core;

namespace FABSim.Game
{
    // Escolhas do plano de voo livre; o saguao edita e o voo consome.
    public static class Planejamento
    {
        public static string Origem = "SBAN", Destino = "SBGL";
        public static double Fracao = 1;
        public static Reabastecer Modo = Reabastecer.Pouso;
        static List<Aerodromo> bases;

        // FAB_PLANO=origem,destino,modo: usado pelos testes automaticos, como FAB_AC.
        static Planejamento()
        {
            var p = Environment.GetEnvironmentVariable("FAB_PLANO")?.Split(',');
            if (p == null || p.Length != 3) return;
            Origem = p[0]; Destino = p[1]; Enum.TryParse(p[2], out Modo);
        }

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
            Aerodromo Achar(string n) => Bases.Find(b => b.Nome == n) ?? Bases[0];
            return PlanoVoo.Calcular(Desempenho, Achar(Origem), Achar(Destino), Fracao, Modo, Bases);
        }

        public static void Mover(int campo, int d)
        {
            if (campo == 0 || campo == 1)
            {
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
