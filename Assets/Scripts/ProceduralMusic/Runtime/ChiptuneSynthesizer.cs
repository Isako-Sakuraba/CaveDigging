using System;
using UnityEngine;

namespace ProceduralMusic
{
    internal static class ChiptuneSynthesizer
    {
        public static void RenderNote(float[] loop, int start, int length, int sampleRate, MusicNote note)
        {
            if (note.Channel == MusicChannel.Percussion)
            {
                RenderNoise(loop, start, length, sampleRate, note);
                return;
            }

            var increment = Mathf.Min(440f * Mathf.Pow(2f, (note.Pitch - 69) / 12f) / sampleRate, 0.45f);
            var attack = FadeLength(sampleRate, 0.006f, length);
            var release = FadeLength(sampleRate, 0.022f, length);
            var phase = 0f;
            var velocity = Mathf.Clamp01(note.Velocity);

            for (var i = 0; i < length; i++)
            {
                var wave = note.Channel == MusicChannel.Bass
                    ? 1f - 4f * Mathf.Abs(phase - 0.5f)
                    : Pulse(phase, increment);
                var envelope = Ramp(i, attack) * Ramp(length - 1 - i, release);
                // A gentle decay leaves the opening of each note a little clearer.
                var decay = 1f - 0.24f * i / length;
                loop[(start + i) % loop.Length] += wave * envelope * decay * velocity;
                phase = Wrap(phase + increment);
            }
        }

        public static void RenderMelody(float[] loop, int start, int length, int sampleRate, MusicNote note)
        {
            if (length < 3)
                return;

            var lastSample = length - 1;
            var samplesPerMs = sampleRate / 1000f;
            var desiredAttack = 25f * samplesPerMs;
            var desiredRelease = 150f * samplesPerMs;
            // Release belongs to the note's time slot and can never overlap a new note or chord.
            var fit = Mathf.Min(1f, lastSample / (desiredAttack + desiredRelease));
            var attack = Mathf.Clamp(Mathf.FloorToInt(desiredAttack * fit), 1, lastSample - 1);
            var release = Mathf.Clamp(Mathf.FloorToInt(desiredRelease * fit), 1, lastSample - attack);
            var decay = Mathf.Max(1, Mathf.RoundToInt(150f * samplesPerMs));
            var releaseStart = lastSample - release;
            const float sustain = .6f;
            var releaseLevel = MelodyGate(releaseStart, attack, decay, sustain);
            var cutoff = Mathf.Clamp(2500f, 100f, sampleRate * .45f);
            var filterCoefficient = LowPassCoefficient(cutoff, sampleRate);
            var increment = Mathf.Min(440f * Mathf.Pow(2f, (note.Pitch - 69) / 12f) / sampleRate, .45f);
            var velocity = Mathf.Clamp01(note.Velocity);
            var phase = 0f;
            var filtered = 0f;
            var overtones = 1f;
            var overtoneDecay = Mathf.Exp(-1f / (sampleRate * .115f));

            for (var i = 0; i < length; i++)
            {
                var wave = LofiKeysWave(phase, overtones);
                // Filter the oscillator before the envelope, so both edges remain exactly zero.
                filtered += filterCoefficient * (wave - filtered);
                var envelope = i < releaseStart
                    ? MelodyGate(i, attack, decay, sustain)
                    : releaseLevel * Ramp(lastSample - i, release);
                loop[start + i] = filtered * envelope * velocity;
                phase = Wrap(phase + increment);
                overtones *= overtoneDecay;
            }
        }

        private static float MelodyGate(int sample, int attack, int decay, float sustain)
        {
            return sample < attack
                ? Ramp(sample, attack)
                : Mathf.Lerp(1f, sustain, Ramp(sample - attack, decay));
        }

        private static float LofiKeysWave(float phase, float overtones)
        {
            var angle = phase * (2f * Mathf.PI);
            var fastDecay = overtones * overtones;
            return .79f * Mathf.Sin(angle) + .13f * overtones * Mathf.Sin(2f * angle) +
                fastDecay * (.055f * Mathf.Sin(3f * angle) + .025f * overtones * Mathf.Sin(5f * angle));
        }

        public static void ApplyPeakBudget(float[] samples, float budget)
        {
            var peak = 1f;
            foreach (var sample in samples)
                peak = Mathf.Max(peak, Mathf.Abs(sample));

            var gain = budget / peak;
            for (var i = 0; i < samples.Length; i++)
                samples[i] *= gain;
        }

        private static void RenderNoise(float[] loop, int start, int length, int sampleRate, MusicNote note)
        {
            var kick = note.Pitch == 36;
            var hat = note.Pitch == 42;
            var decaySeconds = kick ? 0.045f : hat ? 0.013f : 0.038f;
            var maxSeconds = kick ? 0.14f : hat ? 0.065f : 0.15f;
            length = Mathf.Min(length, Mathf.RoundToInt(maxSeconds * sampleRate));
            var attack = FadeLength(sampleRate, 0.002f, length);
            var release = FadeLength(sampleRate, 0.008f, length);
            var decayFactor = Mathf.Exp(-1f / (sampleRate * decaySeconds));
            var filterCoefficient = LowPassCoefficient(hat ? 6500f : kick ? 115f : 1450f, sampleRate);
            var kickHead = LowPassCoefficient(950f, sampleRate);
            var bodyCoefficient = LowPassCoefficient(kick ? 850f : 4900f, sampleRate);
            var sweepDecay = Mathf.Exp(-1f / (sampleRate * 0.016f));
            var state = 0x9E3779B9u ^ unchecked((uint)(start * 31 + note.Pitch));
            if (state == 0)
                state = 1;
            var low = 0f;
            var body = 0f;
            var sweep = 1f;
            var decay = Mathf.Clamp01(note.Velocity);

            for (var i = 0; i < length; i++)
            {
                // A deterministic xorshift noise oscillator gives the same hits on every render.
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                var white = (state >> 8) * (2f / 16777215f) - 1f;

                var cutoff = kick ? Mathf.Lerp(filterCoefficient, kickHead, sweep) : filterCoefficient;
                low += cutoff * (white - low);
                body += bodyCoefficient * ((kick ? low : white) - body);
                // Swept low noise for the kick, a mid-band body for the snare, and a short high-pass hat.
                var wave = kick ? 4.2f * body : hat ? 1.15f * (white - low) : .85f * (body - low) + .58f * (white - low);
                var envelope = Ramp(i, attack) * Ramp(length - 1 - i, release);
                loop[(start + i) % loop.Length] += Mathf.Clamp(wave, -1f, 1f) * envelope * decay;
                decay *= decayFactor;
                sweep *= sweepDecay;
            }
        }

        private static float LowPassCoefficient(float hertz, int sampleRate)
        {
            return 1f - Mathf.Exp(-2f * Mathf.PI * hertz / sampleRate);
        }

        private static float Pulse(float phase, float increment)
        {
            const float duty = .25f;
            var wave = phase < duty ? 1f : -1f;
            // Smooth both edges over a sample to reduce aliasing while retaining the duty cycle.
            wave += BandLimitedStep(phase, increment) - BandLimitedStep(Wrap(phase - duty), increment);
            // Remove the DC component of the asymmetric pulse.
            return (wave - (2f * duty - 1f)) / (2f * (1f - duty));
        }

        private static float BandLimitedStep(float phase, float increment)
        {
            if (phase < increment)
            {
                var edge = phase / increment;
                return 2f * edge - edge * edge - 1f;
            }

            if (phase > 1f - increment)
            {
                var edge = (phase - 1f) / increment;
                return edge * edge + 2f * edge + 1f;
            }

            return 0f;
        }

        private static float Wrap(float phase) => phase - Mathf.Floor(phase);

        private static int FadeLength(int sampleRate, float seconds, int length)
        {
            return Math.Max(1, Math.Min(length / 2, Mathf.RoundToInt(seconds * sampleRate)));
        }

        private static float Ramp(int sample, int fadeLength)
        {
            var t = Mathf.Min(1f, (float)sample / fadeLength);
            return t * t * (3f - 2f * t);
        }
    }
}
