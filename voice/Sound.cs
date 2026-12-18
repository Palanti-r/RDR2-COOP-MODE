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
        volatile WaveInEvent failedInput;
        bool waitForRelease, received, opened;
        int sent;

        sealed class Speaker
        {
            public readonly SpeechLevel Level = new SpeechLevel();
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

        readonly Func<WaveInEvent> openInput;
        public Sound(Mumble connection, Func<WaveInEvent> openInput = null)
        {
            this.connection = connection;
            this.openInput = openInput ?? (() => new WaveInEvent { WaveFormat = format, BufferMilliseconds = 20, NumberOfBuffers = 3 });
        }

        public void Listen()
        {
            output.Init(new VoiceMix(mixer).ToWaveProvider16());
            output.Play();
        }

        public bool Play(Audio audio)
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
                if (speakers.Count >= 16) return false;
                speaker = new Speaker(format);
                speakers.Add(audio.Sender, speaker);
                mixer.AddMixerInput(speaker.Input);
            }
            speaker.Last = Environment.TickCount;
            var samples = new short[5760];
            int count = speaker.Decoder.Decode(audio.Data, 0, audio.Data.Length, samples, 0, samples.Length, false);
            bool audible = speaker.Level.Process(samples, count);
            var pcm = new byte[count * 2];
            Buffer.BlockCopy(samples, 0, pcm, 0, pcm.Length);
            speaker.Queue.AddSamples(pcm, 0, pcm.Length);
            if (!received) { received = true; VoiceTrace.Step("audio_received"); }
            return audible;
        }

        public void Talk(bool held, Func<bool> permitted)
        {
            if (!held) waitForRelease = false;
            if (held && waitForRelease) return;
            if (mic != null && failedInput == mic)
            {
                DisableMic();
                return;
            }
            if (held == (mic != null)) return;
            if (!held)
            {
                var old = mic;
                mic = null;
                old.Dispose();
                Console.WriteLine("muted");
                return;
            }
            try { StartMic(permitted); }
            catch (Exception ex)
            {
                VoiceTrace.Failed("microphone", ex);
                DisableMic();
            }
        }

        // A missing capture device must not interrupt playback or trigger a reconnect loop.
        void DisableMic()
        {
            waitForRelease = true;
            var old = mic;
            mic = null;
            old?.Dispose();
            Console.WriteLine("listen_only");
        }

        void StartMic(Func<bool> permitted)
        {
            var encoder = new OpusEncoder(Rate, 1, OpusApplication.OPUS_APPLICATION_VOIP) { Bitrate = 24000 };
            var input = openInput();
            mic = input;
            input.RecordingStopped += (_, args) =>
            {
                if (mic != input) return;
                VoiceTrace.Failed("microphone", args.Exception ?? new InvalidOperationException());
                failedInput = input;
            };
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
                    if (System.Threading.Interlocked.Exchange(ref sent, 1) == 0) VoiceTrace.Step("audio_sent");
                    frame += 2;
                }
                catch (Exception ex)
                {
                    if (mic != input) return;
                    VoiceTrace.Failed("send", ex);
                    connection.Dispose();
                }
            };
            input.StartRecording();
            if (!opened) { opened = true; VoiceTrace.Step("microphone_ready"); }
            Console.WriteLine("talking");
        }

        public void Dispose()
        {
            var old = mic;
            mic = null;
            old?.Dispose();
            output.Dispose();
        }
    }
}
