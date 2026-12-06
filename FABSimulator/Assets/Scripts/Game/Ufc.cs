using UnityEngine;

namespace FABSim.Game
{
    // Teclado do painel central do Gripen: define proa, altitude e velocidade do piloto automático e aciona comandos.
    public sealed class Ufc
    {
        public enum Campo { Nenhum, Proa, Alt, Vel }

        public const int Enter = 10, Clear = 14;
        public Campo Editando { get; private set; }
        public string Digitos { get; private set; } = "";
        public string Mensagem => Time.unscaledTime < mensagemAte ? mensagem : "";

        static readonly string[] Rotulos = { "MEN", "COMI 1", "T 2", "LP 3", "DAT", "SHIFT", "COM2 4", "W 5", "OF 6", "IFF 0", "ENT", "CP 7", "L 8", "D 9", "CLR" };
        static readonly string[] Numeros = { null, "1", "2", "3", null, null, "4", "5", "6", "0", null, "7", "8", "9", null };
        static readonly string[] Funcoes = { "Piloto automático", "A/P proa", "A/P seguir rota", "Farol", "Aerofreio", "Flaps", "A/P altitude", "Armar / desarmar", "Sonda", "Próxima tela", "Confirmar", "A/P velocidade", "Trem de pouso", "Freio de estacionamento", "Limpar" };
        static readonly FabInput.Cmd?[] Comandos =
        {
            FabInput.Cmd.Piloto, null, FabInput.Cmd.PilotoNav, FabInput.Cmd.Farol, FabInput.Cmd.Aerofreio, null, null, FabInput.Cmd.Armamento,
            FabInput.Cmd.Sonda, FabInput.Cmd.Tela, null, null, FabInput.Cmd.Trem, FabInput.Cmd.Estacionamento, null,
        };

        readonly FlightController F;
        string mensagem = "";
        float mensagemAte;

        public Ufc(FlightController f) { F = f; }

        public static string Rotulo(int i) => Rotulos[i];

        public string Funcao(int i) => Editando != Campo.Nenhum && Numeros[i] != null ? $"dígito {Numeros[i]}" : Funcoes[i];

        void Avisar(string texto) { mensagem = texto; mensagemAte = Time.unscaledTime + 3; }

        void Editar(Campo c)
        {
            Editando = c; Digitos = "";
            Avisar("");
        }

        public void Tecla(int i)
        {
            if (Editando != Campo.Nenhum && Numeros[i] != null)
            {
                if (Digitos.Length < (Editando == Campo.Alt ? 5 : 3)) Digitos += Numeros[i];
                return;
            }
            switch (i)
            {
                case Enter: Confirmar(); return;
                case Clear:
                    if (Digitos.Length > 0) Digitos = Digitos.Substring(0, Digitos.Length - 1);
                    else Editando = Campo.Nenhum;
                    Avisar("");
                    return;
                case 5: F.Ctl.FlapIdx = (F.Ctl.FlapIdx + 1) % F.Ac.FlapNotches.Length; return;
                case 1: Editar(Campo.Proa); return;
                case 6: Editar(Campo.Alt); return;
                case 11: Editar(Campo.Vel); return;
            }
            if (Comandos[i].HasValue) F.Input.Pedir(Comandos[i].Value);
        }

        void Confirmar()
        {
            if (Editando == Campo.Nenhum) return;
            if (Digitos.Length == 0) { Avisar("DIGITE"); return; }
            int v = int.Parse(Digitos);
            if (Editando == Campo.Proa && v > 360) { Avisar("0-360"); return; }
            bool ok = Editando == Campo.Proa ? F.DefinirPiloto(v, -1, -1) : Editando == Campo.Alt ? F.DefinirPiloto(-1, v, -1) : F.DefinirPiloto(-1, -1, v);
            if (!ok) { Avisar("A/P OFF"); return; }
            Editando = Campo.Nenhum; Digitos = "";
            Avisar("OK");
        }
    }
}
