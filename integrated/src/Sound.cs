using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace OneClickShot
{
    public static class SoundPlayerEx
    {
        private const uint SND_MEMORY = 0x0004;
        private const uint SND_ASYNC = 0x0001;
        private const uint SND_SYNC = 0x0000;
        private const uint SND_NODEFAULT = 0x0002;

        [DllImport("winmm.dll", SetLastError = true)]
        private static extern bool PlaySound(byte[] pszSound, IntPtr hmod, uint fdwSound);

        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        private static extern int mciSendString(string command, StringBuilder buffer, int bufferSize, IntPtr hwndCallback);

        public static void Play(AppConfig cfg, bool waitIfNoOsd)
        {
            if (cfg == null || !cfg.SoundEnabled) return;
            double vol = Math.Max(0.1, Math.Min(1.0, cfg.VolumePercent / 100.0));

            if (string.Equals(cfg.SoundPreset, "custom", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(cfg.CustomSoundPath) &&
                File.Exists(cfg.CustomSoundPath))
            {
                PlayCustomAudio(cfg.CustomSoundPath, cfg.VolumePercent, waitIfNoOsd);
                return;
            }

            byte[] wav = SynthesizePreset(cfg.SoundPreset, vol);
            uint flags = SND_MEMORY | SND_NODEFAULT | (waitIfNoOsd ? SND_SYNC : SND_ASYNC);
            PlaySound(wav, IntPtr.Zero, flags);
        }

        private static void PlayCustomAudio(string path, int volumePercent, bool wait)
        {
            try
            {
                string alias = "oneshot_snd_" + (Environment.TickCount & 0xFFFF);
                mciSendString("close " + alias, null, 0, IntPtr.Zero);
                if (mciSendString("open \"" + path + "\" alias " + alias, null, 0, IntPtr.Zero) == 0)
                {
                    int mciVol = Math.Max(0, Math.Min(1000, volumePercent * 10));
                    mciSendString("setaudio " + alias + " volume to " + mciVol, null, 0, IntPtr.Zero);
                    if (wait)
                    {
                        mciSendString("play " + alias + " wait", null, 0, IntPtr.Zero);
                        mciSendString("close " + alias, null, 0, IntPtr.Zero);
                    }
                    else
                    {
                        mciSendString("play " + alias, null, 0, IntPtr.Zero);
                    }
                    return;
                }
            }
            catch { }

            // Fallback to built-in shutter click if custom audio failed to open
            byte[] wav = SynthesizePreset("shutter", Math.Max(0.1, Math.Min(1.0, volumePercent / 100.0)));
            PlaySound(wav, IntPtr.Zero, SND_MEMORY | SND_NODEFAULT | (wait ? SND_SYNC : SND_ASYNC));
        }

        private static byte[] SynthesizePreset(string preset, double volume)
        {
            const int sampleRate = 44100;
            string p = (preset ?? "shutter").ToLowerInvariant();
            int durationMs = (p == "minimal_click") ? 75 : (p == "crisp_dual" ? 165 : 105);
            int numSamples = (sampleRate * durationMs) / 1000;
            int dataBytes = numSamples * 2;
            byte[] wav = new byte[44 + dataBytes];

            Encoding.ASCII.GetBytes("RIFF").CopyTo(wav, 0);
            BitConverter.GetBytes(36 + dataBytes).CopyTo(wav, 4);
            Encoding.ASCII.GetBytes("WAVEfmt ").CopyTo(wav, 8);
            BitConverter.GetBytes(16).CopyTo(wav, 16);
            BitConverter.GetBytes((short)1).CopyTo(wav, 20);
            BitConverter.GetBytes((short)1).CopyTo(wav, 22);
            BitConverter.GetBytes(sampleRate).CopyTo(wav, 24);
            BitConverter.GetBytes(sampleRate * 2).CopyTo(wav, 28);
            BitConverter.GetBytes((short)2).CopyTo(wav, 32);
            BitConverter.GetBytes((short)16).CopyTo(wav, 34);
            Encoding.ASCII.GetBytes("data").CopyTo(wav, 36);
            BitConverter.GetBytes(dataBytes).CopyTo(wav, 40);

            var rng = new Random(2026);
            for (int i = 0; i < numSamples; i++)
            {
                double t = i / (double)sampleRate;
                double s = 0.0;
                if (p == "minimal_click")
                {
                    // Ultra-clean short percussive tick
                    double env = Math.Exp(-t * 140.0);
                    s = (Math.Sin(2.0 * Math.PI * 1680.0 * t) * 0.55 + Math.Sin(2.0 * Math.PI * 3360.0 * t) * 0.25) * env;
                }
                else if (p == "crisp_dual")
                {
                    // Clean dual-tone chime (like audio switcher crisp_dual)
                    double env1 = Math.Exp(-t * 48.0);
                    s += Math.Sin(2.0 * Math.PI * 1046.5 * t) * 0.45 * env1;
                    if (t > 0.055)
                    {
                        double t2 = t - 0.055;
                        s += Math.Sin(2.0 * Math.PI * 1568.0 * t2) * 0.50 * Math.Exp(-t2 * 38.0);
                    }
                }
                else
                {
                    // Camera shutter: crisp mechanical transient + airy harmonic
                    double noise = (rng.NextDouble() * 2.0 - 1.0);
                    double click1 = noise * 0.34 * Math.Exp(-t * 240.0);
                    double click2 = (t > 0.028) ? noise * 0.22 * Math.Exp(-(t - 0.028) * 190.0) : 0.0;
                    double chime = Math.Sin(2.0 * Math.PI * 1380.0 * t) * 0.32 * Math.Exp(-t * 88.0);
                    s = click1 + click2 + chime;
                }

                // Soft limiter
                s = Math.Tanh(s * 1.15) * volume;
                if (s > 1.0) s = 1.0;
                if (s < -1.0) s = -1.0;
                short pcm = (short)(s * 32767.0);
                wav[44 + i * 2] = (byte)(pcm & 0xFF);
                wav[44 + i * 2 + 1] = (byte)((pcm >> 8) & 0xFF);
            }
            return wav;
        }
    }
}
