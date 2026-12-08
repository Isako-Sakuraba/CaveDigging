namespace ProceduralMusic
{
    public enum MusicChannel
    {
        Melody,
        Bass,
        Percussion,
        Tension
    }

    public readonly struct MusicNote
    {
        public MusicChannel Channel { get; }
        public int Step { get; }
        public float StartInSteps { get; }
        // Semitone number with A4 = 69. Percussion uses 36, 38 and 42 for its three sounds.
        public int Pitch { get; }
        public float DurationInSteps { get; }
        public float Velocity { get; }

        public MusicNote(MusicChannel channel, int step, int pitch, float durationInSteps, float velocity)
            : this(channel, step, pitch, durationInSteps, velocity, 0f)
        {
        }

        internal MusicNote(MusicChannel channel, int step, int pitch, float durationInSteps, float velocity, float subStep)
        {
            Channel = channel;
            Step = step;
            StartInSteps = step + subStep;
            Pitch = pitch;
            DurationInSteps = durationInSteps;
            Velocity = velocity;
        }
    }
}
