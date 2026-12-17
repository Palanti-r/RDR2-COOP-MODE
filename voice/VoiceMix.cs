using System;
using NAudio.Wave;

namespace CoopVoice
{
    // One filter and gain envelope per sender. Work at the decoder's 48 kHz rate.
    internal sealed class SpeechLevel
    {
        float previous, filtered, gain = 1;

        public bool Process(short[] samples, int count)
        {
            if (count == 0) return false;
            double energy = 0;
            for (int i = 0; i < count; i++)
            {
                float input = samples[i];
                filtered = 0.989f * (filtered + input - previous); // 85 Hz high-pass
                previous = input;
                samples[i] = (short)Math.Max(-32768f, Math.Min(32767f, filtered));
                energy += filtered * filtered;
            }

            // Ignore near-silence for activity and gain estimation. Keep the samples
            // so that quiet syllables aren't cut off between loud ones.
            double rms = Math.Sqrt(energy / count) / 32768;
            bool audible = rms >= 0.005;
            float target = audible ? (float)Math.Max(0.20, Math.Min(3, 0.105 / rms)) : 1f;
            float rate = target < gain ? 0.0015f : 0.00015f;
            for (int i = 0; i < count; i++)
            {
                gain += (target - gain) * rate;
                samples[i] = (short)(VoiceMix.Limit(samples[i] * gain / 32768f) * 32767);
            }
            return audible;
        }
    }

    // The mono room mix can exceed full scale when multiple players talk.
    // Keep headroom on peaks, then send the same signal to both ears.
    internal sealed class VoiceMix : ISampleProvider
    {
        readonly ISampleProvider source;
        public WaveFormat WaveFormat { get; }

        public VoiceMix(ISampleProvider mono)
        {
            source = mono;
            WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(mono.WaveFormat.SampleRate, 2);
        }

        internal static float Limit(float value)
        {
            float excess = Math.Abs(value) - 0.75f;
            if (excess <= 0) return value;
            return Math.Sign(value) * (0.75f + 0.23f * excess / (0.23f + excess));
        }

        public int Read(float[] buffer, int offset, int count)
        {
            int read = source.Read(buffer, offset, count / 2);
            for (int i = read - 1; i >= 0; i--)
            {
                float sample = Limit(buffer[offset + i]);
                buffer[offset + 2 * i] = sample;
                buffer[offset + 2 * i + 1] = sample;
            }
            return read * 2;
        }
    }
}
