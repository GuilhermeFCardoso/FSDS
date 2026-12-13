using System;
using System.Collections.Generic;
using FABSim.Core;
using UnityEngine.InputSystem;

namespace FABSim.Game
{
    public sealed class FabInput
    {
        double kbPitch, kbRoll, kbYaw, padYaw, holdVal;
        bool hold, padThr, speedbrakeOn, gatilhoLivre;
        double repTempo, repTotal;
        bool joyPotencia;
        double? joyReferencia;
        public bool Invert;

        public bool ToggleCamera, ToggleMenu, ToggleMap, Restart, NextWeapon, PrevWeapon, Fire, FireHeld, Gun, Flare, NextTarget;
        public bool ToggleProbe, ToggleAp, ToggleLight, ToggleArm, Jettison, NextPage, LookZoomed, ToggleEngine;
        public double ZoomAxis;
        public int ApAlt, ApVel, ApRumo;
        public bool ApModo, PotenciaManual, PilotoLigado, MapaAberto, Marcadores = true, HudVerde = true, LuzCabine = true;
        bool menuComPiloto, selUsou;
        double selHeld;

        // Roda do View (toque): so os comandos que o aviao tem. Armamento fica fora, em View + X e View + A.
        public enum Cmd { Trem, Aerofreio, Estacionamento, Compensador, Piloto, PilotoRumo, PilotoAlt, PilotoVel, PilotoNav, Sonda, Farol, Motor, Marcadores, Hud, Tela, Armamento, LuzCabine }
        public readonly List<Cmd> MenuItens = new List<Cmd>();
        public bool MenuAberto, Bloqueado;
        public int MenuIdx;

        public static string Nome(Cmd c) => c switch
        {
            Cmd.Trem => "Trem de pouso", Cmd.Aerofreio => "Aerofreio", Cmd.Estacionamento => "Freio de estacionamento",
            Cmd.Compensador => "Compensador", Cmd.Piloto => "Piloto automático", Cmd.PilotoRumo => "   A/P proa", Cmd.PilotoAlt => "   A/P altitude",
            Cmd.PilotoVel => "   A/P velocidade", Cmd.PilotoNav => "   A/P seguir rota", Cmd.Sonda => "Sonda de reabastecimento",
            Cmd.Farol => "Farol", Cmd.Motor => "Motor", Cmd.Marcadores => "Marcadores", Cmd.Hud => "HUD", Cmd.LuzCabine => "Luz da cabine", _ => "Página da tela",
        };

        void MontarMenu(AircraftDef ac)
        {
            MenuItens.Clear();
            if (!ac.GearFixed) MenuItens.Add(Cmd.Trem);
            MenuItens.Add(Cmd.Aerofreio);
            MenuItens.Add(Cmd.Estacionamento);
            MenuItens.Add(Cmd.Compensador);
            menuComPiloto = PilotoLigado;
            if (ac.Id != "a29")
            {
                MenuItens.Add(Cmd.Piloto);
                if (PilotoLigado) MenuItens.AddRange(new[] { Cmd.PilotoRumo, Cmd.PilotoAlt, Cmd.PilotoVel, Cmd.PilotoNav });
                MenuItens.Add(Cmd.Sonda);
            }
            MenuItens.Add(Cmd.Farol);
            MenuItens.Add(Cmd.LuzCabine);
            MenuItens.Add(Cmd.Motor);
            MenuItens.Add(Cmd.Marcadores);
            MenuItens.Add(Cmd.Hud);
            MenuItens.Add(Cmd.Tela);
        }

        void Acionar(Cmd cmd, Controls c)
        {
            switch (cmd)
            {
                case Cmd.Trem: c.GearDown = !c.GearDown; break;
                case Cmd.Aerofreio: speedbrakeOn = !speedbrakeOn; break;
                case Cmd.Estacionamento: c.Parking = !c.Parking; break;
                case Cmd.Piloto: ToggleAp = true; break;
                case Cmd.PilotoNav: ApModo = true; break;
                case Cmd.Sonda: ToggleProbe = true; break;
                case Cmd.Farol: ToggleLight = true; break;
                case Cmd.Motor: ToggleEngine = true; break;
                case Cmd.Marcadores: Marcadores = !Marcadores; break;
                case Cmd.Hud: HudVerde = !HudVerde; break;
                case Cmd.LuzCabine: LuzCabine = !LuzCabine; break;
                case Cmd.Tela: NextPage = true; break;
                case Cmd.Armamento: ToggleArm = true; break;
            }
        }
        public double LookYaw, LookPitch;
        public bool ThrottleLocked => hold;
        Cmd? pedido;
        public void Pedir(Cmd c) => pedido = c;
        public void SoltarPotencia() => padThr = hold = joyPotencia = false;

        int Repetir(bool menos, bool mais, bool novo, double dt)
        {
            if (menos == mais) return 0;
            int dir = mais ? 1 : -1;
            if (novo) { repTempo = 0.4; repTotal = 0; return dir; }
            repTempo -= dt; repTotal += dt;
            if (repTempo > 0) return 0;
            repTempo = 0.08;
            return dir;
        }

        static double Clamp(double x, double a, double b) => x < a ? a : x > b ? b : x;

        static double Shape(double v)
        {
            double a = Math.Abs(v);
            if (a < 0.05) return 0;
            double n = Math.Min(1, (a - 0.05) / (0.94 - 0.05));
            return Math.Sign(v) * (0.7 * n + 0.3 * n * n * n);
        }

        static double Ramp(double cur, double target, double dt, double cap = 1, double up = 1.3, double down = 3)
        {
            double rate = target == 0 ? down : up;
            return cur + Clamp(target * cap - cur, -rate * dt, rate * dt);
        }

        public void Read(Controls c, FlightState s, AircraftDef ac, double dt)
        {
            ToggleCamera = ToggleMenu = ToggleMap = Restart = NextWeapon = PrevWeapon = Fire = Flare = NextTarget = false;
            ToggleProbe = ToggleAp = ToggleLight = ToggleArm = Jettison = NextPage = ToggleEngine = false;
            ApModo = PotenciaManual = false;
            ApAlt = ApVel = ApRumo = 0;
            if (pedido.HasValue) { Acionar(pedido.Value, c); pedido = null; }
            LookYaw = LookPitch = ZoomAxis = 0;
            var mouse = Mouse.current;
            if (mouse != null && mouse.scroll.y.ReadValue() != 0) ZoomAxis = Math.Sign(mouse.scroll.y.ReadValue()) * 8;
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            bool air = !s.Contact;

            double K(bool on) => on ? 1 : 0;
            bool Seg(Acao a) => Mapeamento.Segurada(a);
            bool Ap(Acao a) => Mapeamento.Apertada(a);
            double Par(Acao menos, Acao mais) => K(Seg(mais)) - K(Seg(menos));
            kbPitch = Ramp(kbPitch, Par(Acao.Picar, Acao.Cabrar), dt, 0.85, 2.6, 5);
            kbRoll = Ramp(kbRoll, Par(Acao.RolarEsquerda, Acao.RolarDireita), dt, 0.8, 2.4, 5);
            kbYaw = Ramp(kbYaw, Par(Acao.LemeEsquerda, Acao.LemeDireita), dt, 0.8, 2.4, 5);
            double pitch = kbPitch, roll = kbRoll, yaw = kbYaw;
            double throttleD = Par(Acao.PotenciaMenos, Acao.PotenciaMais), trimD = Par(Acao.CompensarPicar, Acao.CompensarCabrar), brake = 0, aerofreio = 0;
            bool gun = false, reverse = Seg(Acao.Reverso);

            if (air) gun = Seg(Acao.Canhao); else brake = K(Seg(Acao.Canhao) || Seg(Acao.FreioRodas));
            bool enter = kb != null && kb.enterKey.isPressed;
            bool fireHeld = Seg(Acao.Atirar) || enter;
            Fire |= Ap(Acao.Atirar) || (kb != null && kb.enterKey.wasPressedThisFrame);
            Flare |= Ap(Acao.Flare);
            NextTarget |= Ap(Acao.ProximoAlvo);
            NextWeapon |= Ap(Acao.ProximaArma);
            PrevWeapon |= Ap(Acao.ArmaAnterior);
            ToggleCamera |= Ap(Acao.Camera);
            ToggleMenu |= Ap(Acao.Pausa) || (kb != null && kb.escapeKey.wasPressedThisFrame);
            ToggleMap |= Ap(Acao.Mapa);
            if (Ap(Acao.Hud)) HudVerde = !HudVerde;
            if (Ap(Acao.LuzCabine)) LuzCabine = !LuzCabine;
            Restart |= Ap(Acao.Reiniciar);
            if (Ap(Acao.Trem)) c.GearDown = !c.GearDown;
            if (Ap(Acao.Estacionamento)) c.Parking = !c.Parking;
            if (Ap(Acao.Aerofreio)) speedbrakeOn = !speedbrakeOn;
            if (Ap(Acao.FlapsMenos)) c.FlapIdx = Math.Max(0, c.FlapIdx - 1);
            if (Ap(Acao.FlapsMais)) c.FlapIdx = Math.Min(ac.FlapNotches.Length - 1, c.FlapIdx + 1);
            ToggleEngine |= Ap(Acao.Motor);
            ToggleProbe |= Ap(Acao.Sonda);
            ToggleAp |= Ap(Acao.Piloto);
            int Passo(Acao menos, Acao mais) => Repetir(Seg(menos), Seg(mais), Ap(menos) || Ap(mais), dt);
            if (Seg(Acao.ProaMenos) || Seg(Acao.ProaMais)) ApRumo = Passo(Acao.ProaMenos, Acao.ProaMais) * (repTotal > 1.5 ? 5 : 1);
            if (Seg(Acao.AltMenos) || Seg(Acao.AltMais)) ApAlt = Passo(Acao.AltMenos, Acao.AltMais);
            if (Seg(Acao.VelMenos) || Seg(Acao.VelMais)) ApVel = Passo(Acao.VelMenos, Acao.VelMais);
            ApModo |= Ap(Acao.SeguirRota);
            ToggleLight |= Ap(Acao.Farol);
            ToggleArm |= Ap(Acao.MasterArm);
            Jettison |= Ap(Acao.Alijar);
            NextPage |= Ap(Acao.Pagina);
            LookYaw = Par(Acao.OlharEsquerda, Acao.OlharDireita);
            LookPitch = Par(Acao.OlharBaixo, Acao.OlharCima);
            double zoom = Par(Acao.ZoomMenos, Acao.ZoomMais);
            if (zoom != 0) ZoomAxis = zoom;

            if (Mapeamento.Eixo(EixoVoo.Arfagem, out float jp) && Math.Abs(jp) > 0.05f) pitch = Shape(jp);
            if (Mapeamento.Eixo(EixoVoo.Rolagem, out float jr) && Math.Abs(jr) > 0.05f) roll = Shape(jr);
            if (Mapeamento.Eixo(EixoVoo.Leme, out float jy)) yaw = Clamp(yaw + Shape(jy), -1, 1);
            if (Mapeamento.Eixo(EixoVoo.Aerofreio, out float jb) && jb > 0.05f) aerofreio = jb;

            if (throttleD != 0) { padThr = joyPotencia = false; PotenciaManual = true; }
            double thr = Clamp(c.Throttle + throttleD * 0.35 * dt, 0, 1);
            // A manete e absoluta: so assume quando e movida, para nao anular o teclado nem o piloto automatico.
            if (Mapeamento.Eixo(EixoVoo.Potencia, out float jt))
            {
                joyReferencia ??= jt;
                if (Math.Abs(jt - joyReferencia.Value) > 0.02) { joyPotencia = true; PotenciaManual = true; joyReferencia = jt; }
                if (joyPotencia) thr = jt;
            }
            else joyPotencia = false;

            if (pad != null)
            {
                double px = Shape(-pad.leftStick.y.ReadValue()), rx = Shape(pad.leftStick.x.ReadValue());
                if (px != 0 || rx != 0) { pitch = px; roll = rx; }
                if (Bloqueado || MapaAberto) MenuAberto = false;
                if (pad.selectButton.wasPressedThisFrame) { selHeld = 0; selUsou = false; }
                if (pad.selectButton.isPressed) selHeld += dt;
                if (pad.selectButton.isPressed && (pad.buttonWest.wasPressedThisFrame || pad.buttonSouth.wasPressedThisFrame)) selUsou = true;
                double lx = Shape(pad.rightStick.x.ReadValue()), ly = Shape(pad.rightStick.y.ReadValue());
                // Toque curto no View abre a roda de comandos; outro toque aciona o item escolhido com o analogico direito.
                if (!MenuAberto && pad.selectButton.isPressed && Math.Abs(ly) > 0.3) selUsou = true;
                if (pad.selectButton.wasReleasedThisFrame && !selUsou && selHeld < 0.35 && !Bloqueado && !MapaAberto)
                {
                    if (!MenuAberto) { MontarMenu(ac); MenuAberto = true; MenuIdx = -1; }
                    else
                    {
                        if (MenuIdx >= 0 && MenuIdx < MenuItens.Count) Acionar(MenuItens[MenuIdx], c);
                        MenuAberto = false;
                    }
                }
                if (MenuAberto)
                {
                    if (MenuItens.Count == 0 || menuComPiloto != PilotoLigado) { MontarMenu(ac); MenuIdx = -1; }
                    double sx = pad.rightStick.x.ReadValue(), sy = pad.rightStick.y.ReadValue();
                    if (sx * sx + sy * sy > 0.36)
                    {
                        double ang = Math.Atan2(sx, sy);
                        if (ang < 0) ang += 2 * Math.PI;
                        MenuIdx = (int)Math.Round(ang / (2 * Math.PI / MenuItens.Count)) % MenuItens.Count;
                    }
                }
                else
                {
                    if (lx != 0) LookYaw = lx;
                    // Frente e tras aproximam; com View segurado o direcional olha para cima e para baixo.
                    if (ly != 0)
                    {
                        if (pad.selectButton.isPressed) LookPitch = ly;
                        else ZoomAxis = ly;
                    }
                }
                padYaw = Ramp(padYaw, pad.rightShoulder.ReadValue() - pad.leftShoulder.ReadValue(), dt, 1, 2.5, 4);
                yaw = Clamp(yaw + padYaw, -1, 1);
                double rt = pad.rightTrigger.ReadValue();
                if (rt > 0.03 || hold) padThr = true;
                if (padThr) thr = Math.Max(rt, hold ? holdVal : 0);
                if (rt > 0.15 && !hold) PotenciaManual = true;

                // View segurado serve de modificador (X arma, A alija).
                bool mod = pad.selectButton.isPressed;
                if (!pad.buttonSouth.isPressed) gatilhoLivre = true;
                if (mod || MenuAberto || Bloqueado || MapaAberto) gatilhoLivre = false;
                double lt = Clamp((pad.leftTrigger.ReadValue() - 0.05) / 0.9, 0, 1);
                aerofreio = Math.Max(aerofreio, lt);
                if (air)
                {
                    fireHeld |= gatilhoLivre && pad.buttonSouth.isPressed;
                    Fire |= gatilhoLivre && pad.buttonSouth.wasPressedThisFrame;
                }
                else
                {
                    brake = Math.Max(brake, pad.buttonEast.ReadValue());
                    // No chao o gatilho esquerdo tambem e o reverso, e a profundidade dele comanda a potencia.
                    if (ac.Engine.Reverser > 0 && lt > 0.1) { reverse = true; thr = Math.Max(thr, lt); }
                }
                if (MenuAberto)
                {
                    var item = MenuIdx >= 0 && MenuIdx < MenuItens.Count ? MenuItens[MenuIdx] : (Cmd?)null;
                    bool menos = pad.dpad.left.isPressed, mais = pad.dpad.right.isPressed;
                    bool novoToque = pad.dpad.left.wasPressedThisFrame || pad.dpad.right.wasPressedThisFrame;
                    if (item == Cmd.Compensador) trimD = K(mais) - K(menos);
                    else if (item == Cmd.PilotoRumo || item == Cmd.PilotoAlt || item == Cmd.PilotoVel)
                    {
                        if (menos || mais)
                        {
                            int passo = Repetir(menos, mais, novoToque, dt);
                            if (item == Cmd.PilotoRumo) ApRumo = passo * (repTotal > 1.5 ? 5 : 1);
                            else if (item == Cmd.PilotoAlt) ApAlt = passo;
                            else ApVel = passo;
                        }
                    }
                }
                if (mod)
                {
                    if (pad.buttonWest.wasPressedThisFrame) ToggleArm = true;
                    if (pad.buttonSouth.wasPressedThisFrame) Jettison = true;
                }
                else if (!MenuAberto)
                {
                    Flare |= pad.buttonWest.wasPressedThisFrame;
                    NextTarget |= pad.buttonNorth.wasPressedThisFrame;
                    NextWeapon |= pad.dpad.down.wasPressedThisFrame;
                    PrevWeapon |= pad.dpad.up.wasPressedThisFrame;
                    ToggleMap |= pad.dpad.left.wasPressedThisFrame;
                    if (pad.dpad.right.wasPressedThisFrame) c.FlapIdx = (c.FlapIdx + 1) % ac.FlapNotches.Length;
                }
                ToggleCamera |= pad.leftStickButton.wasPressedThisFrame;
                ToggleMenu |= pad.startButton.wasPressedThisFrame;
                if (pad.rightStickButton.wasPressedThisFrame)
                {
                    if (LookZoomed) NextPage = true;
                    else { hold = !hold; holdVal = c.Throttle; }
                }
            }

            Gun = gun; FireHeld = fireHeld;
            c.Pitch = Clamp(pitch * (Invert ? -1 : 1), -1, 1);
            c.Roll = Clamp(roll, -1, 1);
            c.Yaw = Clamp(yaw, -1, 1);
            if (c.Parking && thr > 0.25) c.Parking = false;
            c.Throttle = thr;
            c.Brake = brake;
            c.Reverse = reverse && !air && ac.Engine.Reverser > 0;
            c.Speedbrake = Math.Max(speedbrakeOn ? 1 : 0, aerofreio);
            c.Trim = Clamp(c.Trim + trimD * 0.15 * dt, -1, 1);
        }
    }
}
