using System;
using System.Collections.Generic;
using Concentus.Enums;
using Concentus.Structs;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace CoopVoice
{
    internal sealed class Sound : IDisposable
    {
        const int Rate = 48000;
        const int Samples = Rate / 50;
        readonly WaveFormat format = new WaveFormat(Rate, 16, 1);
        readonly MixingSampleProvider mixer = new MixingSampleProvider(WaveFormat.CreateIeeeFloatWaveFormat(Rate, 1)) { ReadFully = true };
        readonly WaveOutEvent output = new WaveOutEvent { DesiredLatency = 90, NumberOfBuffers = 3 };
        readonly Dictionary<uint, Speaker> speakers = new Dictionary<uint, Speaker>();
        readonly Mumble connection;
        volatile WaveInEvent mic;
        ulong frame;

        sealed class Speaker
        {
            public readonly OpusDecoder Decoder = new OpusDecoder(Rate, 1);
            public readonly BufferedWaveProvider Queue;
            public readonly ISampleProvider Input;
            public int Last;
            public Speaker(WaveFormat format)
            {
                Queue = new BufferedWaveProvider(format) { BufferDuration = TimeSpan.FromMilliseconds(240), DiscardOnBufferOverflow = true };
                Input = Queue.ToSampleProvider();
            }
        }

        public Sound(Mumble connection) { this.connection = connection; }

        public void Listen()
        {
            output.Init(mixer.ToWaveProvider16());
            output.Play();
        }

        public void Play(Audio audio)
        {
            if (!speakers.TryGetValue(audio.Sender, out var speaker))
            {
                var old = new List<uint>();
                foreach (var pair in speakers)
                    if (unchecked(Environment.TickCount - pair.Value.Last) > 5000) old.Add(pair.Key);
                foreach (uint id in old)
                {
                    mixer.RemoveMixerInput(speakers[id].Input);
                    speakers.Remove(id);
                }
                if (speakers.Count >= 16) return;
                speaker = new Speaker(format);
                speakers.Add(audio.Sender, speaker);
                mixer.AddMixerInput(speaker.Input);
            }
            speaker.Last = Environment.TickCount;
            var samples = new short[5760];
            int count = speaker.Decoder.Decode(audio.Data, 0, audio.Data.Length, samples, 0, samples.Length, false);
            var pcm = new byte[count * 2];
            Buffer.BlockCopy(samples, 0, pcm, 0, pcm.Length);
            speaker.Queue.AddSamples(pcm, 0, pcm.Length);
        }

        public void Talk(bool held, Func<bool> permitted)
        {
            if (held == (mic != null)) return;
            if (!held)
            {
                var old = mic;
                mic = null;
                old.Dispose();
                Console.WriteLine("muted");
                return;
            }
            var encoder = new OpusEncoder(Rate, 1, OpusApplication.OPUS_APPLICATION_VOIP) { Bitrate = 24000 };
            var input = new WaveInEvent { WaveFormat = format, BufferMilliseconds = 20, NumberOfBuffers = 3 };
            mic = input;
            input.RecordingStopped += (_, args) => { if (mic == input) connection.Dispose(); };
            input.DataAvailable += (_, args) =>
            {
                if (input != mic || !permitted() || args.BytesRecorded != Samples * 2) return;
                try
                {
                    var pcm = new short[Samples];
                    Buffer.BlockCopy(args.Buffer, 0, pcm, 0, args.BytesRecorded);
                    var data = new byte[1275];
                    int length = encoder.Encode(pcm, 0, Samples, data, 0, data.Length);
                    Array.Resize(ref data, length);
                    if (input != mic || !permitted()) return;
                    connection.Speak(new Audio { Frame = frame, Data = data });
                    frame += 2;
                }
                catch (Exception) { connection.Dispose(); }
            };
            input.StartRecording();
            Console.WriteLine("talking");
        }

        public void Dispose()
        {
            mic?.Dispose();
            output.Dispose();
        }
    }
}
