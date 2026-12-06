using System;
using System.Collections.Generic;
using FABSim.Core;
using UnityEngine;
using Random = UnityEngine.Random;

namespace FABSim.Game
{
    public sealed class FabAudio : MonoBehaviour
    {
        const int Rate = 44100;
        readonly List<(SomMotor.Camada camada, AudioSource fonte, AudioLowPassFilter abafo)> motor = new List<(SomMotor.Camada, AudioSource, AudioLowPassFilter)>();
        AudioSource wind, gun, warn, lockTone, oneShot;
        SomMotor.Tipo tipo;
        float ligado = 1;
        AudioClip boom, launch, hit, click, deny, flare, blip;
        FlightController f;

        delegate float Gen(float t, float k);

        static AudioClip Make(string name, float secs, Gen g)
        {
            int n = (int)(secs * Rate);
            var d = new float[n];
            for (int i = 0; i < n; i++) d[i] = g(i / (float)Rate, i / (float)n);
            var c = AudioClip.Create(name, n, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        static float low;
        static float Noise(float cut) { low += (Random.value * 2 - 1 - low) * cut; return low; }

        AudioSource Src(AudioClip c, bool loop)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.clip = c; s.loop = loop; s.spatialBlend = 0; s.playOnAwake = false;
            return s;
        }

        void Awake()
        {
            if (System.Environment.GetEnvironmentVariable("FAB_AUTOTEST") != null) AudioListener.volume = 0;
            wind = Src(Clipe("vento", SomMotor.Vento()), true);
            gun = Src(Make("canhao", 0.5f, (t, k) => Fade(k) * (Noise(0.5f) * 0.8f * (0.5f + 0.5f * Mathf.Sign(Mathf.Sin(t * 2 * Mathf.PI * 28))))), true);
            warn = Src(Make("alerta", 0.5f, (t, k) => (k < 0.5f ? 0.25f : 0) * Mathf.Sign(Mathf.Sin(t * 2 * Mathf.PI * 1200))), true);
            lockTone = Src(Make("trava", 0.25f, (t, k) => 0.1f * Mathf.Sin(t * 2 * Mathf.PI * 1560)), true);
            oneShot = Src(null, false);
            boom = Make("boom", 2.6f, (t, k) => Noise(0.05f) * 3.2f * Mathf.Exp(-k * 5));
            launch = Make("lanc", 1.6f, (t, k) => Noise(0.3f) * 0.9f * Mathf.Exp(-k * 2.5f));
            hit = Make("impacto", 0.3f, (t, k) => Noise(0.6f) * Mathf.Exp(-k * 7));
            click = Make("clique", 0.05f, (t, k) => 0.2f * Mathf.Sin(t * 2 * Mathf.PI * 1800) * (1 - k));
            deny = Make("nega", 0.25f, (t, k) => 0.2f * Mathf.Sign(Mathf.Sin(t * 2 * Mathf.PI * 220)));
            flare = Make("flare", 0.25f, (t, k) => Noise(0.8f) * 0.5f * (1 - k));
            blip = Make("radio", 0.28f, (t, k) => Noise(0.8f) * 0.1f * (1 - k) + 0.08f * Mathf.Sin(t * 2 * Mathf.PI * 1000) * (k < 0.3f ? 1 : 0));
        }

        static float Fade(float k) => Mathf.Clamp01(Mathf.Min(k, 1 - k) * 40);

        public void Bind(FlightController fc)
        {
            f = fc;
            tipo = SomMotor.De(GameSession.AircraftId);
            foreach (SomMotor.Camada camada in Enum.GetValues(typeof(SomMotor.Camada)))
            {
                if (!SomMotor.Existe(tipo, camada)) continue;
                // Um objeto por camada: o filtro de abafamento da cabine vale para uma fonte so e nao pega os alertas.
                var go = new GameObject("Motor " + camada);
                go.transform.SetParent(transform, false);
                var fonte = go.AddComponent<AudioSource>();
                fonte.clip = Clipe(camada.ToString(), SomMotor.Gerar(tipo, camada));
                fonte.loop = true; fonte.spatialBlend = 0; fonte.volume = 0;
                motor.Add((camada, fonte, go.AddComponent<AudioLowPassFilter>()));
                fonte.Play();
            }
            wind.Play();
        }

        static AudioClip Clipe(string nome, float[] d)
        {
            var c = AudioClip.Create(nome, d.Length, 1, SomMotor.Taxa, false);
            c.SetData(d, 0);
            return c;
        }

        void Update()
        {
            if (f == null || f.S == null) return;
            var s = f.S;
            ligado = Mathf.MoveTowards(ligado, f.Ctl.EngineCut || s.Fuel <= 0 ? 0 : 1, Time.deltaTime / 3);
            double rot = SomMotor.Rotacao(tipo, s.N, ligado);
            foreach (var (camada, fonte, abafo) in motor)
            {
                SomMotor.Ajuste(tipo, camada, rot, s.Ab, out double volume, out double tom);
                fonte.volume = s.Crashed.Length > 0 ? 0 : (float)volume * (f.Cockpit ? 0.65f : 1);
                fonte.pitch = (float)tom;
                abafo.cutoffFrequency = f.Cockpit ? 3200 : 20000;
            }
            float v = (float)s.Diag.Tas;
            wind.volume = Mathf.Clamp01(v / 350) * (f.Cockpit ? 0.12f : 0.3f);
            wind.pitch = 0.7f + v / 500;
        }

        public void Warn(bool missile, bool locked, bool firing)
        {
            Toggle(warn, missile); Toggle(lockTone, locked && !missile); Toggle(gun, firing);
        }

        static void Toggle(AudioSource s, bool on) { if (on && !s.isPlaying) s.Play(); else if (!on && s.isPlaying) s.Stop(); }

        public void Boom(float vol) => oneShot.PlayOneShot(boom, vol);
        public void Launch() => oneShot.PlayOneShot(launch, 0.8f);
        public void Hit() => oneShot.PlayOneShot(hit, 0.9f);
        public void Click() => oneShot.PlayOneShot(click, 0.7f);
        public void Deny() => oneShot.PlayOneShot(deny, 0.7f);
        public void Flare() => oneShot.PlayOneShot(flare, 0.8f);
        public void RadioBlip() => oneShot.PlayOneShot(blip, 0.8f);
    }
}
