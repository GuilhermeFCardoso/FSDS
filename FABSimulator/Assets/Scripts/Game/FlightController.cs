using System;
using System.Collections.Generic;
using System.IO;
using CesiumForUnity;
using FABSim.Core;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace FABSim.Game
{
    public sealed class FlightController : MonoBehaviour
    {
        const double R2D = 180 / Math.PI, D2R = Math.PI / 180;

        public CesiumGeoreference georeference;
        public Cesium3DTileset terrain;
        public Transform model;
        public Camera cam;
        public string baseIcao = "SBAN";
        public int runwayIndex;
        public string aircraftId = "f39e";

        public AircraftDef Ac { get; private set; }
        public FlightState S { get; private set; }
        public Controls Ctl { get; } = new Controls();
        public FabInput Input { get; } = new FabInput();
        public bool Ready { get; private set; }
        public string Status { get; private set; } = "Carregando o terreno…";
        public bool Cockpit { get; private set; }
        public bool Paused { get; set; }
        public double Fps => smoothFps;
        public double? PitchOverride, ThrottleOverride, OlharOverride;
        public bool ReverseOverride;
        public void SetCockpit(bool on) { Cockpit = on; ApplyPose(); Enquadrar(); }
        public bool ProbeOut { get; set; }
        public bool AutoPilot { get; private set; }
        public Ufc Ufc { get; private set; }
        public int ApAltFt { get; private set; }
        public int ApKt { get; private set; }
        public int ApProa { get; private set; }
        public bool ApNav { get; private set; }
        public bool ApAcel { get; private set; }
        public bool TemPiloto => aircraftId != "a29";
        public bool LandingLight { get; private set; }
        public bool MasterArm { get; private set; } = true;
        public bool TemArmamento => aircraftId != "kc390";
        public float Zoom { get; set; }
        public float CameraDist { get; set; } = 1;
        public bool SemRetrovisor { get; set; }
        public AircraftRig Rig => rig;
        public FittedModel Fit => fit;
        public double VentoDe { get; private set; }
        public double VentoKt { get; private set; }
        readonly Env clima = new Env();

        void SortearVento(double kt, double rumoPista) =>
            DefinirVento(kt > 0 ? kt : UnityEngine.Random.Range(3, 11), (rumoPista + UnityEngine.Random.Range(-40f, 40f) + 360) % 360);

        public void DefinirVento(double kt, double de)
        {
            VentoKt = kt; VentoDe = de;
            double ms = kt / FlightModel.KT;
            clima.Wn = -ms * Math.Cos(de * D2R); clima.We = -ms * Math.Sin(de * D2R); clima.Sigma = 0.2 + kt * 0.05;
        }

        public void Teleport(double lat, double lon, double z, double hdg, double v)
        {
            double fuel = S.Fuel;
            S = FlightModel.SpawnAir(Ac, lat, lon, z, groundZ, hdg, v, env: clima);
            S.Fuel = fuel;
            Ctl.GearDown = false; Ctl.Parking = false;
            ApplyPose();
        }

        CesiumGlobeAnchor anchor;
        FittedModel fit;
        AircraftRig rig;
        Retrovisor retrovisor;
        Combate combate;
        Light farol, luzCabine;
        List<GameObject> luzPainel;
        double apInt, apPot, apIas, apDv, apAlfa;
        Vector3 posAnterior;
        Vector2 ancoraNuvens;
        float panYaw, olharCima;
        readonly List<BuiltRunway> runways = new List<BuiltRunway>();
        readonly HashSet<string> builtBases = new HashSet<string>();
        bool buildingBase;
        Transform flame;
        VisualEnvironment skyEnv;
        Fog skyFog;
        double skyAlt = double.MaxValue;
        double groundZ, lastHit, gmax = 1, smoothFps = 60;
        int frame;
        float camYaw, camPitch = -0.16f, lookYaw, lookPitch;
        double startLat, startLon, startHdg;

        void Awake()
        {
            aircraftId = GameSession.AircraftId;
            Ufc = new Ufc(this);
            // O Cesium avisa a cada malha de fisica; capturar a pilha de cada aviso engasga o jogo.
            Application.SetStackTraceLogType(LogType.Warning, StackTraceLogType.None);
            combate = GetComponent<Combate>();
            var missao = GameData.Missao(GameSession.MissaoId);
            if (missao != null) baseIcao = missao.base_de_saida;
            if (missao != null && missao.id == "voo-livre")
            {
                var ponto = Planejamento.OrigemPonto;
                InicioNoAr = ponto != null;
                baseIcao = ponto != null ? BaseMaisPerto(ponto) : Planejamento.Origem;
            }
            anchor = model.GetComponent<CesiumGlobeAnchor>();
            anchor.adjustOrientationForGlobeWhenMoving = false;
            anchor.detectTransformChanges = false;
            fit = ModelFit.Spawn(aircraftId == "a29" ? "A29" : aircraftId == "kc390" ? "KC390" : "F39E", model);
            if (fit != null && fit.Flame != null) flame = FlameBuilder.Build(fit.Root.transform, fit.Nozzle);
            var vol = FindFirstObjectByType<Volume>();
            if (vol != null) { vol.profile.TryGet(out skyEnv); vol.profile.TryGet(out skyFog); }
            Ac = (aircraftId == "a29" ? AircraftDb.A29() : aircraftId == "kc390" ? AircraftDb.KC390() : AircraftDb.F39E()).Prepare();
            if (fit != null) rig = AircraftRig.Build(fit, aircraftId == "a29" ? "A29" : aircraftId == "kc390" ? "KC390" : "F39E", Ac);
            if (rig != null) rig.Comando = Ctl;
            if (rig != null && rig.Espelhos.Count > 0) retrovisor = new Retrovisor(this, rig.Espelhos);
            string tokenPath = Path.Combine(Application.dataPath, "..", "cesium-ion-token.txt");
            string token = File.Exists(tokenPath) ? File.ReadAllText(tokenPath).Trim() : "";
            if (token.Length == 0) Status = "Token do Cesium não encontrado em cesium-ion-token.txt";
            terrain.ionAccessToken = token;
            foreach (var overlay in terrain.GetComponents<CesiumIonRasterOverlay>()) overlay.ionAccessToken = token;
            terrain.gameObject.SetActive(true);
            gameObject.AddComponent<PosOrigem>();
        }

        public bool InicioNoAr { get; private set; }

        static string BaseMaisPerto(Aerodromo p)
        {
            string icao = null; double melhor = double.MaxValue;
            foreach (var b in BaseDb.All)
            {
                double d = PlanoVoo.Distancia(p, new Aerodromo { Lat = b.lat, Lon = b.lon });
                if (d < melhor) { melhor = d; icao = b.icao; }
            }
            return icao;
        }

        async void Start()
        {
            var b = BaseDb.Find(baseIcao);
            var rw = b.pistas[Mathf.Clamp(runwayIndex, 0, b.pistas.Length - 1)];
            double along = 120, homeLat, homeLon;
            if (InicioNoAr)
            {
                var o = Planejamento.OrigemPonto; var d = Planejamento.DestinoAd;
                startLat = o.Lat * D2R; startLon = o.Lon * D2R;
                startHdg = PlanoVoo.Distancia(o, d) > 1000 ? Rota.Rumo(o.Lat, o.Lon, d.Lat, d.Lon) * D2R : rw.rumo_verdadeiro * D2R;
                homeLat = rw.cabeceira_a.lat * D2R; homeLon = rw.cabeceira_a.lon * D2R;
            }
            else
            {
                startLat = homeLat = rw.cabeceira_a.lat * D2R;
                startLon = homeLon = rw.cabeceira_a.lon * D2R;
                startHdg = rw.rumo_verdadeiro * D2R;
                startLat += along * Math.Cos(startHdg) / FlightModel.RE;
                startLon += along * Math.Sin(startHdg) / (FlightModel.RE * Math.Cos(startLat));
            }
            georeference.SetOriginLongitudeLatitudeHeight(startLon * R2D, startLat * R2D, b.elevacao_m);
            anchor.longitudeLatitudeHeight = new double3(startLon * R2D, startLat * R2D, InicioNoAr ? 9000 : b.elevacao_m + 100);
            anchor.rotationEastUpNorth = Quaternion.Euler(0, (float)(startHdg * R2D), 0);
            var missao = GameData.Missao(GameSession.MissaoId);
            Status = "Consultando o tempo…";
            var meteo = await Ambiente.Buscar(startLat * R2D, startLon * R2D);
            var ambiente = Ambiente.Criar(this, meteo, missao?.Noite == true, startLat * R2D, startLon * R2D, b.elevacao_m);
            if (GameSession.Clima == TipoClima.Real && meteo != null) DefinirVento(meteo.wind_speed_10m, meteo.wind_direction_10m);
            else SortearVento(missao?.clima?.vento_kt ?? 0, InicioNoAr ? startHdg * R2D : rw.rumo_verdadeiro);
            if (InicioNoAr)
            {
                Status = "Carregando o terreno…";
                anchor.Sync();
                groundZ = b.elevacao_m;
                float limite = Time.realtimeSinceStartup + 40;
                while (Time.realtimeSinceStartup < limite)
                {
                    if (Physics.Raycast(model.position + Vector3.up * 40f, Vector3.down, out RaycastHit chao, 30000f)) { groundZ = 9000 + 40 - chao.distance; break; }
                    await System.Threading.Tasks.Task.Yield();
                }
                SpawnNoAr();
            }
            else
            {
                Status = $"Preparando as pistas de {b.nome}…";
                await BuildBase(b);
                groundZ = runways.Find(r => r.Data == rw).HeightAt(along);
                Spawn();
            }
            GetComponent<Combate>()?.Begin(b, rw, homeLat, homeLon);
            Ready = true;
            Status = "";
        }

        async System.Threading.Tasks.Task BuildBase(BaseData b)
        {
            builtBases.Add(b.icao);
            var novas = new List<BuiltRunway>();
            foreach (var r in b.pistas) novas.Add(await RunwayBuilder.Build(terrain, georeference, r, b.elevacao_m));
            runways.AddRange(novas);
            bool acesas = Ambiente.Ativo != null && Ambiente.Ativo.LuzesAcesas;
            foreach (var r in novas) Balizamento.Pista(r, acesas);
            if (acesas) Balizamento.Patios(terrain, novas);
        }

        async void BuildNearbyBases()
        {
            if (buildingBase) return;
            foreach (var b in BaseDb.All)
            {
                if (builtBases.Contains(b.icao)) continue;
                double n = (b.lat * D2R - S.Lat) * FlightModel.RE, e = (b.lon * D2R - S.Lon) * FlightModel.RE * Math.Cos(S.Lat);
                if (n * n + e * e > 90000.0 * 90000.0) continue;
                buildingBase = true;
                await BuildBase(b);
                buildingBase = false;
                return;
            }
        }

        void Aviso(string texto) => combate?.Toasts.Add(texto);

        void Comandos()
        {
            if (Input.ToggleProbe)
            {
                if (aircraftId == "a29") Aviso("O A-29 não tem sonda de reabastecimento");
                else { ProbeOut = !ProbeOut; Aviso(ProbeOut ? "Sonda estendida" : "Sonda recolhida"); }
            }
            if (Input.ToggleEngine) { Ctl.EngineCut = !Ctl.EngineCut; Aviso(Ctl.EngineCut ? "Motor cortado" : "Partida do motor"); }
            if (Input.ToggleAp) AlternarPiloto();
            if (Input.ApAlt != 0 || Input.ApVel != 0 || Input.ApRumo != 0) AjustarPiloto(Input.ApAlt, Input.ApVel, Input.ApRumo);
            if (Input.ApModo) AlternarNav();
            if (Input.ToggleLight)
            {
                LandingLight = !LandingLight;
                if (farol == null) farol = CriarFarol();
                farol.gameObject.SetActive(LandingLight);
            }
            if (Input.ToggleArm && TemArmamento) { MasterArm = !MasterArm; Aviso(MasterArm ? "Armamento ARMADO" : "Armamento SEGURO"); }
            if (Input.Jettison && TemArmamento) combate?.Alijar();
        }

        public void AlternarPiloto()
        {
            if (!TemPiloto) { Aviso("Piloto automático indisponível no A-29"); return; }
            if (S.Contact) { Aviso("Piloto automático só em voo"); return; }
            if (AutoPilot) { DesligarPiloto("A/P desligado"); return; }
            AutoPilot = true;
            FlightModel.Euler(S.Q, out _, out _, out double psi);
            ApProa = Proa(psi * R2D);
            ApAltFt = (int)Math.Round(S.Z * FlightModel.FT / 100) * 100;
            ApKt = (int)Math.Round(S.Diag.Ias / 5) * 5;
            ApNav = Rota.Atual != null;
            LigarAcelerador();
            apInt = 0;
            apAlfa = Cm.Clamp(S.Diag.Alpha, -0.1, 0.25);
            Aviso(ApNav ? "A/P ligado: seguindo a rota" : "A/P ligado: proa, altitude e velocidade");
        }

        static int Proa(double graus) => ((int)Math.Round(graus) % 360 + 360) % 360;

        void LigarAcelerador()
        {
            ApAcel = true;
            apPot = Ctl.Throttle;
            apIas = S.Diag.Ias;
            apDv = 0;
            Input.SoltarPotencia();
        }

        void DesligarPiloto(string aviso)
        {
            AutoPilot = false;
            Aviso(aviso);
        }

        public void AjustarPiloto(int alt, int vel, int proa)
        {
            if (!AutoPilot) { Aviso("Ligue o piloto automático para ajustar"); return; }
            if (alt != 0) ApAltFt = Mathf.Clamp(ApAltFt + alt * 500, 500, aircraftId == "kc390" ? 36000 : 52000);
            if (vel != 0)
            {
                ApKt = Mathf.Clamp(ApKt + vel * 5, aircraftId == "kc390" ? 130 : 150, aircraftId == "kc390" ? 350 : 700);
                if (!ApAcel) LigarAcelerador();
            }
            if (proa != 0) { ApProa = Proa(ApProa + proa); ApNav = false; }
        }

        public bool DefinirPiloto(int proa, int altFt, int kt)
        {
            if (!AutoPilot) { Aviso("Ligue o piloto automático (MEN) antes"); return false; }
            bool civil = aircraftId == "kc390";
            if (proa >= 0) { ApProa = Proa(proa); ApNav = false; }
            if (altFt >= 0) ApAltFt = Mathf.Clamp(altFt, 500, civil ? 36000 : 52000);
            if (kt >= 0)
            {
                ApKt = Mathf.Clamp(kt, civil ? 130 : 150, civil ? 350 : 700);
                if (!ApAcel) LigarAcelerador();
            }
            return true;
        }

        public void AlternarNav()
        {
            if (!AutoPilot) { Aviso("Ligue o piloto automático para ajustar"); return; }
            if (!ApNav && Rota.Atual == null) { Aviso("Sem rota ativa para seguir"); return; }
            ApNav = !ApNav;
        }

        Light CriarFarol()
        {
            var go = new GameObject("Farol");
            go.transform.SetParent(model, false);
            // A frente do nariz: atras disso o cone alcanca a propria cabine e estoura a imagem.
            go.transform.localPosition = new Vector3(0, -0.4f, (fit != null ? fit.Nariz : (float)Ac.B * 0.6f) + 0.3f);
            go.transform.localRotation = Quaternion.Euler(4, 0, 0);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            go.AddComponent<HDAdditionalLightData>();
            l.spotAngle = 28;
            l.range = 1500;
            l.lightUnit = LightUnit.Lumen;
            l.intensity = 30000;
            return l;
        }

        // Painel e luz da cabine sao independentes: a luz pode ser desligada e o painel continua aceso.
        void Iluminacao()
        {
            bool noite = Cockpit && Ambiente.Ativo != null && Ambiente.Ativo.LuzesAcesas;
            if (noite && luzPainel == null && rig != null)
                luzPainel = LuzPainel.Criar(model, rig.PainelPara(fit.EyeLocal), aircraftId == "kc390" ? 2.2f : 1);
            if (luzPainel != null) foreach (var peca in luzPainel) peca.SetActive(noite);

            bool acesa = noite && Input.LuzCabine;
            if (luzCabine == null)
            {
                if (!acesa) return;
                Vector3 olho = fit != null ? fit.EyeLocal : new Vector3(0, 0.84f, 3.0f);
                Vector3 painel = rig != null ? rig.PainelPara(olho) : olho + new Vector3(0, -0.45f, 0.8f);
                var go = new GameObject("LuzCabine");
                go.transform.SetParent(model, false);
                // Foco voltado para baixo: luz para todos os lados estoura a moldura clara do canopy.
                // No KC-390 o foco fica abaixo e a frente do visor, para nao embacar o vidro.
                bool cargueiro = aircraftId == "kc390";
                Vector3 pos = cargueiro ? Vector3.Lerp(olho, painel, 0.65f) : Vector3.Lerp(olho, painel, 0.45f) + new Vector3(0, 0.15f, 0);
                go.transform.localPosition = pos;
                go.transform.localRotation = Quaternion.LookRotation(painel + new Vector3(0, -0.18f, 0) - pos);
                luzCabine = go.AddComponent<Light>();
                luzCabine.type = LightType.Spot;
                var hd = go.AddComponent<HDAdditionalLightData>();
                hd.affectsVolumetric = false;
                luzCabine.spotAngle = cargueiro ? 140 : 110;
                luzCabine.innerSpotAngle = 45;
                luzCabine.range = 2.5f;
                luzCabine.color = new Color(1f, 0.86f, 0.68f);
                luzCabine.lightUnit = LightUnit.Lumen;
                float alcance = Vector3.Distance(pos, painel) / 0.7f;
                luzCabine.intensity = (aircraftId == "a29" ? 2 : 4) * alcance * alcance;
            }
            luzCabine.gameObject.SetActive(acesa);
        }

        void PilotoAutomatico()
        {
            if (Math.Abs(Ctl.Pitch) > 0.25 || Math.Abs(Ctl.Roll) > 0.25 || S.Contact) { DesligarPiloto("A/P desligado pelo manche"); return; }
            FlightModel.Euler(S.Q, out double phi, out double theta, out double psi);
            double dt = Math.Max(Time.unscaledDeltaTime, 1e-3);
            var wp = ApNav ? Rota.Atual : null;
            if (wp != null) ApProa = Proa(Rota.Rumo(S.Lat * R2D, S.Lon * R2D, wp.Lat, wp.Lon));
            else ApNav = false;
            double phiCmd = Cm.Clamp(Math.IEEERemainder(ApProa * D2R - psi, 2 * Math.PI) * 1.4, -0.5, 0.5);
            Ctl.Roll = Cm.Clamp((phiCmd - phi) * 1.5 - S.W.X * 0.4, -0.6, 0.6);
            double razao = aircraftId == "f39e" ? 30 : 12;
            double vs = Cm.Clamp((ApAltFt / FlightModel.FT - S.Z) * 0.25, -razao, razao);
            // A atitude pedida e a rampa somada ao angulo de ataque; filtrado devagar para nao realimentar a oscilacao.
            apAlfa += (Cm.Clamp(S.Diag.Alpha, -0.1, 0.25) - apAlfa) * (1 - Math.Exp(-dt / 10));
            double thetaCmd = Math.Asin(Cm.Clamp(vs / Math.Max(S.Diag.Tas / FlightModel.KT, 60), -0.25, 0.25)) + apAlfa * Math.Cos(phi);
            // O integral vence a pouca resposta do manche em avioes sem controle fly-by-wire e em curva.
            apInt = Cm.Clamp(apInt + (thetaCmd - theta) * dt * 1.5, -0.6, 0.6);
            Ctl.Pitch = Cm.Clamp((thetaCmd - theta) * 4 + apInt - S.W.Y * 1.2, -0.8, 0.8);

            if (!ApAcel) return;
            if (Input.PotenciaManual) { ApAcel = false; Aviso("Aceleração manual: ajuste a velocidade para religar"); return; }
            apDv += ((S.Diag.Ias - apIas) / dt - apDv) * (1 - Math.Exp(-dt * 3));
            apIas = S.Diag.Ias;
            double erro = ApKt - S.Diag.Ias;
            apPot = Cm.Clamp(apPot + erro * 0.004 * dt, 0, 1);
            Ctl.Throttle = Cm.Clamp(apPot + erro * 0.025 - apDv * 0.05, 0, 1);
            Ctl.Parking = false;
        }

        // As nuvens do HDRP sao presas a origem da Unity: quando o Cesium a reposiciona, o centro do planeta
        // acompanha o deslocamento para o ceu nao saltar. Longe demais o planeta inclinaria, entao recomeca.
        bool AcompanharOrigem()
        {
            Vector3 salto = model.position - posAnterior;
            posAnterior = model.position;
            if (salto.magnitude < 900) return false;
            ancoraNuvens += new Vector2(salto.x, salto.z);
            if (ancoraNuvens.magnitude > 40000) ancoraNuvens = Vector2.zero;
            return true;
        }

        void UpdateSky()
        {
            bool saltou = AcompanharOrigem();
            if (skyEnv == null || (!saltou && Math.Abs(S.Z - skyAlt) < 25)) return;
            skyAlt = S.Z;
            float raio = skyEnv.planetRadius.value;
            float seaWorld = (float)(model.position.y - S.Z) + ancoraNuvens.sqrMagnitude / (2000f * raio);
            skyEnv.centerMode.Override(VisualEnvironment.PlanetMode.Manual);
            skyEnv.planetCenter.Override(new Vector3(ancoraNuvens.x / 1000f, -raio + seaWorld / 1000f, ancoraNuvens.y / 1000f));
            if (skyFog != null) { skyFog.baseHeight.Override(seaWorld); skyFog.maximumHeight.Override(seaWorld + (Ambiente.Ativo?.TopoNeblina ?? 6000f)); }
        }

        void Spawn()
        {
            S = FlightModel.SpawnGround(Ac, startLat, startLon, groundZ, startHdg, 0.6, clima);
            Ctl.Throttle = 0; Ctl.GearDown = true; Ctl.FlapIdx = Math.Min(1, Ac.FlapNotches.Length - 1); Ctl.Parking = true; Ctl.Trim = 0;
            S.Flaps = Ac.FlapNotches[Ctl.FlapIdx];
            gmax = 1;
            camYaw = (float)startHdg;
            ApplyPose();
        }

        void SpawnNoAr()
        {
            var cruzeiro = Planejamento.Desempenho;
            double z = Math.Max(groundZ + 1800, 2500);
            S = FlightModel.SpawnAir(Ac, startLat, startLon, z, groundZ, startHdg, cruzeiro.Velocidade * 0.8, 0.6, clima);
            Ctl.Throttle = 0.7; Ctl.GearDown = false; Ctl.FlapIdx = 0; Ctl.Parking = false; Ctl.Trim = 0;
            S.Flaps = Ac.FlapNotches[0];
            gmax = 1;
            camYaw = (float)startHdg;
            ApplyPose();
        }

        void UpdateGround(float dt)
        {
            foreach (var r in runways) if (r.TryHeight(S.Lat, S.Lon, out double rh)) { groundZ = rh; return; }
            double agl = S.Diag.Agl;
            if (agl < 600 || frame % 8 == 0)
            {
                Vector3 from = model.position + Vector3.up * 40f;
                if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, 40000f))
                {
                    double target = S.Z + 40 - hit.distance;
                    groundZ = Math.Abs(target - groundZ) > 2 ? target : groundZ + (target - groundZ) * 0.35;
                    lastHit = hit.distance;
                }
            }
        }

        void Update()
        {
            if (!Ready) return;
            frame++;
            double dt = Math.Min(Time.unscaledDeltaTime, 0.5);
            smoothFps += (1 / Math.Max(dt, 1e-3) - smoothFps) * 0.1;
            bool gearCmd = Ctl.GearDown; int flapCmd = Ctl.FlapIdx;
            Input.Bloqueado = Paused;
            Input.PilotoLigado = AutoPilot;
            Input.Read(Ctl, S, Ac, dt);
            if (Paused) { Ctl.GearDown = gearCmd; Ctl.FlapIdx = flapCmd; }
            else Comandos();
            Input.LookZoomed = Cockpit && Zoom > 0.03f;
            if (ThrottleOverride.HasValue) { Ctl.Throttle = ThrottleOverride.Value; Ctl.Parking = false; }
            if (PitchOverride.HasValue) Ctl.Pitch = PitchOverride.Value;
            if (ReverseOverride) Ctl.Reverse = true;
            if (Input.ToggleCamera) Cockpit = !Cockpit;
            if (frame % 240 == 0) BuildNearbyBases();
            if (Paused) return;
            if (S.Crashed.Length == 0)
            {
                if (AutoPilot) PilotoAutomatico();
                if (Ac.Engine.Afterburner && !S.Contact && Ctl.FlapIdx > 0 && S.Diag.Mach > 0.55) { Ctl.FlapIdx = 0; Aviso("Flaps recolhidos: acima de Mach 0,55"); }
                UpdateGround((float)dt);
                int n = Math.Min(60, Math.Max(1, (int)Math.Ceiling(dt * 120)));
                double h = dt / n;
                for (int i = 0; i < n; i++) FlightModel.Step(S, Ac, Ctl, h, groundZ);
            }
            gmax = Math.Max(gmax, S.Diag.Nz);
            ApplyPose();
            rig?.Apply(S, (float)dt);
        }

        void ApplyPose()
        {
            anchor.longitudeLatitudeHeight = new double3(S.Lon * R2D, S.Lat * R2D, S.Z);
            var R = Mat3.From(S.Q);
            V3 f = R.Mul(new V3(1, 0, 0)), d = R.Mul(new V3(0, 0, 1));
            var fwd = new Vector3((float)f.Y, (float)-f.Z, (float)f.X);
            var up = new Vector3((float)-d.Y, (float)d.Z, (float)-d.X);
            anchor.rotationEastUpNorth = Quaternion.LookRotation(fwd, up);
            anchor.Sync();
            if (flame != null)
            {
                bool on = S.Ab > 0.05 && !Cockpit;
                flame.gameObject.SetActive(on);
                if (on) flame.localScale = new Vector3(1, 1, (float)(0.45 + 0.55 * S.Ab) * UnityEngine.Random.Range(0.93f, 1.07f));
            }
        }

        public void Enquadrar()
        {
            if (!Ready || cam == null) return;
            UpdateSky();
            Iluminacao();
            rig?.Vista(Cockpit);
            retrovisor?.Atualizar(Cockpit && Zoom < 0.6f && !SemRetrovisor);
            // Nos cacas o assento e os consoles ficam a poucos centimetros do olho; no KC-390 um corte curto tapa a vista.
            bool apertada = aircraftId != "kc390";
            cam.nearClipPlane = Cockpit && apertada ? 0.03f : 0.3f;
            float dt = Time.unscaledDeltaTime;
            FlightModel.Euler(S.Q, out _, out double theta, out double psi);
            lookYaw = Mathf.Lerp(lookYaw, (float)(OlharOverride ?? Input.LookYaw) * 2.3f, 1 - Mathf.Exp(-dt * 8));
            lookPitch = Mathf.Lerp(lookPitch, (float)Input.LookPitch * 0.9f, 1 - Mathf.Exp(-dt * 8));
            if (Cockpit)
            {
                // Direcional direito: frente aproxima dos instrumentos, tras afasta e depois olha para cima.
                float sy = (float)(Input.ZoomAxis + Input.LookPitch), sx = (float)Input.LookYaw;
                Zoom = Mathf.Clamp01(Zoom + sy * dt * 0.9f);
                olharCima = Mathf.MoveTowards(olharCima, sy < 0 && Zoom <= 0 ? -sy : 0, dt * 2.5f);
                panYaw = Zoom > 0.03f ? Mathf.Clamp(panYaw + sx * dt * 0.5f, -0.55f, 0.55f) : 0;
                float yawLivre = Zoom > 0.03f ? 0 : lookYaw;
                Vector3 eye = fit != null ? fit.EyeLocal : new Vector3(0, 0.84f, 3.0f);
                Vector3 painel = rig != null ? rig.PainelPara(eye) : eye + new Vector3(0, -0.45f, 0.8f);
                Vector3 toPanel = painel - eye;
                float aoPainel = Zoom * (1 - Mathf.SmoothStep(0.3f, 0.7f, Mathf.Abs(yawLivre)));
                var olhar = Quaternion.Euler(-olharCima * 40, yawLivre * Mathf.Rad2Deg, 0);
                var instrumentos = Quaternion.LookRotation(toPanel) * Quaternion.Euler(0, panYaw * Mathf.Rad2Deg, 0);
                cam.fieldOfView = Mathf.Lerp(68, 38, Zoom);
                // Ao olhar por cima do ombro o piloto tira a cabeca do encosto, para o lado e para a frente.
                float giro = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.7f, 1.9f, Mathf.Abs(yawLivre))) * (apertada ? 1 : 0);
                var pescoco = new Vector3(Mathf.Sign(yawLivre) * 0.17f, 0.05f, 0.15f) * giro;
                cam.transform.position = model.TransformPoint(eye + toPanel * (0.3f * aoPainel) + pescoco);
                cam.transform.rotation = model.rotation * Quaternion.Slerp(olhar, instrumentos, aoPainel);
                return;
            }
            cam.fieldOfView = 50;
            if (!Paused) CameraDist = Mathf.Clamp(CameraDist * Mathf.Exp(-(float)Input.ZoomAxis * dt * 1.2f), 0.45f, 5f);
            float dh = Mathf.DeltaAngle(camYaw * Mathf.Rad2Deg, (float)(psi * R2D)) * Mathf.Deg2Rad;
            camYaw += dh * (1 - Mathf.Exp(-4 * dt));
            camPitch += (-0.16f + (float)theta * 0.45f - camPitch) * (1 - Mathf.Exp(-3 * dt));
            float y = camYaw + lookYaw, p = camPitch - lookPitch * 0.6f, dist = (float)(Ac.B * 2.6) * CameraDist;
            var dir = new Vector3(Mathf.Sin(y) * Mathf.Cos(p), Mathf.Sin(p), Mathf.Cos(y) * Mathf.Cos(p));
            cam.transform.position = model.position - dir * dist;
            cam.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
        }
    }

    // A camera e o ceu sao posicionados depois que o Cesium reposiciona a origem (LateUpdate de ordem 0);
    // antes disso, um quadro saia desenhado a 2 km do aviao.
    [DefaultExecutionOrder(5)]
    public sealed class PosOrigem : MonoBehaviour
    {
        FlightController voo;
        void Awake() => voo = GetComponent<FlightController>();
        void LateUpdate() => voo.Enquadrar();
    }

    public static class FlameBuilder
    {
        public static Transform Build(Transform parent, Vector3 nozzle)
        {
            var go = new GameObject("Chama");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = nozzle;
            var tex = new Texture2D(4, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++)
            {
                float k = y / 63f, a = Mathf.Pow(1 - k, 1.6f);
                for (int x = 0; x < 4; x++) tex.SetPixel(x, y, new Color(1, 1 - k * 0.35f, 1 - k * 0.8f, a));
            }
            tex.Apply();
            var mat = new Material(Resources.Load<Material>("FabChama"));
            mat.SetTexture("_UnlitColorMap", tex);
            mat.SetColor("_UnlitColor", new Color(3.2f, 1.7f, 0.7f, 1));
            Cone(go.transform, mat, 0.36f, 5.5f);
            Cone(go.transform, mat, 0.22f, 3.2f);
            return go.transform;
        }

        static void Cone(Transform parent, Material mat, float radius, float length)
        {
            const int Seg = 16, Rings = 8;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int r = 0; r <= Rings; r++)
            {
                float k = r / (float)Rings, rad = radius * (1 - k * k) * (1 + 0.25f * Mathf.Sin(k * 18));
                for (int i = 0; i <= Seg; i++)
                {
                    float a = i * Mathf.PI * 2 / Seg;
                    v.Add(new Vector3(Mathf.Cos(a) * rad, Mathf.Sin(a) * rad, -k * length));
                    uv.Add(new Vector2(i / (float)Seg, k));
                }
            }
            for (int r = 0; r < Rings; r++)
                for (int i = 0; i < Seg; i++)
                {
                    int a = r * (Seg + 1) + i, b = a + Seg + 1;
                    t.Add(a); t.Add(b); t.Add(a + 1); t.Add(a + 1); t.Add(b); t.Add(b + 1);
                }
            var m = new Mesh { name = "Chama" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds();
            var go = new GameObject("Cone");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
