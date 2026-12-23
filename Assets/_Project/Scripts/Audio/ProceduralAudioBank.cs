using System;
using UnityEngine;

namespace FactoryTycoon.Audio
{
    /// <summary>
    /// Zero-dependency procedural PCM synthesizer generating clean, pleasant industrial-tycoon SFX,
    /// subtle factory machinery hum, and a calm lo-fi chord progression music loop at runtime.
    /// </summary>
    public static class ProceduralAudioBank
    {
        public const int SampleRate = 44100;

        public static AudioClip CreateSfxClip(SoundEffectId id)
        {
            return id switch
            {
                SoundEffectId.UiClick => SynthesizeUiClick(),
                SoundEffectId.BuildPlace => SynthesizeBuildPlace(),
                SoundEffectId.BuildComplete => SynthesizeArpeggio("SFX_BuildComplete", new[] { 523.25f, 659.25f, 783.99f }, 0.085f, 0.24f, 0.36f),
                SoundEffectId.CashRegister => SynthesizeArpeggio("SFX_CashRegister", new[] { 1318.5f, 1975.5f }, 0.065f, 0.22f, 0.30f),
                SoundEffectId.ContractSigned => SynthesizeArpeggio("SFX_ContractSigned", new[] { 440f, 554.37f, 659.25f }, 0.065f, 0.20f, 0.32f),
                SoundEffectId.ResearchComplete => SynthesizeArpeggio("SFX_ResearchComplete", new[] { 523.25f, 783.99f, 987.77f, 1046.5f }, 0.075f, 0.30f, 0.32f),
                SoundEffectId.MilestoneFanfare => SynthesizeChordSwell("SFX_MilestoneFanfare", new[] { 261.63f, 329.63f, 392.00f, 523.25f, 659.25f }, 0.90f, 0.35f),
                SoundEffectId.WarningAlert => SynthesizeDoubleBeep("SFX_WarningAlert", 740f, 620f, 0.11f, 0.06f, 0.34f),
                SoundEffectId.StrikeAlarm => SynthesizeStrikeKlaxon(),
                SoundEffectId.ErrorBuzz => SynthesizeDoubleBeep("SFX_ErrorBuzz", 190f, 155f, 0.09f, 0.04f, 0.34f),
                _ => SynthesizeUiClick()
            };
        }

        public static AudioClip CreateFactoryHumLoop()
        {
            float duration = 4.0f;
            int count = (int)(SampleRate * duration);
            float[] data = new float[count];
            var rng = new System.Random(101);
            float lp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                // Seamless integer-cycle frequencies over 4.0s (multiples of 0.25 Hz)
                float baseHum = Mathf.Sin(2f * Mathf.PI * 55f * t) * 0.26f
                              + Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.14f
                              + Mathf.Sin(2f * Mathf.PI * 165f * t) * 0.06f;

                // Gentle rhythmic conveyor pulse (2 Hz -> 8 cycles in 4s)
                float pulse = 0.78f + 0.22f * Mathf.Sin(2f * Mathf.PI * 2.0f * t);

                // Soft filtered air/machinery hiss
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.035f * (white - lp);

                data[i] = Mathf.Clamp((baseHum * pulse + lp * 0.22f) * 0.45f, -0.95f, 0.95f);
            }

            return BuildClip("Loop_FactoryHum", data);
        }

        public static AudioClip CreateAmbientMusicLoop()
        {
            // Calm 16-second 4-bar tycoon electric-piano pad progression: Cadd9 -> Am7 -> Fmaj7 -> G6
            float barDur = 4.0f;
            float totalDur = barDur * 4f;
            int count = (int)(SampleRate * totalDur);
            float[] data = new float[count];

            float[][] chords =
            {
                new[] { 130.81f, 196.00f, 246.94f, 293.66f, 329.63f }, // Cadd9
                new[] { 110.00f, 164.81f, 196.00f, 261.63f, 329.63f }, // Am7
                new[] {  87.31f, 130.81f, 174.61f, 220.00f, 329.63f }, // Fmaj7
                new[] {  98.00f, 146.83f, 196.00f, 246.94f, 329.63f }  // G6
            };

            float[] melody = { 523.25f, 659.25f, 587.33f, 493.88f, 440.00f, 523.25f, 659.25f, 587.33f };

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                int bar = Mathf.Clamp((int)(t / barDur), 0, 3);
                float barT = t - bar * barDur;

                // Smooth attack/release envelope per bar
                float padEnv = Mathf.Clamp01(barT / 0.45f) * Mathf.Clamp01((barDur - barT) / 0.55f);
                float sample = 0f;
                var chord = chords[bar];
                for (int n = 0; n < chord.Length; n++)
                {
                    float freq = chord[n];
                    float weight = n == 0 ? 0.30f : 0.16f;
                    sample += (Mathf.Sin(2f * Mathf.PI * freq * t) + 0.18f * Mathf.Sin(4f * Mathf.PI * freq * t)) * weight;
                }
                sample *= padEnv;

                // Soft Rhodes-like melody pulse every 2.0 seconds
                int melIdx = ((int)(t / 2.0f)) % melody.Length;
                float melT = t % 2.0f;
                float melEnv = Mathf.Clamp01(melT / 0.03f) * Mathf.Exp(-melT * 2.4f);
                float melFreq = melody[melIdx];
                sample += Mathf.Sin(2f * Mathf.PI * melFreq * t) * 0.14f * melEnv;

                // Seamless loop-edge crossfade
                float edgeFade = Mathf.Clamp01(t / 0.08f) * Mathf.Clamp01((totalDur - t) / 0.08f);
                data[i] = Mathf.Clamp(sample * 0.42f * edgeFade, -0.95f, 0.95f);
            }

            return BuildClip("Music_IndustrialCalmLoop", data);
        }

        private static AudioClip SynthesizeUiClick()
        {
            float duration = 0.055f;
            int count = (int)(SampleRate * duration);
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-t * 85f);
                float freq = Mathf.Lerp(1150f, 620f, t / duration);
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.32f;
            }
            return BuildClip("SFX_UiClick", data);
        }

        private static AudioClip SynthesizeBuildPlace()
        {
            float duration = 0.18f;
            int count = (int)(SampleRate * duration);
            float[] data = new float[count];
            var rng = new System.Random(42);
            float lp = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float thudEnv = Mathf.Exp(-t * 26f);
                float thudFreq = Mathf.Lerp(165f, 68f, Mathf.Clamp01(t / 0.12f));
                float thud = Mathf.Sin(2f * Mathf.PI * thudFreq * t) * thudEnv * 0.60f;

                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.15f * (white - lp);
                float crunch = lp * Mathf.Exp(-t * 42f) * 0.35f;

                float latch = Mathf.Sin(2f * Mathf.PI * 520f * t) * Mathf.Exp(-t * 50f) * 0.18f;
                data[i] = Mathf.Clamp(thud + crunch + latch, -0.95f, 0.95f);
            }
            return BuildClip("SFX_BuildPlace", data);
        }

        private static AudioClip SynthesizeArpeggio(string name, float[] freqs, float stepDelay, float noteTail, float gain)
        {
            float duration = stepDelay * (freqs.Length - 1) + noteTail;
            int count = (int)(SampleRate * duration);
            float[] data = new float[count];

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float s = 0f;
                for (int n = 0; n < freqs.Length; n++)
                {
                    float nt = t - n * stepDelay;
                    if (nt < 0f) continue;
                    float env = Mathf.Clamp01(nt / 0.008f) * Mathf.Exp(-nt * 12f);
                    s += (Mathf.Sin(2f * Mathf.PI * freqs[n] * nt) + 0.25f * Mathf.Sin(4f * Mathf.PI * freqs[n] * nt)) * env;
                }
                data[i] = Mathf.Clamp(s * gain, -0.95f, 0.95f);
            }
            return BuildClip(name, data);
        }

        private static AudioClip SynthesizeChordSwell(string name, float[] freqs, float duration, float gain)
        {
            int count = (int)(SampleRate * duration);
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Clamp01(t / 0.08f) * Mathf.Exp(-t * 3.2f);
                float s = 0f;
                for (int n = 0; n < freqs.Length; n++)
                {
                    s += Mathf.Sin(2f * Mathf.PI * freqs[n] * t) / freqs.Length;
                }
                data[i] = Mathf.Clamp(s * env * gain * 2.2f, -0.95f, 0.95f);
            }
            return BuildClip(name, data);
        }

        private static AudioClip SynthesizeDoubleBeep(string name, float freq1, float freq2, float beepDur, float gap, float gain)
        {
            float duration = beepDur * 2f + gap + 0.04f;
            int count = (int)(SampleRate * duration);
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                float s = 0f;
                if (t <= beepDur)
                {
                    float env = Mathf.Clamp01(t / 0.008f) * Mathf.Clamp01((beepDur - t) / 0.02f);
                    s = Mathf.Sin(2f * Mathf.PI * freq1 * t) * env;
                }
                else if (t >= beepDur + gap && t <= beepDur * 2f + gap)
                {
                    float bt = t - (beepDur + gap);
                    float env = Mathf.Clamp01(bt / 0.008f) * Mathf.Clamp01((beepDur - bt) / 0.02f);
                    s = Mathf.Sin(2f * Mathf.PI * freq2 * bt) * env;
                }
                data[i] = Mathf.Clamp(s * gain, -0.95f, 0.95f);
            }
            return BuildClip(name, data);
        }

        private static AudioClip SynthesizeStrikeKlaxon()
        {
            float duration = 0.72f;
            int count = (int)(SampleRate * duration);
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                bool firstBlast = t < 0.30f;
                bool secondBlast = t >= 0.38f && t < 0.68f;
                if (!firstBlast && !secondBlast) continue;

                float bt = firstBlast ? t : (t - 0.38f);
                float env = Mathf.Clamp01(bt / 0.015f) * Mathf.Clamp01((0.30f - bt) / 0.03f);
                float f = firstBlast ? 440f : 370f;
                // Warm brassy klaxon (fundamental + 2nd + 3rd harmonic, soft clipped)
                float raw = Mathf.Sin(2f * Mathf.PI * f * bt) * 0.6f
                          + Mathf.Sin(4f * Mathf.PI * f * bt) * 0.25f
                          + Mathf.Sin(6f * Mathf.PI * f * bt) * 0.15f;
                data[i] = Mathf.Clamp(raw * env * 0.36f, -0.95f, 0.95f);
            }
            return BuildClip("SFX_StrikeAlarm", data);
        }

        private static AudioClip BuildClip(string clipName, float[] samples)
        {
            var clip = AudioClip.Create(clipName, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
