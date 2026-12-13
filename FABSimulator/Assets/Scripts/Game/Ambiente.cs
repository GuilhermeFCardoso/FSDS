using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace FABSim.Game
{
    public enum Horario { Atual, Dia, Noite }
    public enum TipoClima { Real, Limpo, Nublado, Chuva }

    [Serializable]
    public class Meteo
    {
        public double temperature_2m, dew_point_2m, precipitation, cloud_cover, visibility, wind_speed_10m, wind_direction_10m;
        public int weather_code;
        public bool Chovendo => precipitation > 0.05 || (weather_code >= 51 && weather_code <= 67) || weather_code >= 80;
        public double BaseNuvemAgl => Math.Max(350, Math.Min(3500, 125 * (temperature_2m - dew_point_2m)));
    }

    // Hora, sol, nuvens, neblina e chuva do voo.
    public sealed class Ambiente : MonoBehaviour
    {
        [Serializable] class Resposta { public Meteo current; }
        const float Caixa = 70;
        const int Gotas = 5000;

        public static Ambiente Ativo { get; private set; }
        public bool Noite { get; private set; }
        public bool LuzesAcesas => Noite || Entardecer || Meteo.visibility < 5000;
        bool Entardecer;
        public Meteo Meteo { get; private set; } = new Meteo();
        public float Visibilidade => (float)Meteo.visibility;
        public float TopoNeblina => Meteo.visibility < 15000 ? (float)Math.Max(600, Meteo.BaseNuvemAgl) : 6000;

        FlightController f;
        VolumetricClouds nuvens;
        Fog neblina;
        Material chuva;
        GameObject gotas;
        Vector3 desloc;
        double latMeteo, lonMeteo;
        float proxima;
        double baseNuvem;

        public static async Task<Meteo> Buscar(double lat, double lon)
        {
            var t = GameSession.Clima;
            if (t != TipoClima.Real)
                return new Meteo
                {
                    temperature_2m = 26, dew_point_2m = t == TipoClima.Limpo ? 8 : 18, cloud_cover = t == TipoClima.Limpo ? 0 : 95,
                    precipitation = t == TipoClima.Chuva ? 2 : 0, weather_code = t == TipoClima.Chuva ? 63 : 0, visibility = t == TipoClima.Chuva ? 7000 : 40000,
                };
            var url = Rede.Url($"https://api.open-meteo.com/v1/forecast?latitude={lat:0.00}&longitude={lon:0.00}&current=temperature_2m,dew_point_2m,precipitation,cloud_cover,visibility,weather_code,wind_speed_10m,wind_direction_10m&wind_speed_unit=kn");
            var texto = await Rede.Texto(UnityWebRequest.Get(url), 8);
            var m = texto == null ? null : JsonUtility.FromJson<Resposta>(texto)?.current;
            if (m != null && m.visibility <= 0) m.visibility = 40000;
            return m;
        }

        public static Ambiente Criar(FlightController f, Meteo meteo, bool forcarNoite, double lat, double lon, double elevacao)
        {
            var a = Ativo = f.gameObject.AddComponent<Ambiente>();
            a.f = f;
            var perfil = FindFirstObjectByType<Volume>()?.profile;
            if (perfil != null) { perfil.TryGet(out a.nuvens); perfil.TryGet(out a.neblina); }
            a.Sol(forcarNoite, lat, lon, perfil);
            a.latMeteo = lat; a.lonMeteo = lon; a.proxima = Time.unscaledTime + 120;
            a.baseNuvem = elevacao;
            a.Aplicar(meteo ?? new Meteo { visibility = 40000, temperature_2m = 25, dew_point_2m = 12, cloud_cover = 30 }, elevacao);
            if (a.Noite || a.Entardecer) f.gameObject.AddComponent<Cidades>();
            return a;
        }

        // Posicao do sol pelas formulas simplificadas do Almanaque Astronomico.
        static (double azimute, double elevacao) Posicao(DateTime utc, double lat, double lon)
        {
            const double D2R = Math.PI / 180;
            double d = (utc - new DateTime(2000, 1, 1, 12, 0, 0, DateTimeKind.Utc)).TotalDays;
            double g = (357.529 + 0.98560028 * d) * D2R, q = 280.459 + 0.98564736 * d;
            double l = (q + 1.915 * Math.Sin(g) + 0.020 * Math.Sin(2 * g)) * D2R, e = (23.439 - 0.00000036 * d) * D2R;
            double ra = Math.Atan2(Math.Cos(e) * Math.Sin(l), Math.Cos(l)), dec = Math.Asin(Math.Sin(e) * Math.Sin(l));
            double h = ((18.697374558 + 24.06570982441908 * d) % 24 * 15 + lon) * D2R - ra, p = lat * D2R;
            double el = Math.Asin(Math.Sin(p) * Math.Sin(dec) + Math.Cos(p) * Math.Cos(dec) * Math.Cos(h));
            double az = Math.Atan2(-Math.Sin(h) * Math.Cos(dec), Math.Sin(dec) * Math.Cos(p) - Math.Cos(dec) * Math.Cos(h) * Math.Sin(p));
            return (az, el / D2R);
        }

        void Sol(bool forcarNoite, double lat, double lon, VolumeProfile perfil)
        {
            if (!forcarNoite && GameSession.Horario == Horario.Dia) return;
            var sol = GameObject.Find("Sol")?.GetComponent<Light>();
            if (sol == null) return;
            var (az, el) = Posicao(DateTime.UtcNow, lat, lon);
            Noite = forcarNoite || GameSession.Horario == Horario.Noite || el < -4;
            if (!Noite)
            {
                Entardecer = el < 6;
                float e = (float)Math.Max(el, 1.5) * Mathf.Deg2Rad;
                var paraOSol = new Vector3(Mathf.Cos(e) * Mathf.Sin((float)az), Mathf.Sin(e), Mathf.Cos(e) * Mathf.Cos((float)az));
                sol.transform.rotation = Quaternion.LookRotation(-paraOSol);
                return;
            }
            sol.transform.rotation = Quaternion.Euler(38, 210, 0);
            sol.color = new Color(0.62f, 0.72f, 1f);
            sol.intensity = 0.6f;
            if (perfil == null) return;
            if (!perfil.TryGet(out Exposure exp)) exp = perfil.Add<Exposure>(true);
            exp.mode.Override(ExposureMode.Fixed);
            exp.fixedExposure.Override(-1.6f);
        }

        void Aplicar(Meteo m, double elevacao)
        {
            Meteo = m;
            Shader.SetGlobalFloat("_FabVisibilidade", (float)m.visibility);
            double cobertura = m.Chovendo ? Math.Max(m.cloud_cover, 85) : m.cloud_cover;
            baseNuvem = elevacao + m.BaseNuvemAgl;
            if (nuvens != null)
            {
                nuvens.enable.Override(cobertura >= 8);
                nuvens.cloudPreset = m.weather_code >= 95 ? VolumetricClouds.CloudPresets.Stormy
                    : cobertura >= 75 ? VolumetricClouds.CloudPresets.Overcast
                    : cobertura >= 40 ? VolumetricClouds.CloudPresets.Cloudy : VolumetricClouds.CloudPresets.Sparse;
                nuvens.bottomAltitude.Override((float)baseNuvem);
                nuvens.altitudeRange.Override(m.weather_code >= 95 ? 6000 : 2200);
            }
            neblina?.meanFreePath.Override(m.visibility >= 20000 ? 60000 : Mathf.Max(400, (float)m.visibility * 1.2f));
            if (m.Chovendo && gotas == null) CriarChuva();
            gotas?.SetActive(m.Chovendo);
            Debug.Log($"[Ambiente] noite {Noite} nuvens {m.cloud_cover:0}% chuva {m.precipitation:0.0} mm codigo {m.weather_code} visibilidade {m.visibility / 1000:0} km base {m.BaseNuvemAgl:0} m vento {m.wind_direction_10m:000}/{m.wind_speed_10m:0}");
        }

        void CriarChuva()
        {
            var verts = new Vector3[Gotas * 4];
            var uvs = new Vector2[Gotas * 4];
            var tris = new int[Gotas * 6];
            var rnd = new System.Random(7);
            for (int i = 0; i < Gotas; i++)
            {
                var p = new Vector3((float)rnd.NextDouble(), (float)rnd.NextDouble(), (float)rnd.NextDouble());
                for (int k = 0; k < 4; k++) { verts[i * 4 + k] = p; uvs[i * 4 + k] = new Vector2(k % 2 * 2 - 1, k / 2); }
                int v = i * 4, t = i * 6;
                tris[t] = v; tris[t + 1] = v + 2; tris[t + 2] = v + 1; tris[t + 3] = v + 1; tris[t + 4] = v + 2; tris[t + 5] = v + 3;
            }
            var mesh = new Mesh { indexFormat = IndexFormat.UInt32, vertices = verts, uv = uvs, triangles = tris, bounds = new Bounds(Vector3.zero, Vector3.one * 1e7f) };
            chuva = new Material(Resources.Load<Shader>("FabChuva"));
            gotas = new GameObject("Chuva");
            gotas.AddComponent<MeshFilter>().sharedMesh = mesh;
            gotas.AddComponent<MeshRenderer>().sharedMaterial = chuva;
        }

        void Update()
        {
            if (!f.Ready) return;
            var s = f.S;
            if (gotas != null && gotas.activeSelf)
            {
                // As gotas vem ao encontro do aviao: a velocidade delas e medida em relacao a camera.
                var vel = new Vector3(-(float)s.V.Y, (float)s.V.Z - 9, -(float)s.V.X);
                float dt = f.Paused ? 0 : Time.deltaTime;
                desloc += vel * dt / Caixa;
                desloc = new Vector3(desloc.x - Mathf.Floor(desloc.x), desloc.y - Mathf.Floor(desloc.y), desloc.z - Mathf.Floor(desloc.z));
                chuva.SetVector("_Desloc", desloc);
                chuva.SetVector("_Rastro", Vector3.ClampMagnitude(vel * 0.025f, 4));
                chuva.SetFloat("_Caixa", Caixa);
                float forca = s.Z > baseNuvem + 300 ? 0 : Noite ? 0.07f : 0.28f;
                chuva.SetFloat("_Forca", forca);
            }
            if (GameSession.Clima != TipoClima.Real || Time.unscaledTime < proxima) return;
            double lat = s.Lat * 180 / Math.PI, lon = s.Lon * 180 / Math.PI;
            bool longe = Rota.Dist(latMeteo, lonMeteo, lat, lon) > 40000;
            proxima = Time.unscaledTime + 30;
            if (!longe && Time.unscaledTime < ultima + 600) return;
            latMeteo = lat; lonMeteo = lon; ultima = Time.unscaledTime;
            Atualizar(lat, lon, s.Z - s.Diag.Agl);
        }

        float ultima;

        async void Atualizar(double lat, double lon, double elevacao)
        {
            var m = await Buscar(lat, lon);
            if (m == null || this == null) return;
            Aplicar(m, elevacao);
            f.DefinirVento(m.wind_speed_10m, m.wind_direction_10m);
        }

        void OnDestroy()
        {
            if (gotas != null) Destroy(gotas);
            if (Ativo == this) Ativo = null;
        }
    }
}
