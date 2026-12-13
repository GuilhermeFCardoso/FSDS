using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace FABSim.Game
{
    public enum Acao
    {
        Cabrar, Picar, RolarEsquerda, RolarDireita, LemeEsquerda, LemeDireita, PotenciaMais, PotenciaMenos,
        Canhao, Atirar, ProximaArma, ArmaAnterior, ProximoAlvo, Flare, MasterArm, Alijar,
        Trem, FlapsMais, FlapsMenos, Aerofreio, FreioRodas, Estacionamento, Reverso, CompensarCabrar, CompensarPicar, Motor, Farol, Sonda,
        Piloto, ProaMenos, ProaMais, AltMenos, AltMais, VelMenos, VelMais, SeguirRota,
        Camera, OlharEsquerda, OlharDireita, OlharCima, OlharBaixo, ZoomMais, ZoomMenos, Pagina, Mapa, Pausa, Reiniciar, Hud, LuzCabine,
    }

    public enum EixoVoo { Arfagem, Rolagem, Leme, Potencia, Aerofreio }

    // Controle de um joystick: "repouso" e "extremo" guardam a leitura crua, o que cobre eixo invertido e qualquer faixa.
    [Serializable]
    public sealed class Ligacao
    {
        public int alvo;
        public string dispositivo = "", controle = "";
        public float repouso, extremo = 1;
        [NonSerialized] public InputControl cache;
    }

    public static class Mapeamento
    {
        [Serializable] sealed class TeclaSalva { public int acao, tecla; }
        [Serializable] sealed class Perfil { public List<TeclaSalva> teclas = new List<TeclaSalva>(); public List<Ligacao> botoes = new List<Ligacao>(), eixos = new List<Ligacao>(); }

        const string Chave = "fab.controles";

        static readonly Dictionary<Acao, (string nome, Key tecla)> acoes = new Dictionary<Acao, (string, Key)>
        {
            [Acao.Cabrar] = ("Manche para trás (subir)", Key.DownArrow), [Acao.Picar] = ("Manche para a frente (descer)", Key.UpArrow),
            [Acao.RolarEsquerda] = ("Rolar para a esquerda", Key.LeftArrow), [Acao.RolarDireita] = ("Rolar para a direita", Key.RightArrow),
            [Acao.LemeEsquerda] = ("Leme esquerdo", Key.A), [Acao.LemeDireita] = ("Leme direito", Key.D),
            [Acao.PotenciaMais] = ("Aumentar potência", Key.W), [Acao.PotenciaMenos] = ("Reduzir potência", Key.S),
            [Acao.Canhao] = ("Canhão (no solo: freio)", Key.Space), [Acao.Atirar] = ("Disparar a arma selecionada", Key.F),
            [Acao.ProximaArma] = ("Próxima arma", Key.Tab), [Acao.ArmaAnterior] = ("Arma anterior", Key.None),
            [Acao.ProximoAlvo] = ("Próximo alvo", Key.T), [Acao.Flare] = ("Flare", Key.L),
            [Acao.MasterArm] = ("Armar / desarmar", Key.K), [Acao.Alijar] = ("Alijar cargas", Key.Delete),
            [Acao.Trem] = ("Trem de pouso", Key.G), [Acao.FlapsMais] = ("Baixar flaps", Key.X), [Acao.FlapsMenos] = ("Recolher flaps", Key.Z),
            [Acao.Aerofreio] = ("Aerofreio (liga e desliga)", Key.B), [Acao.FreioRodas] = ("Freio das rodas", Key.None),
            [Acao.Estacionamento] = ("Freio de estacionamento", Key.P), [Acao.Reverso] = ("Reverso (segurar)", Key.Y),
            [Acao.CompensarCabrar] = ("Compensador: nariz para cima", Key.E), [Acao.CompensarPicar] = ("Compensador: nariz para baixo", Key.Q),
            [Acao.Motor] = ("Cortar / partir motor", Key.I), [Acao.Farol] = ("Farol", Key.H), [Acao.Sonda] = ("Sonda de reabastecimento", Key.J),
            [Acao.Piloto] = ("Piloto automático", Key.U),
            [Acao.ProaMenos] = ("A/P proa −", Key.Digit1), [Acao.ProaMais] = ("A/P proa +", Key.Digit2),
            [Acao.AltMenos] = ("A/P altitude −", Key.Digit3), [Acao.AltMais] = ("A/P altitude +", Key.Digit4),
            [Acao.VelMenos] = ("A/P velocidade −", Key.Digit5), [Acao.VelMais] = ("A/P velocidade +", Key.Digit6),
            [Acao.SeguirRota] = ("A/P seguir a rota", Key.Digit7),
            [Acao.Camera] = ("Trocar câmera", Key.V),
            [Acao.OlharEsquerda] = ("Olhar à esquerda", Key.Numpad4), [Acao.OlharDireita] = ("Olhar à direita", Key.Numpad6),
            [Acao.OlharCima] = ("Olhar para cima", Key.Numpad8), [Acao.OlharBaixo] = ("Olhar para baixo", Key.Numpad2),
            [Acao.ZoomMais] = ("Aproximar", Key.PageUp), [Acao.ZoomMenos] = ("Afastar", Key.PageDown),
            [Acao.Pagina] = ("Próxima página das telas", Key.M), [Acao.Mapa] = ("Mapa", Key.N),
            [Acao.Hud] = ("Mostrar ou ocultar o HUD", Key.O), [Acao.LuzCabine] = ("Luz da cabine", Key.C),
            [Acao.Pausa] = ("Pausa", Key.Escape), [Acao.Reiniciar] = ("Reiniciar missão", Key.R),
        };

        static readonly string[] nomesEixos = { "Manche: arfagem", "Manche: rolagem", "Leme (torção ou pedais)", "Manete de potência", "Aerofreio (eixo)" };
        static readonly string[] instrucoes = { "Puxe o manche todo para TRÁS", "Leve o manche todo para a DIREITA", "Aplique todo o leme para a DIREITA", "Deixe a manete no mínimo e leve ao MÁXIMO", "Acione o eixo do aerofreio até o fim" };

        static Perfil perfil;

        static Perfil P
        {
            get
            {
                if (perfil != null) return perfil;
                var json = PlayerPrefs.GetString(Chave, "");
                perfil = json.Length > 0 ? JsonUtility.FromJson<Perfil>(json) : Padrao();
                return perfil;
            }
        }

        // Um joystick comum ja voa sem configurar nada: manche e gatilho tem nomes padronizados.
        static Perfil Padrao()
        {
            var p = new Perfil();
            p.eixos.Add(new Ligacao { alvo = (int)EixoVoo.Arfagem, controle = "stick/y", extremo = -1 });
            p.eixos.Add(new Ligacao { alvo = (int)EixoVoo.Rolagem, controle = "stick/x", extremo = 1 });
            p.botoes.Add(new Ligacao { alvo = (int)Acao.Atirar, controle = "trigger" });
            return p;
        }

        static void Salvar()
        {
            PlayerPrefs.SetString(Chave, JsonUtility.ToJson(P));
            PlayerPrefs.Save();
        }

        public static string Nome(Acao a) => acoes[a].nome;
        public static string Nome(EixoVoo e) => nomesEixos[(int)e];
        public static string Instrucao(EixoVoo e) => instrucoes[(int)e];

        public static Key Tecla(Acao a)
        {
            var salva = P.teclas.Find(t => t.acao == (int)a);
            return salva != null ? (Key)salva.tecla : acoes[a].tecla;
        }

        public static string NomeTecla(Acao a)
        {
            var k = Tecla(a);
            if (k == Key.None) return "—";
            var teclado = Keyboard.current;
            return teclado != null ? teclado[k].displayName : k.ToString();
        }

        // Uma tecla serve a um comando so: quem a tinha fica sem tecla e e devolvido para o aviso.
        public static Acao? DefinirTecla(Acao a, Key k)
        {
            Acao? antiga = null;
            if (k != Key.None)
                foreach (var outra in acoes.Keys)
                    if (outra != a && Tecla(outra) == k) { Gravar(outra, Key.None); antiga = outra; }
            Gravar(a, k);
            Salvar();
            return antiga;
        }

        static void Gravar(Acao a, Key k)
        {
            P.teclas.RemoveAll(t => t.acao == (int)a);
            P.teclas.Add(new TeclaSalva { acao = (int)a, tecla = (int)k });
        }

        public static bool Segurada(Acao a)
        {
            var kb = Keyboard.current; var k = Tecla(a);
            return (kb != null && k != Key.None && kb[k].isPressed) || (Botao(a) is ButtonControl b && b.isPressed);
        }

        public static bool Apertada(Acao a)
        {
            var kb = Keyboard.current; var k = Tecla(a);
            return (kb != null && k != Key.None && kb[k].wasPressedThisFrame) || (Botao(a) is ButtonControl b && b.wasPressedThisFrame);
        }

        static ButtonControl Botao(Acao a)
        {
            foreach (var l in P.botoes) if (l.alvo == (int)a) return Resolver(l) as ButtonControl;
            return null;
        }

        // Manche e leme vao de -1 a 1; manete e aerofreio de 0 a 1.
        public static bool Eixo(EixoVoo e, out float valor)
        {
            valor = 0;
            foreach (var l in P.eixos)
            {
                if (l.alvo != (int)e || !(Resolver(l) is AxisControl eixo) || Mathf.Approximately(l.extremo, l.repouso)) continue;
                float n = (eixo.ReadValue() - l.repouso) / (l.extremo - l.repouso);
                valor = Mathf.Clamp(n, e == EixoVoo.Potencia || e == EixoVoo.Aerofreio ? 0 : -1, 1);
                return true;
            }
            return false;
        }

        public static IEnumerable<InputDevice> Joysticks() =>
            InputSystem.devices.Where(d => d is Joystick || (d.description.interfaceName == "HID" && !(d is Gamepad || d is Keyboard || d is Pointer)));

        public static string NomeDispositivo(InputDevice d) => string.IsNullOrEmpty(d.description.product) ? d.displayName : d.description.product;

        static InputControl Resolver(Ligacao l)
        {
            if (l.cache != null && l.cache.device.added) return l.cache;
            var d = l.dispositivo.Length == 0 ? Joystick.current : Joysticks().FirstOrDefault(x => NomeDispositivo(x) == l.dispositivo);
            return l.cache = d?.TryGetChildControl(l.controle);
        }

        public static string NomeLigacao(Acao a) => Descrever(P.botoes.Find(l => l.alvo == (int)a));
        public static string NomeLigacao(EixoVoo e) => Descrever(P.eixos.Find(l => l.alvo == (int)e));

        static string Descrever(Ligacao l)
        {
            if (l == null) return "—";
            return l.dispositivo.Length == 0 ? l.controle : $"{l.controle}  ·  {l.dispositivo}";
        }

        static Ligacao Nova(int alvo, InputControl c, float repouso, float extremo) => new Ligacao
        {
            alvo = alvo, dispositivo = NomeDispositivo(c.device), controle = c.path.Substring(c.device.path.Length + 1), repouso = repouso, extremo = extremo,
        };

        static bool Mesmo(Ligacao a, Ligacao b) => a.controle == b.controle && (a.dispositivo.Length == 0 || a.dispositivo == b.dispositivo);

        public static void Definir(Acao a, ButtonControl c)
        {
            var nova = Nova((int)a, c, 0, 1);
            P.botoes.RemoveAll(l => l.alvo == (int)a || Mesmo(l, nova));
            P.botoes.Add(nova);
            Salvar();
        }

        public static void Definir(EixoVoo e, AxisControl c, float repouso, float extremo)
        {
            var nova = Nova((int)e, c, repouso, extremo);
            P.eixos.RemoveAll(l => l.alvo == (int)e || Mesmo(l, nova));
            P.eixos.Add(nova);
            Salvar();
        }

        public static void Limpar(Acao a) { P.botoes.RemoveAll(l => l.alvo == (int)a); Salvar(); }
        public static void Limpar(EixoVoo e) { P.eixos.RemoveAll(l => l.alvo == (int)e); Salvar(); }

        public static void RestaurarTeclado() { P.teclas.Clear(); Salvar(); }

        public static void RestaurarJoystick()
        {
            var padrao = Padrao();
            P.botoes = padrao.botoes; P.eixos = padrao.eixos;
            Salvar();
        }
    }
}
