using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace CatCursor
{
    public sealed class AudioEngine : IDisposable
    {
        private const int SampleRate = 44100;
        private const int Channels = 2;
        private const int BufferFrames = 1024;
        private const int BufferCount = 4;

        private const int CALLBACK_FUNCTION = 0x00030000;
        private const int WOM_DONE = 0x3BD;
        private const int WAVE_MAPPER = -1;
        private const ushort WAVE_FORMAT_PCM = 1;

        private delegate void WaveOutProc(IntPtr hwo, int uMsg, IntPtr dwInstance, IntPtr dwParam1, IntPtr dwParam2);

        [StructLayout(LayoutKind.Sequential)]
        private struct WAVEFORMATEX
        {
            public ushort wFormatTag;
            public ushort nChannels;
            public uint nSamplesPerSec;
            public uint nAvgBytesPerSec;
            public ushort nBlockAlign;
            public ushort wBitsPerSample;
            public ushort cbSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WAVEHDR
        {
            public IntPtr lpData;
            public uint dwBufferLength;
            public uint dwBytesRecorded;
            public IntPtr dwUser;
            public uint dwFlags;
            public uint dwLoops;
            public IntPtr lpNext;
            public IntPtr reserved;
        }

        [DllImport("winmm.dll")]
        private static extern int waveOutOpen(out IntPtr hWaveOut, int uDeviceID, ref WAVEFORMATEX lpFormat, WaveOutProc dwCallback, IntPtr dwInstance, int fdwOpen);

        [DllImport("winmm.dll")]
        private static extern int waveOutPrepareHeader(IntPtr hWaveOut, IntPtr lpWaveOutHdr, int uSize);

        [DllImport("winmm.dll")]
        private static extern int waveOutUnprepareHeader(IntPtr hWaveOut, IntPtr lpWaveOutHdr, int uSize);

        [DllImport("winmm.dll")]
        private static extern int waveOutWrite(IntPtr hWaveOut, IntPtr lpWaveOutHdr, int uSize);

        [DllImport("winmm.dll")]
        private static extern int waveOutReset(IntPtr hWaveOut);

        [DllImport("winmm.dll")]
        private static extern int waveOutClose(IntPtr hWaveOut);

        private class ActiveVoice
        {
            public float[] Samples;
            public double Position;
            public double Rate;
            public float Gain;
            public float TargetGain;
            public bool Loop;
            public string LoopKey;
        }

        private readonly Dictionary<string, float[]> _clips = new Dictionary<string, float[]>();
        private readonly List<ActiveVoice> _voices = new List<ActiveVoice>();
        private readonly object _voiceLock = new object();
        private readonly Random _rng = new Random();

        private IntPtr _hWaveOut = IntPtr.Zero;
        private WaveOutProc _waveProc;
        private AutoResetEvent _bufferEvent;
        private Thread _mixThread;
        private volatile bool _running;
        private bool _disposed;

        private volatile bool _enabled = true;
        private float _volume = 0.55f;
        private float _pitchRate = 1.06f;

        public bool Enabled
        {
            get { return _enabled; }
            set
            {
                _enabled = value;
                if (!value) StopAllLoops();
            }
        }

        public float Volume
        {
            get { return _volume; }
            set { _volume = MathUtil.Clamp01(value); }
        }

        public float CoatPitchRate
        {
            get { return _pitchRate; }
            set { _pitchRate = MathUtil.Clamp(value, 0.5f, 1.8f); }
        }

        public AudioEngine()
        {
            BuildProceduralSoundBank();
            LoadOptionalUserOverrides();
            StartAudioDevice();
        }

        public void PlayEvent(CatSoundEvent ev)
        {
            if (!_enabled || _volume <= 0.005f) return;

            switch (ev)
            {
                case CatSoundEvent.MeowLoud:
                    PlayClip("meow" + (_rng.Next(1, 5)), 0.85f, _pitchRate * (0.97f + (float)_rng.NextDouble() * 0.06f));
                    break;
                case CatSoundEvent.MeowSoft:
                    PlayClip("mew" + (_rng.Next(1, 3)), 0.65f, _pitchRate * (0.97f + (float)_rng.NextDouble() * 0.06f));
                    break;
                case CatSoundEvent.Pat:
                    PlayClip("pat", 0.72f, 0.94f + (float)_rng.NextDouble() * 0.12f);
                    break;
                case CatSoundEvent.Pats:
                    PlayClip("pats", 0.78f, 0.95f + (float)_rng.NextDouble() * 0.10f);
                    break;
                case CatSoundEvent.Rub:
                    PlayClip("rub", 0.55f, 0.95f + (float)_rng.NextDouble() * 0.10f);
                    break;
                case CatSoundEvent.Drop:
                    PlayClip("drop", 0.60f, 0.95f + (float)_rng.NextDouble() * 0.10f);
                    break;
                case CatSoundEvent.Fall:
                    PlayClip("fall", 0.80f, _pitchRate);
                    break;
                case CatSoundEvent.KeyTap:
                    PlayClip("key" + (_rng.Next(1, 3)), 0.42f, 0.92f + (float)_rng.NextDouble() * 0.16f);
                    break;
            }
        }

        public void SetLoop(string loopName, bool active)
        {
            lock (_voiceLock)
            {
                ActiveVoice existing = null;
                for (int i = 0; i < _voices.Count; i++)
                {
                    if (_voices[i].Loop && _voices[i].LoopKey == loopName)
                    {
                        existing = _voices[i];
                        break;
                    }
                }

                if (active && _enabled)
                {
                    float target = loopName == "sleep" ? 0.34f : (loopName == "purr" ? 0.50f : 0.45f);
                    if (existing != null)
                    {
                        existing.TargetGain = target;
                    }
                    else
                    {
                        float[] data;
                        if (_clips.TryGetValue(loopName, out data))
                        {
                            _voices.Add(new ActiveVoice
                            {
                                Samples = data,
                                Position = 0,
                                Rate = (loopName == "roll") ? 1.0 : MathUtil.Lerp(1.0f, _pitchRate, 0.5f),
                                Gain = 0.0f,
                                TargetGain = target,
                                Loop = true,
                                LoopKey = loopName
                            });
                        }
                    }
                }
                else if (existing != null)
                {
                    existing.TargetGain = 0f;
                }
            }
        }

        public void StopAllLoops()
        {
            lock (_voiceLock)
            {
                for (int i = 0; i < _voices.Count; i++)
                {
                    if (_voices[i].Loop) _voices[i].TargetGain = 0f;
                }
            }
        }

        private void PlayClip(string key, float gain, float rate)
        {
            float[] data;
            if (!_clips.TryGetValue(key, out data)) return;

            lock (_voiceLock)
            {
                if (_voices.Count > 16)
                {
                    // Trim oldest non-looping voice
                    for (int i = 0; i < _voices.Count; i++)
                    {
                        if (!_voices[i].Loop)
                        {
                            _voices.RemoveAt(i);
                            break;
                        }
                    }
                }
                _voices.Add(new ActiveVoice
                {
                    Samples = data,
                    Position = 0,
                    Rate = rate,
                    Gain = gain,
                    TargetGain = gain,
                    Loop = false
                });
            }
        }

        private void StartAudioDevice()
        {
            try
            {
                _waveProc = OnWaveOutMessage;
                _bufferEvent = new AutoResetEvent(false);

                WAVEFORMATEX fmt = new WAVEFORMATEX
                {
                    wFormatTag = WAVE_FORMAT_PCM,
                    nChannels = Channels,
                    nSamplesPerSec = SampleRate,
                    wBitsPerSample = 16,
                    nBlockAlign = Channels * 2,
                    nAvgBytesPerSec = SampleRate * Channels * 2,
                    cbSize = 0
                };

                int res = waveOutOpen(out _hWaveOut, WAVE_MAPPER, ref fmt, _waveProc, IntPtr.Zero, CALLBACK_FUNCTION);
                if (res != 0 || _hWaveOut == IntPtr.Zero) return;

                _running = true;
                _mixThread = new Thread(MixerThreadLoop);
                _mixThread.IsBackground = true;
                _mixThread.Priority = ThreadPriority.AboveNormal;
                _mixThread.Start();
            }
            catch
            {
                // Silently tolerate machines without an audio output device
            }
        }

        private void OnWaveOutMessage(IntPtr hwo, int uMsg, IntPtr dwInstance, IntPtr dwParam1, IntPtr dwParam2)
        {
            if (uMsg == WOM_DONE && _bufferEvent != null)
            {
                try { _bufferEvent.Set(); } catch { }
            }
        }

        private void MixerThreadLoop()
        {
            int byteLen = BufferFrames * Channels * 2;
            IntPtr[] hdrPtrs = new IntPtr[BufferCount];
            IntPtr[] dataPtrs = new IntPtr[BufferCount];
            short[] pcm = new short[BufferFrames * Channels];
            bool[] inUse = new bool[BufferCount];

            try
            {
                for (int i = 0; i < BufferCount; i++)
                {
                    dataPtrs[i] = Marshal.AllocHGlobal(byteLen);
                    hdrPtrs[i] = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(WAVEHDR)));
                    WAVEHDR hdr = new WAVEHDR
                    {
                        lpData = dataPtrs[i],
                        dwBufferLength = (uint)byteLen,
                        dwFlags = 0
                    };
                    Marshal.StructureToPtr(hdr, hdrPtrs[i], false);
                    waveOutPrepareHeader(_hWaveOut, hdrPtrs[i], Marshal.SizeOf(typeof(WAVEHDR)));
                }

                while (_running)
                {
                    bool submittedAny = false;
                    for (int i = 0; i < BufferCount; i++)
                    {
                        WAVEHDR hdr = (WAVEHDR)Marshal.PtrToStructure(hdrPtrs[i], typeof(WAVEHDR));
                        bool done = (hdr.dwFlags & 0x00000001) != 0; // WHDR_DONE
                        if (!inUse[i] || done)
                        {
                            RenderMixBuffer(pcm);
                            Marshal.Copy(pcm, 0, dataPtrs[i], pcm.Length);
                            waveOutWrite(_hWaveOut, hdrPtrs[i], Marshal.SizeOf(typeof(WAVEHDR)));
                            inUse[i] = true;
                            submittedAny = true;
                        }
                    }

                    if (!submittedAny)
                    {
                        _bufferEvent.WaitOne(20);
                    }
                }
            }
            catch { }
            finally
            {
                try { waveOutReset(_hWaveOut); } catch { }
                for (int i = 0; i < BufferCount; i++)
                {
                    if (hdrPtrs[i] != IntPtr.Zero)
                    {
                        try { waveOutUnprepareHeader(_hWaveOut, hdrPtrs[i], Marshal.SizeOf(typeof(WAVEHDR))); } catch { }
                        Marshal.FreeHGlobal(hdrPtrs[i]);
                    }
                    if (dataPtrs[i] != IntPtr.Zero) Marshal.FreeHGlobal(dataPtrs[i]);
                }
            }
        }

        private void RenderMixBuffer(short[] pcm)
        {
            float master = _enabled ? _volume : 0f;
            float fadeStep = 1f / (SampleRate * 0.11f);

            lock (_voiceLock)
            {
                if (_voices.Count == 0 || master <= 0.001f)
                {
                    Array.Clear(pcm, 0, pcm.Length);
                    // Still fade out and remove finished voices cleanly
                    for (int v = _voices.Count - 1; v >= 0; v--)
                    {
                        if (!_voices[v].Loop) _voices.RemoveAt(v);
                        else if (_voices[v].TargetGain <= 0.001f) _voices.RemoveAt(v);
                    }
                    return;
                }

                for (int i = 0; i < BufferFrames; i++)
                {
                    float mix = 0f;
                    for (int v = _voices.Count - 1; v >= 0; v--)
                    {
                        ActiveVoice voice = _voices[v];
                        // Smooth gain ramp for loops
                        if (voice.Gain < voice.TargetGain)
                        {
                            voice.Gain = Math.Min(voice.TargetGain, voice.Gain + fadeStep);
                        }
                        else if (voice.Gain > voice.TargetGain)
                        {
                            voice.Gain = Math.Max(voice.TargetGain, voice.Gain - fadeStep);
                        }

                        if (voice.Loop && voice.TargetGain <= 0.0005f && voice.Gain <= 0.0005f)
                        {
                            _voices.RemoveAt(v);
                            continue;
                        }

                        int idx0 = (int)voice.Position;
                        int len = voice.Samples.Length;
                        if (idx0 >= len - 1)
                        {
                            if (voice.Loop)
                            {
                                voice.Position -= len;
                                idx0 = (int)voice.Position;
                                if (idx0 < 0) idx0 = 0;
                            }
                            else
                            {
                                _voices.RemoveAt(v);
                                continue;
                            }
                        }

                        int idx1 = (idx0 + 1) % len;
                        float frac = (float)(voice.Position - idx0);
                        float sample = voice.Samples[idx0] * (1f - frac) + voice.Samples[idx1] * frac;
                        mix += sample * voice.Gain;
                        voice.Position += voice.Rate;
                    }

                    // Soft tanh clipper for warm distortion-free headroom
                    float outVal = (float)Math.Tanh(mix * master * 1.15f);
                    short s16 = (short)(MathUtil.Clamp(outVal, -1f, 1f) * 32000f);
                    pcm[i * 2] = s16;
                    pcm[i * 2 + 1] = s16;
                }
            }
        }

        // ---- Rich Procedural Feline Sound Synthesis ----

        private void BuildProceduralSoundBank()
        {
            // 4 expressive formant-filtered cute cat meows
            _clips["meow1"] = SynthMeow(0.46f, 540f, 790f, 490f, 0.90f, 101);
            _clips["meow2"] = SynthMeow(0.38f, 610f, 860f, 560f, 0.85f, 202);
            _clips["meow3"] = SynthMeow(0.52f, 490f, 740f, 440f, 0.92f, 303);
            _clips["meow4"] = SynthMeow(0.34f, 640f, 820f, 600f, 0.80f, 404);

            // 2 soft gentle cute kitten mews
            _clips["mew1"] = SynthMeow(0.24f, 710f, 890f, 680f, 0.60f, 505);
            _clips["mew2"] = SynthMeow(0.21f, 760f, 940f, 720f, 0.58f, 606);

            // Tactile soft paw taps & creamy mechanical keyboard keycaps
            _clips["pat"] = SynthPat(false);
            _clips["pats"] = SynthPat(true);
            _clips["key1"] = SynthKeyTap(11);
            _clips["key2"] = SynthKeyTap(29);

            // Drag / drop sounds
            _clips["rub"] = SynthRub();
            _clips["drop"] = SynthDrop();

            // Spin and fall tumble
            _clips["fall"] = SynthFall();

            // Seamless looping purr, sleep breath, and roll
            _clips["purr"] = SynthPurrLoop(2.4f, 25.5f, 0.95f);
            _clips["sleep"] = SynthPurrLoop(3.6f, 22.0f, 0.50f);
            _clips["roll"] = SynthRollLoop(0.56f);
        }

        // Formant-filtered glottal feline vocal synthesizer ("m-ee-aa-ow")
        private static float[] SynthMeow(float durSec, float fStart, float fPeak, float fEnd, float brightness, int seed)
        {
            int n = (int)(SampleRate * durSec);
            float[] buf = new float[n];
            Random rng = new Random(seed);

            double phase = 0;
            // Two cascaded bandpass resonators for vocal tract formants F1 & F2
            float y1a = 0, y2a = 0, x1a = 0, x2a = 0;
            float y1b = 0, y2b = 0, x1b = 0, x2b = 0;

            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                // Pitch contour: rises smoothly to peak around u=0.35 then glides downward
                float f0;
                if (u < 0.35f)
                {
                    float t = MathUtil.EaseInOutSine(u / 0.35f);
                    f0 = MathUtil.Lerp(fStart, fPeak, t);
                }
                else
                {
                    float t = MathUtil.EaseInOutSine((u - 0.35f) / 0.65f);
                    f0 = MathUtil.Lerp(fPeak, fEnd, t);
                }
                // Gentle natural vocal vibrato
                f0 *= 1.0f + 0.018f * (float)Math.Sin(u * MathUtil.TWO_PI * 6.5f);

                phase += f0 / SampleRate;
                if (phase >= 1.0) phase -= 1.0;

                // Soft glottal pulse (rich in warm harmonics, not harsh sawtooth)
                float glottal =
                    0.55f * (float)Math.Sin(phase * MathUtil.TWO_PI) +
                    0.34f * (float)Math.Sin(phase * MathUtil.TWO_PI * 2.0) +
                    0.20f * (float)Math.Sin(phase * MathUtil.TWO_PI * 3.0) +
                    0.11f * (float)Math.Sin(phase * MathUtil.TWO_PI * 4.0) +
                    0.05f * (float)Math.Sin(phase * MathUtil.TWO_PI * 5.0);

                // Subtle airy feline breath noise
                float breath = ((float)rng.NextDouble() * 2f - 1f) * 0.08f * brightness;
                float src = glottal + breath;

                // Time-varying formant trajectory: nasal "m" -> open "e/a" -> rounded "o/w"
                float f1 = (u < 0.16f) ? MathUtil.Lerp(420f, 820f, u / 0.16f)
                         : (u < 0.65f) ? MathUtil.Lerp(820f, 940f, (u - 0.16f) / 0.49f)
                                       : MathUtil.Lerp(940f, 520f, (u - 0.65f) / 0.35f);

                float f2 = (u < 0.25f) ? MathUtil.Lerp(1300f, 2250f, u / 0.25f)
                         : (u < 0.65f) ? MathUtil.Lerp(2250f, 1650f, (u - 0.25f) / 0.40f)
                                       : MathUtil.Lerp(1650f, 1050f, (u - 0.65f) / 0.35f);

                float outF1 = RunBandpass(src, f1, 4.2f, ref x1a, ref x2a, ref y1a, ref y2a);
                float outF2 = RunBandpass(src, f2, 5.5f, ref x1b, ref x2b, ref y1b, ref y2b);

                // Natural amplitude envelope
                float env = MathUtil.SmoothStep(0f, 0.12f, u) * (1f - MathUtil.SmoothStep(0.72f, 1.0f, u));
                buf[i] = (outF1 * 0.72f + outF2 * 0.42f * brightness + glottal * 0.18f) * env * 0.82f;
            }
            return buf;
        }

        private static float RunBandpass(float x, float fc, float q, ref float x1, ref float x2, ref float y1, ref float y2)
        {
            float w0 = MathUtil.TWO_PI * fc / SampleRate;
            float alpha = (float)Math.Sin(w0) / (2f * q);
            float cosW0 = (float)Math.Cos(w0);
            float a0 = 1f + alpha;
            float b0 = alpha / a0;
            float b2 = -alpha / a0;
            float a1 = (-2f * cosW0) / a0;
            float a2 = (1f - alpha) / a0;

            float y = b0 * x + b2 * x2 - a1 * y1 - a2 * y2;
            x2 = x1; x1 = x;
            y2 = y1; y1 = y;
            return y;
        }

        private static float[] SynthPat(bool doubleTap)
        {
            float dur = doubleTap ? 0.16f : 0.09f;
            int n = (int)(SampleRate * dur);
            float[] buf = new float[n];
            Random rng = new Random(doubleTap ? 77 : 71);

            AddSinglePat(buf, 0, rng, 1.0f);
            if (doubleTap)
            {
                AddSinglePat(buf, (int)(SampleRate * 0.055f), rng, 0.85f);
            }
            return buf;
        }

        private static void AddSinglePat(float[] buf, int offset, Random rng, float amp)
        {
            int len = Math.Min(buf.Length - offset, (int)(SampleRate * 0.085f));
            double ph = 0;
            float lp = 0;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float f = 195f * (float)Math.Exp(-t * 48f) + 65f;
                ph += f / SampleRate;
                float thump = (float)Math.Sin(ph * MathUtil.TWO_PI) * (float)Math.Exp(-t * 46f);
                float noise = ((float)rng.NextDouble() * 2f - 1f);
                lp = lp * 0.82f + noise * 0.18f;
                float tap = lp * (float)Math.Exp(-t * 95f) * 0.45f;
                buf[offset + i] += (thump * 0.65f + tap) * amp;
            }
        }

        private static float[] SynthKeyTap(int seed)
        {
            // Warm creamy mechanical keyboard switch thock (short crisp click + muted wooden case resonance)
            int n = (int)(SampleRate * 0.055f);
            float[] buf = new float[n];
            Random rng = new Random(seed);
            double ph = 0;
            float lp = 0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float f = 320f * (float)Math.Exp(-t * 95f) + 145f;
                ph += f / SampleRate;
                float body = (float)Math.Sin(ph * MathUtil.TWO_PI) * (float)Math.Exp(-t * 85f) * 0.55f;
                float nRaw = (float)rng.NextDouble() * 2f - 1f;
                lp = lp * 0.55f + nRaw * 0.45f;
                float click = lp * (float)Math.Exp(-t * 210f) * 0.65f;
                buf[i] = body + click;
            }
            return buf;
        }

        private static float[] SynthRub()
        {
            int n = (int)(SampleRate * 0.18f);
            float[] buf = new float[n];
            Random rng = new Random(81);
            float lp1 = 0, lp2 = 0;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float noise = (float)rng.NextDouble() * 2f - 1f;
                lp1 = lp1 * 0.90f + noise * 0.10f;
                lp2 = lp2 * 0.96f + lp1 * 0.04f;
                float env = MathUtil.SmoothStep(0f, 0.25f, u) * (1f - MathUtil.SmoothStep(0.6f, 1.0f, u));
                buf[i] = (lp1 - lp2) * env * 1.4f;
            }
            return buf;
        }

        private static float[] SynthDrop()
        {
            int n = (int)(SampleRate * 0.11f);
            float[] buf = new float[n];
            double ph = 0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float f = 260f + 220f * (1f - (float)Math.Exp(-t * 32f));
                ph += f / SampleRate;
                float env = (float)Math.Exp(-t * 36f) * MathUtil.SmoothStep(0f, 0.008f, t);
                buf[i] = (float)Math.Sin(ph * MathUtil.TWO_PI) * env * 0.48f;
            }
            return buf;
        }

        private static float[] SynthFall()
        {
            int n = (int)(SampleRate * 0.72f);
            float[] buf = new float[n];
            Random rng = new Random(99);
            double ph = 0;
            double phChirp = 0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                // Playful descending cartoon spin-whistle [0..0.34s]
                float v = 0f;
                if (t < 0.36f)
                {
                    float u = t / 0.36f;
                    float f = MathUtil.Lerp(780f, 220f, u * u) + (float)Math.Sin(t * 48f) * 35f;
                    ph += f / SampleRate;
                    float env = MathUtil.SmoothStep(0f, 0.08f, u) * (1f - MathUtil.SmoothStep(0.8f, 1.0f, u));
                    v += (float)Math.Sin(ph * MathUtil.TWO_PI) * env * 0.32f;
                }
                // Soft pillowy landing thump at t=0.35s
                if (t >= 0.34f && t < 0.50f)
                {
                    float lt = t - 0.34f;
                    float f = 140f * (float)Math.Exp(-lt * 32f) + 48f;
                    phChirp += f / SampleRate;
                    v += (float)Math.Sin(phChirp * MathUtil.TWO_PI) * (float)Math.Exp(-lt * 26f) * 0.55f;
                }
                // Little dizzy sparkle chirp at t=0.45..0.68s
                if (t >= 0.44f)
                {
                    float dt = t - 0.44f;
                    float f = 920f + (float)Math.Sin(dt * 38f) * 140f;
                    float env = MathUtil.SmoothStep(0f, 0.03f, dt) * (float)Math.Exp(-dt * 9f);
                    v += (float)Math.Sin(dt * f * MathUtil.TWO_PI) * env * 0.16f;
                }
                // Subtle soft tumble air
                float nSample = ((float)rng.NextDouble() * 2f - 1f) * 0.02f;
                buf[i] = v + nSample * (float)Math.Exp(-t * 3f);
            }
            return buf;
        }

        // Seamless chest-resonance feline purr loop
        private static float[] SynthPurrLoop(float durSec, float purrHz, float intensity)
        {
            int n = (int)(SampleRate * durSec);
            float[] buf = new float[n];
            Random rng = new Random((int)(purrHz * 100));

            // Integer cycle counts ensure 100% click-free seamless loop!
            int purrCycles = Math.Max(1, (int)Math.Round(durSec * purrHz));
            int breathCycles = Math.Max(1, (int)Math.Round(durSec / 1.5f));

            float lp1 = 0, lp2 = 0;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float noise = (float)rng.NextDouble() * 2f - 1f;
                // Warm low-pass chest resonance (~160..320Hz)
                lp1 = lp1 * 0.945f + noise * 0.055f;
                lp2 = lp2 * 0.960f + lp1 * 0.040f;

                float purrPulse = 0.55f + 0.45f * (float)Math.Sin(u * MathUtil.TWO_PI * purrCycles);
                float purrTone = (float)Math.Sin(u * MathUtil.TWO_PI * purrCycles * 2f) * 0.14f
                               + (float)Math.Sin(u * MathUtil.TWO_PI * purrCycles * 3f) * 0.08f;
                float breathEnv = 0.55f + 0.45f * (float)Math.Sin(u * MathUtil.TWO_PI * breathCycles);

                buf[i] = (lp2 * 4.2f * purrPulse + purrTone * purrPulse) * breathEnv * intensity;
            }
            return buf;
        }

        // Seamless woolly roll whoosh loop
        private static float[] SynthRollLoop(float durSec)
        {
            int n = (int)(SampleRate * durSec);
            float[] buf = new float[n];
            Random rng = new Random(123);
            float lp1 = 0, lp2 = 0;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float noise = (float)rng.NextDouble() * 2f - 1f;
                lp1 = lp1 * 0.91f + noise * 0.09f;
                lp2 = lp2 * 0.97f + lp1 * 0.03f;
                float swoosh = 0.45f + 0.55f * (float)Math.Sin(u * MathUtil.TWO_PI * 2f);
                buf[i] = (lp1 - lp2) * swoosh * 1.45f;
            }
            return buf;
        }

        // Allows users to drop custom .wav files into a local "sounds/" folder to override any sound
        private void LoadOptionalUserOverrides()
        {
            try
            {
                string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "sounds");
                if (!Directory.Exists(dir)) return;
                foreach (string file in Directory.GetFiles(dir, "*.wav"))
                {
                    string key = Path.GetFileNameWithoutExtension(file).ToLowerInvariant();
                    float[] wav = TryReadPcmWav(file);
                    if (wav != null && wav.Length > 0)
                    {
                        _clips[key] = wav;
                    }
                }
            }
            catch { }
        }

        private static float[] TryReadPcmWav(string path)
        {
            try
            {
                using (FileStream fs = File.OpenRead(path))
                using (BinaryReader br = new BinaryReader(fs))
                {
                    if (new string(br.ReadChars(4)) != "RIFF") return null;
                    br.ReadInt32();
                    if (new string(br.ReadChars(4)) != "WAVE") return null;

                    int channels = 1;
                    int bits = 16;
                    while (fs.Position < fs.Length - 8)
                    {
                        string chunk = new string(br.ReadChars(4));
                        int size = br.ReadInt32();
                        if (chunk == "fmt ")
                        {
                            ushort tag = br.ReadUInt16();
                            channels = br.ReadUInt16();
                            br.ReadInt32(); // sample rate
                            br.ReadInt32(); // byte rate
                            br.ReadUInt16(); // block align
                            bits = br.ReadUInt16();
                            if (size > 16) br.ReadBytes(size - 16);
                            if (tag != 1 || bits != 16) return null;
                        }
                        else if (chunk == "data")
                        {
                            int frames = size / (channels * 2);
                            float[] samples = new float[frames];
                            for (int i = 0; i < frames; i++)
                            {
                                float acc = 0f;
                                for (int c = 0; c < channels; c++) acc += br.ReadInt16() / 32768f;
                                samples[i] = acc / channels;
                            }
                            return samples;
                        }
                        else
                        {
                            fs.Seek(size, SeekOrigin.Current);
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _running = false;
            if (_bufferEvent != null)
            {
                try { _bufferEvent.Set(); } catch { }
            }
            if (_mixThread != null && _mixThread.IsAlive)
            {
                _mixThread.Join(300);
            }
            if (_hWaveOut != IntPtr.Zero)
            {
                try { waveOutClose(_hWaveOut); } catch { }
                _hWaveOut = IntPtr.Zero;
            }
            if (_bufferEvent != null)
            {
                _bufferEvent.Dispose();
                _bufferEvent = null;
            }
        }
    }
}
