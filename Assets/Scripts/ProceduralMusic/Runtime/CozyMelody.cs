using System;
using System.Collections.Generic;
using System.Linq;

namespace ProceduralMusic
{
    internal static class CozyMelody
    {
        private const int StepsPerBeat = MusicSequencer.StepsPerBar / MusicSequencer.BeatsPerBar;
        private const int MaxMelodyLeap = 5;
        private static readonly int[] Scale = { 64, 65, 67, 69, 71, 72, 74 };

        internal static List<MusicNote> Generate(int seed, IReadOnlyList<MusicNote> bass)
        {
            // The accompaniment is already complete. This stream can never advance its random choices.
            var random = new Random(seed ^ 0x4C6F4669);
            var opening = random.Next(2) == 0 ? new[] { 69, 69, 72, 72 } : new[] { 69, 69, 69, 72 };
            var turn = random.Next(2) == 0 ? new[] { 69, 69, 65, 65 } : new[] { 69, 69, 69, 65 };
            var bars = PhraseComposition.StepCount / MusicSequencer.StepsPerBar;
            var options = new List<(int[] pitches, int score)>[bars];

            for (var bar = 0; bar < bars; bar++)
            {
                var goals = (bar % PhraseComposition.BarsPerBlock) switch
                {
                    0 or 4 => opening,
                    1 or 5 => new[] { 72, 72, 69, 69 },
                    2 or 6 => turn,
                    3 => new[] { 64, 67, 67, 67 },
                    _ => new[] { 64, 64, 67, 67 }
                };

                options[bar] = new List<(int[] pitches, int score)>();
                FindVoicings(bar, goals, bass, new int[MusicSequencer.BeatsPerBar], 0, 0, 0, options[bar]);
            }

            var phrase = new int[bars][];
            for (var startBar = 0; startBar < bars; startBar += PhraseComposition.BarsPerPhrase)
            {
                if (!PlacePhrase(startBar, 0, options, phrase))
                    throw new InvalidOperationException($"No compatible cozy melody for phrase {startBar / PhraseComposition.BarsPerPhrase + 1}.");
            }

            var melody = new List<MusicNote>();
            for (var bar = 0; bar < bars; bar++)
            {
                for (var beat = 0; beat < MusicSequencer.BeatsPerBar; beat++)
                {
                    var velocity = beat == 0 ? .84f : .79f;
                    melody.Add(new MusicNote(MusicChannel.Melody, NoteStep(bar, beat),
                        phrase[bar][beat], NoteDuration(bar, beat), velocity));
                }
            }

            Validate(melody, bass);
            return melody;
        }

        private static int NoteStep(int bar, int beat) => PhraseComposition.BarStart(bar) + beat * StepsPerBeat;

        private static float NoteDuration(int bar, int beat)
        {
            // Articulate the end of the phrase without changing the quarter-note onsets.
            return StepsPerBeat - (PhraseComposition.IsCadence(bar) && beat == MusicSequencer.BeatsPerBar - 1 ? .35f : .16f);
        }

        private static void FindVoicings(int bar, int[] goals,
            IReadOnlyList<MusicNote> bass, int[] pitches,
            int slot, int direction, int score, List<(int[] pitches, int score)> options)
        {
            if (slot == pitches.Length)
            {
                options.Add(((int[])pitches.Clone(), score));
                return;
            }

            var step = NoteStep(bar, slot);
            var duration = NoteDuration(bar, slot);
            var first = slot == 0;
            var last = slot == pitches.Length - 1;
            var phraseBar = bar % PhraseComposition.BarsPerPhrase;
            foreach (var pitch in Scale)
            {
                if (!PhraseComposition.IsChordTone(bar, pitch) ||
                    (first && phraseBar == 0 && pitch != 69) ||
                    (last && PhraseComposition.IsCadence(bar) && pitch != 67))
                    continue;

                var previous = first ? pitch : pitches[slot - 1];
                var delta = pitch - previous;
                if (Math.Abs(delta) > MaxMelodyLeap || !FitsBass(pitch, step, duration, bass))
                    continue;

                var nextDirection = delta == 0 ? direction : Math.Sign(delta);
                var turnCost = direction != 0 && nextDirection != direction ? 7 : 0;
                var repeatCost = slot >= 2 && delta == 0 && pitches[slot - 2] == pitch ? 2 : 0;
                pitches[slot] = pitch;
                FindVoicings(bar, goals, bass, pitches, slot + 1, nextDirection,
                    score + 3 * Math.Abs(goals[slot] - pitch) + MotionCost(delta) + turnCost + repeatCost, options);
            }
        }

        private static bool PlacePhrase(int startBar, int phraseBar, List<(int[] pitches, int score)>[] options,
            int[][] phrase)
        {
            if (phraseBar == PhraseComposition.BarsPerPhrase)
                return true;

            var bar = startBar + phraseBar;
            var previous = bar == 0 ? 67 : phrase[bar - 1][^1];
            // Leave most repeated bars intact, with room for one changed pitch in a single response bar.
            var responseBar = startBar == PhraseComposition.BarsPerBlock ? 2 : 1;
            var mayVary = startBar > 0 && phraseBar == responseBar;
            var theme = startBar > 0 && !PhraseComposition.IsCadence(bar) ? phrase[phraseBar] : null;
            var candidates = options[bar]
                .Where(candidate => Math.Abs(previous - candidate.pitches[0]) <= MaxMelodyLeap)
                .Select(candidate => (candidate.pitches, candidate.score,
                    changes: theme == null ? 0 : theme.Where((pitch, slot) => pitch != candidate.pitches[slot]).Count()))
                .Where(candidate => candidate.changes <= (mayVary ? 1 : 0))
                .OrderBy(candidate => candidate.score + MotionCost(candidate.pitches[0] - previous) +
                    (mayVary && candidate.changes == 0 ? 16 : 0));

            foreach (var candidate in candidates)
            {
                phrase[bar] = candidate.pitches;
                if (PlacePhrase(startBar, phraseBar + 1, options, phrase))
                    return true;
            }

            return false;
        }

        private static int MotionCost(int delta)
        {
            var interval = Math.Abs(delta);
            return interval <= 2 ? interval : interval * interval / 2;
        }

        private static bool FitsBass(int pitch, int step, float duration, IReadOnlyList<MusicNote> bass)
        {
            return bass.All(note => note.StartInSteps >= step + duration ||
                step >= note.StartInSteps + note.DurationInSteps ||
                (pitch > note.Pitch && (pitch - note.Pitch) % 12 is 0 or 3 or 4 or 5 or 7 or 8 or 9));
        }

        private static void Validate(IReadOnlyList<MusicNote> melody, IReadOnlyList<MusicNote> bass)
        {
            var previousPitch = melody[^1].Pitch;
            var nextBeat = 0;
            foreach (var note in melody)
            {
                var bar = note.Step / MusicSequencer.StepsPerBar;
                if (note.Step != nextBeat || note.DurationInSteps <= 0f || note.DurationInSteps > StepsPerBeat ||
                    Math.Abs(note.Pitch - previousPitch) > MaxMelodyLeap ||
                    !FitsBass(note.Pitch, note.Step, note.DurationInSteps, bass))
                    throw new InvalidOperationException($"Invalid cozy melody in bar {bar + 1}.");

                nextBeat += StepsPerBeat;
                previousPitch = note.Pitch;
            }

            if (nextBeat != PhraseComposition.StepCount)
                throw new InvalidOperationException("The cozy melody must cover every beat of the loop.");
        }
    }
}
