using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace FABSim.Game
{
    sealed class PainelPiloto
    {
        static readonly Color Verde = new Color(0.35f, 1f, 0.55f);
        static readonly Color Fundo = new Color(1, 1, 1, 0.08f);

        readonly FlightController f;
        readonly VisualElement faixa, caixa;
        readonly Label proa, alt, vel;
        readonly Button rota;

        public PainelPiloto(VisualElement parent, FlightController voo)
        {
            f = voo;
            faixa = new VisualElement { pickingMode = PickingMode.Ignore };
            faixa.style.position = Position.Absolute;
            faixa.style.left = faixa.style.right = 0;
            faixa.style.bottom = 112;
            faixa.style.alignItems = Align.Center;
            caixa = new VisualElement();
            caixa.style.flexDirection = FlexDirection.Row;
            caixa.style.backgroundColor = new Color(0.02f, 0.05f, 0.07f, 0.78f);
            caixa.style.paddingTop = caixa.style.paddingBottom = caixa.style.paddingLeft = caixa.style.paddingRight = 6;
            caixa.style.borderTopLeftRadius = caixa.style.borderTopRightRadius = caixa.style.borderBottomLeftRadius = caixa.style.borderBottomRightRadius = 6;
            faixa.Add(caixa);
            parent.Add(faixa);

            string T(Acao a) => Mapeamento.NomeTecla(a);
            proa = Campo($"PROA  {T(Acao.ProaMenos)} / {T(Acao.ProaMais)}", d => f.AjustarPiloto(0, 0, d));
            alt = Campo($"ALT  {T(Acao.AltMenos)} / {T(Acao.AltMais)}", d => f.AjustarPiloto(d, 0, 0));
            vel = Campo($"VEL  {T(Acao.VelMenos)} / {T(Acao.VelMais)}", d => f.AjustarPiloto(0, d, 0));
            rota = Botao(new Button(f.AlternarNav) { text = "ROTA  " + T(Acao.SeguirRota) }, 100);
            caixa.Add(rota);
            caixa.Add(Botao(new Button(f.AlternarPiloto) { text = "A/P OFF  " + T(Acao.Piloto) }, 116));
        }

        Label Campo(string titulo, Action<int> ajustar)
        {
            var coluna = new VisualElement();
            coluna.style.marginRight = 10;
            var t = new Label(titulo);
            t.style.fontSize = 11; t.style.color = new Color(1, 1, 1, 0.6f); t.style.unityTextAlign = TextAnchor.MiddleCenter;
            var linha = new VisualElement();
            linha.style.flexDirection = FlexDirection.Row;
            var valor = new Label();
            valor.style.width = 92; valor.style.fontSize = 18; valor.style.color = Verde; valor.style.unityTextAlign = TextAnchor.MiddleCenter;
            linha.Add(Botao(new RepeatButton(() => ajustar(-1), 350, 80) { text = "−" }, 30));
            linha.Add(valor);
            linha.Add(Botao(new RepeatButton(() => ajustar(1), 350, 80) { text = "+" }, 30));
            coluna.Add(t); coluna.Add(linha);
            caixa.Add(coluna);
            return valor;
        }

        static T Botao<T>(T b, float largura) where T : VisualElement
        {
            b.focusable = false;
            b.style.width = largura; b.style.height = 28; b.style.alignSelf = Align.FlexEnd;
            b.style.fontSize = 14; b.style.color = Color.white; b.style.backgroundColor = Fundo;
            b.style.unityTextAlign = TextAnchor.MiddleCenter;
            return b;
        }

        public void Atualizar(bool visivel)
        {
            faixa.style.display = visivel ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visivel) return;
            proa.text = $"{f.ApProa:000}°";
            alt.text = $"{f.ApAltFt} ft";
            vel.text = f.ApAcel ? $"{f.ApKt} kt" : "MANUAL";
            rota.style.backgroundColor = f.ApNav ? new Color(0.35f, 1f, 0.55f, 0.4f) : Fundo;
        }
    }
}
