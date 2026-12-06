using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace FABSim.Game
{
    public sealed partial class Hud
    {
        Vector2 mouseAntes;
        float mouseVisto = -10;
        readonly List<(Vector3 local, string nome, Func<string> estado, Action acao)> botoes = new List<(Vector3, string, Func<string>, Action)>();
        readonly Dictionary<TelaParte, List<Vector3>> vertices = new Dictionary<TelaParte, List<Vector3>>();

        void DrawIls()
        {
            if (!Ils.Buscar(F.S, out var a)) return;
            var c = new Vector2(W / 2, H / 2);
            float lat = Mathf.Clamp((float)(-a.Lateral / 2.5), -1, 1), ramp = Mathf.Clamp((float)(a.Rampa / 0.7), -1, 1);
            const float Curso = 140;
            for (int i = -2; i <= 2; i++)
            {
                if (i == 0) continue;
                Ring(c + new Vector2(i * Curso / 2, 150), 3, GD, 1.2f);
                Ring(c + new Vector2(230, i * Curso / 2), 3, GD, 1.2f);
            }
            Line(c + new Vector2(0, 140), c + new Vector2(0, 160), GD, 2);
            Line(c + new Vector2(220, 0), c + new Vector2(240, 0), GD, 2);
            var x = c + new Vector2(lat * Curso, 0);
            var y = c + new Vector2(0, ramp * Curso);
            Line(x + new Vector2(0, -90), x + new Vector2(0, 90), RT, 2);
            Line(y + new Vector2(-90, 0), y + new Vector2(90, 0), RT, 2);
            Dot(c + new Vector2(lat * Curso, 150), 5, RT);
            Dot(c + new Vector2(230, ramp * Curso), 5, RT);
            string rampa = Math.Abs(a.Rampa) < 0.25 ? "na rampa" : a.Rampa > 0 ? "ALTO" : "BAIXO";
            Txt($"ILS {a.Icao} pista {a.Pista}   {a.Distancia / 1000:0.0} km   {rampa}", c + new Vector2(0, 178), 15, RT);
        }

        void MontarBotoes()
        {
            var rig = F.Rig;
            var olho = F.Fit.EyeLocal;
            var painel = rig.PainelPara(olho);
            float meia = 0.08f;
            foreach (var t in rig.Telas) if (!t.Auxiliar && Mathf.Abs(t.Centro.x - olho.x) < 0.6f) meia = Mathf.Max(meia, Mathf.Abs(t.Centro.x - painel.x));
            Vector3 Em(int lado, int linha) => painel + new Vector3(lado * (meia + 0.13f), 0.075f - linha * 0.05f, 0);
            void Botao(int lado, int linha, string nome, Func<string> estado, Action acao) => botoes.Add((Em(lado, linha), nome, estado, acao));
            void Pedir(FabInput.Cmd c) => F.Input.Pedir(c);
            bool painelProprio = rig.Cliques.Count > 0;
            if (!painelProprio && !F.Ac.GearFixed) Botao(-1, 0, "TREM", () => EstadoComando(FabInput.Cmd.Trem), () => Pedir(FabInput.Cmd.Trem));
            if (!painelProprio) Botao(-1, 1, "FLAPS", () => F.Ctl.FlapIdx.ToString(), () => F.Ctl.FlapIdx = (F.Ctl.FlapIdx + 1) % F.Ac.FlapNotches.Length);
            if (!painelProprio) Botao(-1, 2, "AEROFREIO", () => EstadoComando(FabInput.Cmd.Aerofreio), () => Pedir(FabInput.Cmd.Aerofreio));
            if (!painelProprio) Botao(-1, 3, "FREIO ESTAC.", () => EstadoComando(FabInput.Cmd.Estacionamento), () => Pedir(FabInput.Cmd.Estacionamento));
            if (!painelProprio && F.TemArmamento) Botao(1, 0, "MASTER ARM", () => F.MasterArm ? "ARMADO" : "SEGURO", () => Pedir(FabInput.Cmd.Armamento));
            if (!painelProprio && F.TemPiloto) Botao(1, 1, "PILOTO AUTO", () => EstadoComando(FabInput.Cmd.Piloto), () => Pedir(FabInput.Cmd.Piloto));
            if (!painelProprio) Botao(1, 2, "FAROL", () => EstadoComando(FabInput.Cmd.Farol), () => Pedir(FabInput.Cmd.Farol));
            if (!painelProprio) Botao(1, 3, "MOTOR", () => EstadoComando(FabInput.Cmd.Motor), () => Pedir(FabInput.Cmd.Motor));
            foreach (var (pos, id) in rig.Cliques)
            {
                if (id == "START") botoes.Add((pos, "START", () => EstadoComando(FabInput.Cmd.Motor), () => Pedir(FabInput.Cmd.Motor)));
                else if (id == "TREM") botoes.Add((pos, "IN / UT", () => EstadoComando(FabInput.Cmd.Trem), () => Pedir(FabInput.Cmd.Trem)));
                else { int i = int.Parse(id.Substring(1)); botoes.Add((pos, Ufc.Rotulo(i), () => F.Ufc.Funcao(i), () => { F.Ufc.Tecla(i); rig.Apertar(i); })); }
            }
        }

        // Os pontos so aparecem enquanto o mouse esta em uso, para nao sujar a vista de quem joga no controle.
        void DrawCabine()
        {
            var mouse = Mouse.current;
            if (mouse == null || F.Rig == null || F.Fit == null) return;
            var tela = mouse.position.ReadValue();
            if ((tela - mouseAntes).sqrMagnitude > 4 || mouse.leftButton.isPressed) mouseVisto = Time.unscaledTime;
            mouseAntes = tela;
            if (Time.unscaledTime - mouseVisto > 4) return;
            var m = new Vector2(tela.x / Screen.width * W, (1 - tela.y / Screen.height) * H);
            for (var v = root.panel.Pick(m); v != null; v = v.parent) if (v is Button || v is RepeatButton) return;
            bool clique = mouse.leftButton.wasPressedThisFrame;
            if (botoes.Count == 0) MontarBotoes();
            foreach (var b in botoes)
            {
                if (!Proj(F.model.TransformPoint(b.local), out var p)) continue;
                bool sobre = Vector2.Distance(p, m) < 16;
                if (F.Rig.Cliques.Count == 0) Ring(p, sobre ? 11 : 6, sobre ? AM : GD, sobre ? 2.4f : 1.4f);
                if (!sobre) continue;
                Txt($"{b.nome}: {b.estado()}", p + new Vector2(0, -24), 15, AM);
                if (clique) { b.acao(); K.Audio.Click(); }
            }
            for (int i = 0; i < F.Rig.Telas.Count; i++)
            {
                var d = F.Rig.Telas[i];
                if (!d.Cicla || !Retangulo(d, out var r) || !r.Contains(m)) continue;
                Box(r.center, r.width / 2, r.height / 2, AM, 2);
                Txt("clique: próxima página", new Vector2(r.center.x, r.yMin - 14), 14, AM);
                if (clique) { telas?.ProximaPagina(i); K.Audio.Click(); }
                break;
            }
        }

        bool Retangulo(TelaDef d, out Rect r)
        {
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            r = default;
            foreach (var parte in d.Partes)
                foreach (var v in Vertices(parte))
                {
                    if (!Proj(parte.R.transform.TransformPoint(v), out var p)) return false;
                    min = Vector2.Min(min, p); max = Vector2.Max(max, p);
                }
            r = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            return d.Partes.Count > 0;
        }

        // Os limites do renderer ainda sao os da malha inteira de onde a tela foi recortada.
        List<Vector3> Vertices(TelaParte parte)
        {
            if (vertices.TryGetValue(parte, out var lista)) return lista;
            var todos = parte.Malha.vertices;
            var usados = new HashSet<int>(parte.Malha.triangles);
            lista = new List<Vector3>(usados.Count);
            foreach (int i in usados) lista.Add(todos[i]);
            return vertices[parte] = lista;
        }
    }
}
