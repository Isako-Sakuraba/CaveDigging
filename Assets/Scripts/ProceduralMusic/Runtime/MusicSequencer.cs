using System;
using UnityEngine;

namespace ProceduralMusic
{
    [DefaultExecutionOrder(-10)]
    [DisallowMultipleComponent]
    public sealed class MusicSequencer : MonoBehaviour
    {
        public const int Tempo = 100;
        public const int BeatsPerBar = 4;
        public const int StepsPerBar = 16;
        public const int ChannelCount = 4;
        private const double StartLeadSeconds = 0.25;
        private const double SecondsPerStep = 60.0 / Tempo * BeatsPerBar / StepsPerBar;

        // The sum of the four ceilings leaves headroom even with Master Volume at 1.
        private static readonly float[] PeakBudgets = { 0.32f, 0.27f, 0.15f, 0.11f };

        private readonly AudioClip[] clips = new AudioClip[ChannelCount];
        private readonly AudioSource[] sources = new AudioSource[ChannelCount];
        private readonly MusicChannelGain[] gains = new MusicChannelGain[ChannelCount];

        private void OnEnable()
        {
            if (sources[0] == null)
                BuildLoop();

            var startDspTime = AudioSettings.dspTime + StartLeadSeconds;
            // All four clips share one start and sample count. Unity wraps those PCM buffers
            // on the audio thread, including the silent channels and while the main thread is busy.
            foreach (var source in sources)
                source.PlayScheduled(startDspTime);
        }

        private void OnDisable()
        {
            foreach (var source in sources)
            {
                if (source != null)
                    source.Stop();
            }
        }

        private void OnDestroy()
        {
            foreach (var clip in clips)
            {
                if (clip != null)
                    Destroy(clip);
            }
        }

        internal void SetChannelGain(MusicChannel channel, float gain)
        {
            var filter = gains[(int)channel];
            if (filter != null)
                filter.SetGain(gain);
        }

        private void BuildLoop()
        {
            var parts = PhraseComposition.Generate();
            var sampleRate = AudioSettings.outputSampleRate;
            var samplesPerStep = SecondsPerStep * sampleRate;
            var loopSamples = (int)Math.Round(PhraseComposition.StepCount * samplesPerStep);

            for (var index = 0; index < ChannelCount; index++)
            {
                var channel = (MusicChannel)index;
                var samples = new float[loopSamples];
                foreach (var note in parts[index])
                {
                    var start = (int)Math.Round(note.StartInSteps * samplesPerStep);
                    var end = (int)Math.Round((note.StartInSteps + note.DurationInSteps) * samplesPerStep);
                    if (channel == MusicChannel.Melody)
                        ChiptuneSynthesizer.RenderMelody(samples, start, end - start, sampleRate, note);
                    else
                        ChiptuneSynthesizer.RenderNote(samples, start, end - start, sampleRate, note);
                }

                ChiptuneSynthesizer.ApplyPeakBudget(samples, PeakBudgets[index]);
                var clip = AudioClip.Create(channel.ToString(), loopSamples, 1, sampleRate, false);
                clip.SetData(samples, 0);
                clips[index] = clip;

                var voice = new GameObject(channel.ToString());
                voice.transform.SetParent(transform, false);
                var source = voice.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                source.spatialBlend = 0f;
                source.bypassReverbZones = true;
                source.priority = 32;
                source.clip = clip;
                sources[index] = source;

                var gain = voice.AddComponent<MusicChannelGain>();
                gain.SetSampleRate(sampleRate);
                gains[index] = gain;
            }
        }
    }
}
