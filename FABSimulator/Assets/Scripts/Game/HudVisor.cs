using System;
using FABSim.Core;
using UnityEngine;

namespace FABSim.Game
{
    // Com o HUD da tela desligado, a simbologia passa a aparecer só no vidro do visor da cabine.
    public sealed partial class Hud
    {
        Vector2[] recorte;
        float escalaTxt = 1;

        bool NoVidro(Vector2 p)
        {
            for (int i = 0; i < recorte.Length; i++)
                if (Lado(i, p) < 0) return false;
            return true;
        }

        float Lado(int i, Vector2 p)
        {
            Vector2 a = recorte[i], e = recorte[(i + 1) % recorte.Length] - a;
            return e.x * (p.y - a.y) - e.y * (p.x - a.x);
        }

        bool Cortar(ref Vector2 a, ref Vector2 b)
        {
            for (int i = 0; i < recorte.Length; i++)
            {
                float da = Lado(i, a), db = Lado(i, b);
                if (da < 0 && db < 0) return false;
                if (da < 0) a = Vector2.Lerp(a, b, da / (da - db));
                else if (db < 0) b = Vector2.Lerp(b, a, db / (db - da));
            }
            return true;
        }

        void DrawVisor()
        {
            var local = F.Rig?.Visor;
            if (local == null) return;
            var poli = new Vector2[local.Length];
            Vector2 min = new Vector2(1e9f, 1e9f), max = -min;
            for (int i = 0; i < local.Length; i++)
            {
                if (!Proj(F.model.TransformPoint(local[i]), out poli[i])) return;
                min = Vector2.Min(min, poli[i]); max = Vector2.Max(max, poli[i]);
            }
            float area = 0;
            for (int i = 0; i < poli.Length; i++)
            {
                Vector2 a = poli[i], b = poli[(i + 1) % poli.Length];
                area += a.x * b.y - b.x * a.y;
            }
            if (area < 0) Array.Reverse(poli);

            var s = F.S; var d = s.Diag;
            Vector2 m = (min + max) / 2, t = (max - min) / 2;
            Vector2 Em(float x, float y) => m + new Vector2(t.x * x, t.y * y);
            recorte = poli;
            escalaTxt = Mathf.Clamp(t.x / 110, 0.6f, 1.5f);
            float k = t.y / 260;

            DrawEscada(s);
            DrawVetor(s);
            if (!ProjDir(F.model.forward, out var mira)) mira = m;
            DrawMira(K.Sess, mira, k);

            Txt(((int)Math.Round(d.Hdg) % 360 + 360) % 360 + "°", Em(0, -0.82f), 16, G);
            Txt($"{d.Ias:0}", Em(-0.62f, -0.12f), 19, G);
            Txt($"{s.Z * FlightModel.FT:0}", Em(0.62f, -0.12f), 19, G);
            // Visor pequeno (A-29, KC-390): os dados secundarios se sobrepoem.
            if (t.x > 70)
            {
                Txt($"M {d.Mach:0.00}", Em(-0.58f, 0.34f), 13, G);
                Txt($"G {d.Nz:0.0}", Em(-0.58f, 0.62f), 13, d.Nz > F.Ac.NzLimitHigh * 0.9 ? AM : G);
                Txt($"RA {d.Agl * FlightModel.FT:0}", Em(0.58f, 0.34f), 13, d.Agl < 300 ? AM : G);
                Txt($"VS {d.Vsi:0}", Em(0.58f, 0.62f), 13, G);
            }
            if (K.Sess.Avail.Count > 0) Txt($"{WeaponName(K.Sess.Sel)} {Count(K.Sess.Sel)}", Em(0, 0.8f), 14, G);
            if (d.Agl < 500 && d.Vsi < -2000 && !s.Contact && !F.Ctl.GearDown) Txt("PULL UP", Em(0, 0.25f), 24, RD);
            if (s.Buf > 0.15) Txt("STALL", Em(0, 0.4f), 22, RD);
            else if (AoaNoLimite(s)) Txt("AOA LIM", Em(0, 0.4f), 18, AM);

            recorte = null;
            escalaTxt = 1;
        }
    }
}
