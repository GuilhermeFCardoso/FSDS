using System;
using System.Collections.Generic;
using FABSim.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace FABSim.Game
{
    // Escolha de origem e destino em qualquer ponto do mapa; perto de uma base o ponto vira a base.
    public sealed partial class Saguao
    {
        const float RaioBase = 16;
        MapaTatico mapaEsc;
        VisualElement simbolos;
        Button botOrigem, botDestino;
        Label infoMapa;
        bool escolhendoOrigem = true;
        readonly List<(Vector2 a, Vector2 b, Color c, float w)> linhasMapa = new List<(Vector2, Vector2, Color, float)>();
        readonly List<(Vector2 p, float r, Color c, bool cheio)> circulosMapa = new List<(Vector2, float, Color, bool)>();
        readonly List<Label> rotulosMapa = new List<Label>();

        public bool MapaAberto => mapaEsc != null && mapaEsc.Aberto;

        void CriarMapa()
        {
            mapaEsc = new MapaTatico(root, null) { AoEscolher = EscolherNoMapa };
            botOrigem = mapaEsc.Botao("Origem", () => TrocarAlvo(true));
            botDestino = mapaEsc.Botao("Destino", () => TrocarAlvo(false));
            mapaEsc.Botao("Concluir (Esc)", FecharMapa);
            infoMapa = new Label(); infoMapa.style.color = Color.white; infoMapa.style.fontSize = 15; infoMapa.style.marginLeft = 12;
            mapaEsc.Barra.Add(infoMapa);
            simbolos = new VisualElement { pickingMode = PickingMode.Ignore };
            simbolos.style.position = Position.Absolute;
            simbolos.style.left = simbolos.style.right = simbolos.style.top = simbolos.style.bottom = 0;
            simbolos.style.display = DisplayStyle.None;
            simbolos.generateVisualContent += DesenharMapa;
            root.Add(simbolos);
        }

        public void AbrirMapa()
        {
            if (mapaEsc == null) CriarMapa();
            var o = Planejamento.OrigemAd; var d = Planejamento.DestinoAd;
            double km = PlanoVoo.Distancia(o, d) / 1000, lat = (o.Lat + d.Lat) / 2;
            double mpp = Math.Max(km, 20) * 1000 / 1200;
            int zoom = (int)Math.Floor(Math.Log(156543.03 * Math.Cos(lat * Math.PI / 180) / mpp, 2));
            mapaEsc.Centrar(lat, (o.Lon + d.Lon) / 2, Mathf.Clamp(zoom, 3, 9));
            escolhendoOrigem = true;
            plano = Planejamento.Calcular();
            AtualizarInfo();
            simbolos.style.display = DisplayStyle.Flex;
            mapaEsc.Abrir();
        }

        public void FecharMapa()
        {
            mapaEsc.Fechar();
            simbolos.style.display = DisplayStyle.None;
            Build();
        }

        void TrocarAlvo(bool origem)
        {
            escolhendoOrigem = origem;
            AtualizarInfo();
        }

        public void EscolherNoMapa(double lat, double lon)
        {
            string icao = null;
            float melhor = RaioBase * RaioBase;
            foreach (var b in Planejamento.Bases)
            {
                float d2 = (mapaEsc.Tela(b.Lat, b.Lon) - mapaEsc.Tela(lat, lon)).sqrMagnitude;
                if (d2 < melhor) { melhor = d2; icao = b.Nome; }
            }
            Planejamento.Escolher(escolhendoOrigem, icao, lat, lon);
            plano = Planejamento.Calcular();
            if (escolhendoOrigem) escolhendoOrigem = false;
            AtualizarInfo();
        }

        void AtualizarInfo()
        {
            void Estilo(Button b, bool ativo) { b.style.backgroundColor = ativo ? new Color(Azul.r, Azul.g, Azul.b, 0.9f) : new StyleColor(StyleKeyword.Null); }
            Estilo(botOrigem, escolhendoOrigem); Estilo(botDestino, !escolhendoOrigem);
            string aviso = plano.Viavel ? $"{plano.Distancia / 1000:0} km · {Rota.Tempo(plano.Tempo)}" : plano.Aviso;
            infoMapa.text = $"A: {Planejamento.OrigemAd.Nome}   B: {Planejamento.DestinoAd.Nome}   {aviso}";
            infoMapa.style.color = plano.Viavel ? Color.white : Verm;
        }

        void Rotulo(int i, string texto, Vector2 p, Color cor, bool destaque = false)
        {
            while (rotulosMapa.Count <= i)
            {
                var l = new Label { pickingMode = PickingMode.Ignore };
                l.style.position = Position.Absolute; l.style.width = 180; l.style.unityTextAlign = TextAnchor.MiddleCenter;
                simbolos.Add(l); rotulosMapa.Add(l);
            }
            var r = rotulosMapa[i];
            r.text = texto; r.style.color = cor; r.style.fontSize = destaque ? 18 : 12; r.style.unityTextOutlineWidth = destaque ? 0.25f : 0.2f; r.style.unityTextOutlineColor = destaque ? Color.black : Color.white; r.style.unityFontStyleAndWeight = destaque ? FontStyle.Bold : FontStyle.Normal; r.style.display = DisplayStyle.Flex;
            r.style.left = p.x - 90; r.style.top = p.y;
        }

        bool AtualizarMapa()
        {
            if (!MapaAberto) return false;
            var kb = Keyboard.current; var pad = Gamepad.current;
            if ((kb != null && (kb.escapeKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) || (pad != null && pad.buttonEast.wasPressedThisFrame)) { FecharMapa(); return true; }
            if (pad != null && pad.buttonWest.wasPressedThisFrame) TrocarAlvo(!escolhendoOrigem);
            float w = root.resolvedStyle.width, h = root.resolvedStyle.height;
            if (float.IsNaN(w) || w <= 0) return true;
            mapaEsc.Atualizar(w, h);
            linhasMapa.Clear(); circulosMapa.Clear();
            int n = 0;
            bool zoomado = mapaEsc.Zoom >= 6;
            foreach (var b in Planejamento.Bases)
            {
                var p = mapaEsc.Tela(b.Lat, b.Lon);
                if (p.x < -20 || p.x > w + 20 || p.y < 50 || p.y > h + 20) continue;
                circulosMapa.Add((p, 4, new Color(0.05f, 0.1f, 0.2f), true));
                if (zoomado) Rotulo(n++, b.Nome, p + new Vector2(0, 6), new Color(0.05f, 0.1f, 0.2f));
            }
            var pontos = new List<Aerodromo> { plano.Origem };
            if (plano.Tanque != null) pontos.Add(plano.Tanque);
            pontos.AddRange(plano.Paradas);
            pontos.Add(plano.Destino);
            for (int i = 1; i < pontos.Count; i++)
                linhasMapa.Add((mapaEsc.Tela(pontos[i - 1].Lat, pontos[i - 1].Lon), mapaEsc.Tela(pontos[i].Lat, pontos[i].Lon), plano.Viavel ? Verde : Verm, 3));
            foreach (var par in new[] { (plano.Origem, "A", Verde), (plano.Destino, "B", Amb) })
            {
                var p = mapaEsc.Tela(par.Item1.Lat, par.Item1.Lon);
                circulosMapa.Add((p, 10, par.Item3, false));
                circulosMapa.Add((p, 3, par.Item3, true));
                Rotulo(n++, par.Item2, p + new Vector2(0, -32), par.Item3, true);
            }
            if (plano.Tanque != null)
            {
                var p = mapaEsc.Tela(plano.Tanque.Lat, plano.Tanque.Lon);
                circulosMapa.Add((p, 7, Azul, false));
                Rotulo(n++, "REVO", p + new Vector2(0, 9), Azul);
            }
            for (int i = n; i < rotulosMapa.Count; i++) rotulosMapa[i].style.display = DisplayStyle.None;
            simbolos.MarkDirtyRepaint();
            return true;
        }

        void DesenharMapa(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            p.lineCap = LineCap.Round;
            foreach (var l in linhasMapa)
            {
                p.strokeColor = l.c; p.lineWidth = l.w;
                p.BeginPath(); p.MoveTo(l.a); p.LineTo(l.b); p.Stroke();
            }
            foreach (var c in circulosMapa)
            {
                p.BeginPath(); p.Arc(c.p, c.r, new Angle(0), new Angle(360)); p.ClosePath();
                if (c.cheio) { p.fillColor = c.c; p.Fill(); } else { p.strokeColor = c.c; p.lineWidth = 3; p.Stroke(); }
            }
        }
    }
}
