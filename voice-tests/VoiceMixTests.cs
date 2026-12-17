using System;
using CoopVoice;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

static class VoiceMixTests
{
    static float[] Tone(int amplitude)
    {
        var level = new SpeechLevel();
        var pcm = new short[960];
        for (int frame = 0; frame < 32; frame++)
        {
            for (int i = 0; i < pcm.Length; i++)
                pcm[i] = (short)(amplitude * Math.Sin(i * 2 * Math.PI * 500 / 48000));
            if (!level.Process(pcm, pcm.Length)) throw new Exception("Missed active speaker");
        }
        return Array.ConvertAll(pcm, x => x / 32768f);
    }

    sealed class Input : ISampleProvider
    {
        readonly float[] samples;
        public Input(float[] samples) { this.samples = samples; }
        public WaveFormat WaveFormat => WaveFormat.CreateIeeeFloatWaveFormat(48000, 1);
        public int Read(float[] buffer, int offset, int count)
        {
            Array.Copy(samples, 0, buffer, offset, count);
            return count;
        }
    }

    public static void Run()
    {
        var silence = new short[960];
        silence[0] = 50;
        if (new SpeechLevel().Process(silence, silence.Length)) throw new Exception("Silence lit the speaking icon");
        var quiet = Tone(1600);
        var loud = Tone(18000);
        if (Math.Abs(quiet[24] - loud[24]) > 0.02 || quiet[24] < 0.11) throw new Exception("Speaker levels diverged");

        var mixer = new MixingSampleProvider(WaveFormat.CreateIeeeFloatWaveFormat(48000, 1));
        mixer.AddMixerInput(new Input(new[] { 0.2f, 0.9f, -0.9f }));
        mixer.AddMixerInput(new Input(new[] { 0.1f, 0.8f, -0.8f }));
        var stereo = new VoiceMix(mixer);
        var output = new float[6];
        if (stereo.Read(output, 0, 6) != 6 || Math.Abs(output[0] - 0.3f) > 0.001f || output[2] < 0.8f || output[4] > -0.8f)
            throw new Exception("Missing overlapping audio");
        for (int i = 0; i < output.Length; i += 2)
            if (output[i] != output[i + 1] || Math.Abs(output[i]) >= 1)
                throw new Exception("Unbalanced stereo or clipping");
        Console.WriteLine("PASS speaker levels, silence, overlapping peaks and centered stereo");
    }
}
