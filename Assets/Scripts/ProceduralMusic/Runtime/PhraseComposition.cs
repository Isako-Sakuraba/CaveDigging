using System;
using System.Collections.Generic;
using System.Linq;

namespace ProceduralMusic
{
    internal static class PhraseComposition
    {
        private const int CompositionSeed = 317;
        internal const int BarsPerBlock = 8;
        private const int BlockCount = 2;
        internal const int BarsPerPhrase = 4;
        internal const int StepCount = BarsPerBlock * BlockCount * MusicSequencer.StepsPerBar;

        private const int Kick = 36;
        private const int Snare = 38;
        private const int Hat = 42;

        // Am, F, Dm, Em. Roots are voiced for the bass.
        private static readonly (int root, int third)[] Harmony = { (45, 3), (41, 4), (38, 3), (40, 3) };

        private static readonly (int step, int sound, float velocity)[] Groove =
        {
            (0, Kick, .98f), (2, Hat, .52f), (4, Snare, .84f), (6, Hat, .61f),
            (8, Kick, .81f), (10, Hat, .48f), (12, Snare, .90f), (14, Hat, .64f)
        };

        private static readonly (int step, int sound, float velocity)[] CadenceFill =
        {
            (0, Kick, .98f), (2, Hat, .52f), (4, Snare, .84f), (6, Hat, .61f),
            (8, Kick, .81f), (10, Hat, .48f), (12, Snare, .90f),
            (13, Hat, .44f), (14, Hat, .59f), (15, Snare, .51f)
        };

        internal static List<MusicNote>[] Generate()
        {
            var bass = new List<MusicNote>();
            var drums = new List<MusicNote>();
            for (var bar = 0; bar < BarsPerBlock * BlockCount; bar++)
            {
                AddBass(bass, bar);
                AddPercussion(drums, bass, bar);
            }

            var melody = CozyMelody.Generate(CompositionSeed, bass);
            var tension = BuildTensionFromMelody(melody);
            var parts = new[] { melody, bass, drums, tension };
            ValidateTiming(parts);
            return parts;
        }

        private static List<MusicNote> BuildTensionFromMelody(IReadOnlyList<MusicNote> melody)
        {
            const float noteGate = .55f;
            const float velocity = .6f;
            var notes = new List<MusicNote>(melody.Count * 2);
            foreach (var source in melody)
            {
                var start = source.StartInSteps;
                var end = start + source.DurationInSteps;
                var midpoint = start + source.DurationInSteps * .5f;

                notes.Add(new MusicNote(MusicChannel.Tension, (int)start, source.Pitch,
                    (midpoint - start) * noteGate, velocity, start - (int)start));
                notes.Add(new MusicNote(MusicChannel.Tension, (int)midpoint, source.Pitch,
                    (end - midpoint) * noteGate, velocity, midpoint - (int)midpoint));
            }

            return notes;
        }

        private static void AddBass(List<MusicNote> notes, int bar)
        {
            var root = ChordAt(bar).root;
            // The opening F bar answers with the octave. Subsequent midpoint accents use the fifth.
            var midpoint = root + (bar == 1 ? 12 : 7);
            Add(notes, MusicChannel.Bass, bar, 0, root, 5.55f, .87f);
            Add(notes, MusicChannel.Bass, bar, 8, midpoint, 2.8f, .71f);
            Add(notes, MusicChannel.Bass, bar, 12, root, 2.35f, .68f);
        }

        private static void AddPercussion(List<MusicNote> notes, List<MusicNote> bass, int bar)
        {
            var start = BarStart(bar);
            var endsBlock = bar % BarsPerBlock == BarsPerBlock - 1;
            foreach (var hit in endsBlock ? CadenceFill : Groove)
            {
                var step = hit.step;
                if (hit.sound == Kick)
                    step = bass.Where(note => note.Step >= start && note.Step < start + MusicSequencer.StepsPerBar)
                        .OrderBy(note => Math.Abs(note.Step - (start + hit.step))).First().Step - start;

                var duration = hit.sound == Hat ? .48f : .9f;
                Add(notes, MusicChannel.Percussion, bar, step, hit.sound, duration, hit.velocity);
            }
        }

        private static void Add(List<MusicNote> notes, MusicChannel channel, int bar,
            int localStep, int pitch, float duration, float velocity)
        {
            notes.Add(new MusicNote(channel, BarStart(bar) + localStep, pitch, duration, velocity));
        }

        internal static int BarStart(int bar) => bar * MusicSequencer.StepsPerBar;

        internal static bool IsCadence(int bar) => bar % BarsPerPhrase == BarsPerPhrase - 1;

        private static (int root, int third) ChordAt(int bar) => Harmony[bar % Harmony.Length];

        internal static bool IsChordTone(int bar, int pitch)
        {
            var chord = ChordAt(bar);
            var interval = (pitch - chord.root + 120) % 12;
            return interval == 0 || interval == chord.third || interval == 7;
        }

        private static void ValidateTiming(List<MusicNote>[] parts)
        {
            for (var channel = 0; channel < parts.Length; channel++)
            {
                var previousEnd = 0f;
                foreach (var note in parts[channel])
                {
                    var end = note.StartInSteps + note.DurationInSteps;
                    if ((int)note.Channel != channel || note.StartInSteps < previousEnd ||
                        note.DurationInSteps <= 0f || end > StepCount)
                        throw new InvalidOperationException($"Invalid {note.Channel} timing at step {note.StartInSteps}.");

                    previousEnd = end;
                }
            }
        }
    }
}
