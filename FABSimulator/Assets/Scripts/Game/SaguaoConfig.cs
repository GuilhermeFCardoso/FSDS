using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UIElements;

namespace FABSim.Game
{
    // Tela "Configuracoes": teclado e joysticks.
    public sealed partial class Saguao
    {
        public const int Configuracoes = -3;

        bool abaJoystick;
        float rolagem;
        string mensagem = "";
        readonly List<(Action confirmar, Action limpar)> comandos = new List<(Action, Action)>();
        Func<bool> captura;
        int quadroCaptura;
        float prazoCaptura;
        Label avisoConfig;

        public bool Capturando => captura != null;

        void MontarConfiguracoes()
        {
            comandos.Clear();
            var painel = Bloco(entrada, 76, 36, 988);
            painel.style.bottom = 24; painel.style.backgroundColor = new Color(0.02f, 0.05f, 0.08f, 0.9f);
            painel.style.paddingLeft = 24; painel.style.paddingRight = 24; painel.style.paddingTop = 18; painel.style.paddingBottom = 14;
            Arredondar(painel, 10);
            Texto(painel, "CONFIGURAÇÕES", 40, Color.white, true, 3);

            var abas = new VisualElement(); abas.style.flexDirection = FlexDirection.Row; abas.style.marginTop = 10;
            painel.Add(abas);
            Aba(abas, "TECLADO", false);
            Aba(abas, "JOYSTICK / HOTAS", true);

            var nomes = Mapeamento.Joysticks().Select(Mapeamento.NomeDispositivo).ToList();
            var ajuda = Texto(painel, !abaJoystick ? "Escolha um comando e pressione a nova tecla. Backspace deixa sem tecla; Esc cancela (e é sempre a pausa)."
                : (nomes.Count > 0 ? "Detectado: " + string.Join(", ", nomes) : "Nenhum joystick detectado. Conecte o aparelho por USB.")
                  + "\nControles Xbox e PlayStation já funcionam com o mapa padrão do jogo. Backspace remove a ligação.", 16, Cinza, false, 0);
            ajuda.style.marginTop = 10;
            avisoConfig = Texto(painel, mensagem, 18, Ouro, true, 0);
            avisoConfig.style.marginTop = 6; avisoConfig.style.marginBottom = 6; avisoConfig.style.minHeight = 26;

            lista = new ScrollView { verticalScrollerVisibility = ScrollerVisibility.Auto }; lista.style.flexGrow = 1; painel.Add(lista);
            if (abaJoystick)
            {
                foreach (EixoVoo e in Enum.GetValues(typeof(EixoVoo)))
                    Linha(Mapeamento.Nome(e), Mapeamento.NomeLigacao(e), () => CapturarEixo(e), () => Mapeamento.Limpar(e));
                foreach (Acao a in Enum.GetValues(typeof(Acao)))
                    if (a > Acao.PotenciaMenos) Linha(Mapeamento.Nome(a), Mapeamento.NomeLigacao(a), () => CapturarBotao(a), () => Mapeamento.Limpar(a));
            }
            else
                foreach (Acao a in Enum.GetValues(typeof(Acao)))
                    if (a != Acao.Pausa) Linha(Mapeamento.Nome(a), Mapeamento.NomeTecla(a), () => CapturarTecla(a), () => Mapeamento.DefinirTecla(a, Key.None));

            Linha("Restaurar padrão", "", () =>
            {
                if (abaJoystick) Mapeamento.RestaurarJoystick(); else Mapeamento.RestaurarTeclado();
                mensagem = "Padrão restaurado";
                Build();
            }, null);
            Botao(painel, "‹  VOLTAR", Cinza, Back);
        }

        void Aba(VisualElement parent, string nome, bool joystick)
        {
            var aba = new VisualElement();
            aba.style.height = 44; aba.style.paddingLeft = 22; aba.style.paddingRight = 22; aba.style.marginRight = 8; aba.style.justifyContent = Justify.Center; aba.style.borderBottomWidth = 4;
            Arredondar(aba, 5);
            Animar(aba);
            Texto(aba, nome, 18, Color.white, true, 2);
            int indice = comandos.Count;
            comandos.Add((() => TrocarAba(joystick), null));
            Ligar(aba, indice, on =>
            {
                aba.style.backgroundColor = on ? new Color(Azul.r, Azul.g, Azul.b, 0.55f) : new Color(1, 1, 1, abaJoystick == joystick ? 0.16f : 0.05f);
                aba.style.borderBottomColor = abaJoystick == joystick ? Ouro : new Color(0, 0, 0, 0);
            });
            parent.Add(aba);
        }

        void Linha(string nome, string valor, Action confirmar, Action limpar)
        {
            var linha = new VisualElement();
            linha.style.flexDirection = FlexDirection.Row; linha.style.justifyContent = Justify.SpaceBetween;
            linha.style.paddingLeft = 16; linha.style.paddingRight = 14; linha.style.paddingTop = 7; linha.style.paddingBottom = 7; linha.style.marginBottom = 4; linha.style.marginRight = 6; linha.style.borderLeftWidth = 4;
            Arredondar(linha, 5);
            Texto(linha, nome, 18, Color.white, false, 0);
            Texto(linha, valor, 18, Ouro, true, 0);
            int indice = comandos.Count;
            comandos.Add((confirmar, limpar));
            Ligar(linha, indice, on =>
            {
                linha.style.backgroundColor = on ? new Color(Azul.r, Azul.g, Azul.b, 0.4f) : new Color(1, 1, 1, 0.05f);
                linha.style.borderLeftColor = on ? Ouro : new Color(0, 0, 0, 0);
            });
            lista.Add(linha);
        }

        void TrocarAba(bool joystick)
        {
            if (abaJoystick == joystick) return;
            abaJoystick = joystick; rolagem = 0; mensagem = "";
            row = joystick ? 1 : 0;
            Build();
        }

        void ConfirmarConfiguracao()
        {
            if (Capturando || row >= comandos.Count) return;
            rolagem = lista.scrollOffset.y;
            comandos[row].confirmar();
        }

        void Escutar(string instrucao, Func<bool> passo)
        {
            avisoConfig.text = instrucao + "   (Esc cancela)";
            captura = passo;
            quadroCaptura = Time.frameCount;
            prazoCaptura = Time.unscaledTime + 12;
        }

        void CapturarTecla(Acao a) => Escutar($"Pressione a tecla para “{Mapeamento.Nome(a)}”", () =>
        {
            var kb = Keyboard.current;
            if (kb == null) return false;
            foreach (var tecla in kb.allKeys)
            {
                if (tecla == null || !tecla.wasPressedThisFrame) continue;
                var antiga = Mapeamento.DefinirTecla(a, tecla.keyCode == Key.Backspace ? Key.None : tecla.keyCode);
                mensagem = antiga.HasValue ? $"A tecla saiu de “{Mapeamento.Nome(antiga.Value)}”" : "";
                return true;
            }
            return false;
        });

        void CapturarBotao(Acao a) => Escutar($"Aperte o botão do joystick para “{Mapeamento.Nome(a)}”", () =>
        {
            foreach (var d in Mapeamento.Joysticks())
                foreach (var c in d.allControls)
                {
                    if (!(c is ButtonControl b) || b.synthetic || !b.wasPressedThisFrame) continue;
                    Mapeamento.Definir(a, b);
                    mensagem = "";
                    return true;
                }
            return false;
        });

        // Guarda a leitura parada, espera o eixo se mover e toma o ponto mais distante dela.
        void CapturarEixo(EixoVoo e)
        {
            var parado = new Dictionary<AxisControl, float>();
            foreach (var d in Mapeamento.Joysticks())
                foreach (var c in d.allControls)
                    if (c is AxisControl eixo && !(c is ButtonControl) && !c.synthetic) parado[eixo] = eixo.ReadValue();
            AxisControl movido = null;
            float extremo = 0, fim = 0;
            Escutar(Mapeamento.Instrucao(e), () =>
            {
                if (movido == null)
                {
                    foreach (var p in parado)
                        if (Mathf.Abs(p.Key.ReadValue() - p.Value) > 0.4f) { movido = p.Key; extremo = movido.ReadValue(); fim = Time.unscaledTime + 1.2f; break; }
                    return false;
                }
                float v = movido.ReadValue();
                if (Mathf.Abs(v - parado[movido]) > Mathf.Abs(extremo - parado[movido])) extremo = v;
                if (Time.unscaledTime < fim) return false;
                Mapeamento.Definir(e, movido, parado[movido], extremo);
                mensagem = "";
                return true;
            });
        }

        // Verdadeiro enquanto a tela esta esperando um comando, para a navegacao nao reagir a ele.
        bool AtualizarConfiguracao()
        {
            if (Tela != Configuracoes) return false;
            var kb = Keyboard.current;
            if (captura == null)
            {
                if (kb != null && kb.backspaceKey.wasPressedThisFrame && row < comandos.Count && comandos[row].limpar != null)
                {
                    rolagem = lista.scrollOffset.y;
                    comandos[row].limpar();
                    Build();
                }
                return false;
            }
            if (Time.frameCount == quadroCaptura) return true;
            bool cancelar = (kb != null && kb.escapeKey.wasPressedThisFrame) || Time.unscaledTime > prazoCaptura;
            if (cancelar) mensagem = "";
            if (cancelar || captura()) { captura = null; Build(); }
            return true;
        }
    }
}
