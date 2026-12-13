using System;
using System.Collections.Generic;
using FABSim.Core;
using UnityEngine;

namespace FABSim.Game
{
    // Instrumentos, lâmpadas e comandos do painel do F-39E: o modelo os traz como ilhas de malha, localizadas pelas caixas medidas no espaço do avião.
    public sealed partial class AircraftRig
    {
        static readonly Color Vermelho = new Color(1f, 0.12f, 0.08f), Ambar = new Color(1f, 0.7f, 0.1f);
        FlightState ultimo;
        readonly List<(Renderer r, Func<FlightState, bool> acesa)> luzes = new List<(Renderer, Func<FlightState, bool>)>();
        readonly float[] teclaAteh = new float[15];
        float alavanca;
        public readonly List<(Vector3 pos, string id)> Cliques = new List<(Vector3, string)>();

        public void Apertar(int tecla) => teclaAteh[tecla] = Time.unscaledTime + 0.18f;

        static Func<Bounds, bool> Alvo(float x0, float y0, float z0, float x1, float y1, float z1) =>
            b => Perto(b.min, x0, y0, z0) && Perto(b.max, x1, y1, z1);

        static bool Perto(Vector3 p, float x, float y, float z) => Mathf.Abs(p.x - x) < 0.0009f && Mathf.Abs(p.y - y) < 0.0009f && Mathf.Abs(p.z - z) < 0.0009f;

        List<Transform> Ilhas(string no, params Func<Bounds, bool>[] alvos) => Island(no, 1, 0, 0, 0, 0, 0, 0, true, b => Array.Exists(alvos, a => a(b)));

        void Ponteiro(List<Transform> grupo, Vector3 pivo, Func<FlightState, float> grausHorario)
        {
            if (grupo.Count == 0) return;
            Attach(grupo, pivo).Giro = () => Quaternion.Euler(0, 0, -grausHorario(ultimo));
        }

        // Escala não linear do velocímetro, medida na textura do mostrador (0 em 180 graus, sentido horário).
        static float AnguloVelocidade(float kmh) => kmh <= 165 ? 211 : kmh <= 300 ? 211 + (kmh - 165) * 0.489f : 277 + Mathf.Min(kmh - 300, 1150) * 0.2082f;

        static float Pct(double n) => Mathf.Clamp01((float)n / 110);

        void Luz(Vector3 centro, float diametro, Color cor, Func<FlightState, bool> acesa)
        {
            var go = new GameObject("Luz");
            go.transform.SetParent(root, false);
            go.transform.localPosition = centro;
            var v = new Vector3[17];
            var t = new int[16 * 3];
            for (int i = 0; i < 16; i++)
            {
                float a = -i * Mathf.PI / 8;
                v[i + 1] = new Vector3(Mathf.Cos(a), Mathf.Sin(a)) * diametro / 2;
                t[i * 3] = 0; t[i * 3 + 1] = i + 1; t[i * 3 + 2] = (i + 1) % 16 + 1;
            }
            var mesh = new Mesh { name = "Luz", vertices = v, triangles = t };
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            var mat = new Material(Resources.Load<Material>("FabTela"));
            mat.SetColor("_UnlitColor", cor);
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.enabled = false;
            luzes.Add((r, acesa));
        }

        bool Alerta(FlightState s) => s.Diag.StallWarn || (!s.Contact && s.Diag.Alpha > 0.92 * ac.AlphaMax) || s.Fuel < 0.1 * (ac.FuelMax + GameSession.ExtraFuel()) || s.Diag.Nz > ac.NzLimitHigh * 0.95;

        void PainelF39E()
        {
            Visor = new[]
            {
                new Vector3(-.125f, .968f, 5.508f), new Vector3(.125f, .968f, 5.508f), new Vector3(.148f, 1.015f, 5.475f), new Vector3(.148f, 1.11f, 5.403f),
                new Vector3(.11f, 1.157f, 5.368f), new Vector3(-.11f, 1.157f, 5.368f), new Vector3(-.148f, 1.11f, 5.403f), new Vector3(-.148f, 1.015f, 5.475f),
            };
            Ponteiro(Ilhas("Object_31", Alvo(-.267f, .750f, 5.595f, -.261f, .790f, 5.602f), Alvo(-.267f, .774f, 5.599f, -.262f, .779f, 5.600f)),
                new Vector3(-.2643f, .7765f, 5.6f), s => AnguloVelocidade((float)s.Diag.Ias * 1.852f) - 180);
            Ponteiro(Ilhas("Object_25", Alvo(.262f, .750f, 5.594f, .266f, .788f, 5.601f), Alvo(.261f, .761f, 5.598f, .267f, .777f, 5.601f), Alvo(.261f, .773f, 5.598f, .267f, .779f, 5.602f)),
                new Vector3(.264f, .7765f, 5.6f), s => 360 * Mathf.Repeat((float)s.Z / 1000, 1));
            Ponteiro(Ilhas("Object_24", Alvo(.147f, .744f, 5.592f, .213f, .809f, 5.605f)),
                new Vector3(.18f, .7765f, 5.6f), s => -(float)s.Diag.Hdg);
            Ponteiro(Ilhas("Object_28", Alvo(-.206f, .763f, 5.590f, -.151f, .779f, 5.592f)),
                new Vector3(-.1785f, .7765f, 5.59f), s => -(float)(s.Diag.Roll * 180 / Math.PI));
            Ponteiro(Ilhas("Object_29", Alvo(-.187f, .761f, 5.622f, -.171f, .780f, 5.641f)),
                new Vector3(-.179f, .7705f, 5.63f), s => -(float)s.Diag.Hdg);
            Ponteiro(Ilhas("Object_26", Alvo(.375f, .469f, 5.524f, .376f, .471f, 5.526f), Alvo(.371f, .468f, 5.524f, .394f, .476f, 5.528f)),
                new Vector3(.3755f, .47f, 5.526f), s => 135 + 270 * Pct(s.Diag.NPct));
            Ponteiro(Ilhas("Object_30", Alvo(.438f, .469f, 5.524f, .440f, .471f, 5.526f), Alvo(.435f, .467f, 5.523f, .456f, .478f, 5.529f)),
                new Vector3(.439f, .47f, 5.526f), s => 135 + 270 * Mathf.Clamp01(0.2f + 0.5f * (float)s.N + 0.3f * (float)s.Ab));

            Luz(new Vector3(-.3175f, .753f, 5.587f), .0065f, Vermelho, Alerta);
            Luz(new Vector3(-.3415f, .753f, 5.587f), .0065f, Vermelho, Alerta);
            Luz(new Vector3(-.2045f, .8275f, 5.5995f), .009f, Ambar, s => s.Sb > .05);

            var barras = Ilhas("Object_21", Alvo(-.395f, .482f, 5.526f, -.386f, .509f, 5.539f), Alvo(-.390f, .453f, 5.513f, -.380f, .480f, 5.525f), Alvo(-.402f, .453f, 5.513f, -.392f, .480f, 5.525f));
            foreach (var b in barras) luzes.Add((b.GetComponent<Renderer>(), s => s.Gear > .95));
            Slide(Ilhas("Object_81", Alvo(-.362f, .516f, 5.498f, -.355f, .543f, 5.525f), Alvo(-.360f, .479f, 5.514f, -.357f, .524f, 5.552f)), Down * .03f,
                _ => alavanca = Mathf.MoveTowards(alavanca, Comando != null && !Comando.GearDown ? 0 : 1, Time.deltaTime * 2.5f));
            var partida = Ilhas("Object_85", Alvo(-.427f, .453f, 5.492f, -.419f, .461f, 5.514f));
            if (partida.Count > 0) Attach(partida, new Vector3(-.423f, .457f, 5.513f)).Giro = () => Quaternion.Euler(Comando != null && Comando.EngineCut ? -25 : 25, 0, 0);

            Tela(Ilhas("Object_16", Alvo(.323f, .740f, 5.596f, .365f, .761f, 5.600f)), CockpitDisplays.Combustivel, false);
            Telas[Telas.Count - 1].Auxiliar = true;
            TelaQuad(new Vector3(.0656f, .915f, 5.2952f), .0432f, .062f, CockpitDisplays.Teclado, false, -.47f);
            Telas[Telas.Count - 1].Auxiliar = true;

            float[] colunas = { -.0797f, -.0533f, -.0271f, -.0011f, .0251f }, linhas = { .9363f, .913f, .8895f }, fundo = { 5.2829f, 5.2939f, 5.3051f };
            for (int i = 0; i < 15; i++)
            {
                float cx = colunas[i % 5], cy = linhas[i / 5], z = fundo[i / 5];
                int tecla = i;
                var cap = Ilhas("Object_12", Alvo(cx - .0076f, cy - .0079f, z, cx + .0076f, cy + .0079f, z + .0068f));
                Slide(cap, Fwd * .0018f, _ => Time.unscaledTime < teclaAteh[tecla] ? 1 : 0);
                Cliques.Add((new Vector3(cx, cy, z - .002f), "K" + i));
            }
            Cliques.Add((new Vector3(-.423f, .457f, 5.495f), "START"));
            Cliques.Add((new Vector3(-.3585f, .53f, 5.495f), "TREM"));
        }
    }
}
