using System;
using FABSim.Core;

namespace FABSim.Game
{
    public struct Aproximacao
    {
        public string Icao, Pista;
        // Desvios em graus: Lateral positivo a direita do eixo, Rampa positivo acima dos 3 graus.
        public double Distancia, Lateral, Rampa;
    }

    public static class Ils
    {
        const double D2R = Math.PI / 180, Rampa = 3, Toque = 300, Alcance = 25000;

        public static bool Buscar(FlightState s, out Aproximacao melhor)
        {
            melhor = default;
            if (s.Contact) return false;
            FlightModel.Euler(s.Q, out _, out _, out double psi);
            double lat = s.Lat / D2R, lon = s.Lon / D2R, menor = 25;
            foreach (var b in BaseDb.All)
            {
                if (Math.Abs(b.lat - lat) > 0.4 || s.Z - b.elevacao_m > 2000) continue;
                foreach (var p in b.pistas)
                    for (int ponta = 0; ponta < 2; ponta++)
                    {
                        var cab = ponta == 0 ? p.cabeceira_a : p.cabeceira_b;
                        if (cab == null) continue;
                        double rumo = (p.rumo_verdadeiro + ponta * 180) * D2R;
                        if (Math.Abs(Math.IEEERemainder(psi - rumo, 2 * Math.PI)) > 60 * D2R) continue;
                        double n = (lat - cab.lat) * D2R * FlightModel.RE, e = (lon - cab.lon) * D2R * FlightModel.RE * Math.Cos(s.Lat);
                        double antes = (ponta == 0 ? p.thr_a_m : p.thr_b_m) - (n * Math.Cos(rumo) + e * Math.Sin(rumo)), lado = e * Math.Cos(rumo) - n * Math.Sin(rumo);
                        if (antes < -Toque || antes > Alcance) continue;
                        double lateral = Math.Atan2(lado, antes + p.comprimento_m) / D2R;
                        if (Math.Abs(lateral) >= menor) continue;
                        menor = Math.Abs(lateral);
                        melhor = new Aproximacao
                        {
                            Icao = b.icao, Pista = cab.ident.Split('/')[0], Distancia = Math.Max(antes, 0), Lateral = lateral,
                            Rampa = Math.Atan2(s.Z - b.elevacao_m, Math.Max(antes + Toque, 50)) / D2R - Rampa,
                        };
                    }
            }
            return melhor.Icao != null;
        }
    }
}
