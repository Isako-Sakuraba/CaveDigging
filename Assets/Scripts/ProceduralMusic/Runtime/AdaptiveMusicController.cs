using UnityEngine;

namespace ProceduralMusic
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MusicSequencer))]
    public sealed class AdaptiveMusicController : MonoBehaviour
    {
        private const float TransitionDuration = 1.15f;

        [Range(0f, 1f)] public float proximity = 0f;
        [SerializeField, Range(0f, 1f)] private float masterVolume = .61f;

        [Header("Channel Volumes")]
        [SerializeField, Range(0f, 1f)] private float melodyBaseVolume = .385f;
        [SerializeField, Range(0f, 1f)] private float bassBaseVolume = 1f;
        [SerializeField, Range(0f, 1f)] private float percussionBaseVolume = .8f;
        [SerializeField, Range(0f, 1f)] private float tensionBaseVolume = .8f;

        [Header("Proximity Curves")]
        [SerializeField] private AnimationCurve melodyVolume = new AnimationCurve(
            new Keyframe(0f, 1f), new Keyframe(.25f, 1f), new Keyframe(1f, 0f));
        [SerializeField] private AnimationCurve bassVolume = AnimationCurve.Linear(0f, 1f, 1f, 1f);
        [SerializeField] private AnimationCurve percussionVolume = FadeCurve(.15f, .7f);
        [SerializeField] private AnimationCurve tensionVolume = FadeCurve(.45f, 1f);

        private MusicSequencer sequencer;
        private float smoothedProximity;

        public void SetProximity(float value) => proximity = Mathf.Clamp01(value);

        private void OnEnable()
        {
            sequencer = GetComponent<MusicSequencer>();
            smoothedProximity = Mathf.Clamp01(proximity);
            ApplyMix();
        }

        private void Update()
        {
            smoothedProximity = Mathf.MoveTowards(smoothedProximity, Mathf.Clamp01(proximity),
                Time.unscaledDeltaTime / TransitionDuration);
            ApplyMix();
        }

        private void OnDisable()
        {
            for (var index = 0; index < MusicSequencer.ChannelCount; index++)
                sequencer.SetChannelGain((MusicChannel)index, 0f);
        }

        private void ApplyMix()
        {
            var master = Mathf.Clamp01(masterVolume);
            sequencer.SetChannelGain(MusicChannel.Melody, master * Evaluate(melodyVolume, melodyBaseVolume));
            sequencer.SetChannelGain(MusicChannel.Bass, master * Evaluate(bassVolume, bassBaseVolume));
            sequencer.SetChannelGain(MusicChannel.Percussion, master * Evaluate(percussionVolume, percussionBaseVolume));
            sequencer.SetChannelGain(MusicChannel.Tension, master * Evaluate(tensionVolume, tensionBaseVolume));
        }

        private float Evaluate(AnimationCurve curve, float baseVolume)
        {
            return Mathf.Clamp01(baseVolume) * Mathf.Clamp01(curve.Evaluate(smoothedProximity));
        }

        private static AnimationCurve FadeCurve(float start, float end)
        {
            return new AnimationCurve(new Keyframe(start, 0f, 0f, 0f), new Keyframe(end, 1f, 0f, 0f));
        }
    }
}
