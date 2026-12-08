using UnityEngine;

namespace ProceduralMusic
{
    [AddComponentMenu("")]
    internal sealed class MusicChannelGain : MonoBehaviour
    {
        private volatile float targetGain;
        private volatile float maxGainDelta;
        private float currentGain;

        public void SetSampleRate(int sampleRate)
        {
            maxGainDelta = 1f / (sampleRate * 0.024f);
        }

        public void SetGain(float gain) => targetGain = gain;

        private void OnAudioFilterRead(float[] data, int channels)
        {
            var target = targetGain;
            var gain = currentGain;
            var maxDelta = maxGainDelta;

            if (gain == 1f && target == 1f)
                return;

            if (gain == 0f && target == 0f)
            {
                System.Array.Clear(data, 0, data.Length);
                return;
            }

            // Read the target once per buffer and ramp once per sample frame, for all speakers.
            for (var frame = 0; frame < data.Length; frame += channels)
            {
                var difference = target - gain;
                gain += Mathf.Clamp(difference, -maxDelta, maxDelta);
                for (var channel = 0; channel < channels; channel++)
                    data[frame + channel] *= gain;
            }

            currentGain = gain;
        }
    }
}
