using System;
using System.IO;
using System.Media;

namespace MentumLauncher
{
    /// <summary>
    /// Carillón navideño sintetizado en memoria — sin assets externos.
    /// Tres campanadas ascendentes (Do-Mi-Sol) con timbre de campana.
    /// </summary>
    public static class ChristmasChime
    {
        private static SoundPlayer? _activePlayer;

        public static void Play()
        {
            try
            {
                byte[] wav = BuildChimeWav();
                var ms = new MemoryStream(wav);
                var player = new SoundPlayer(ms);
                player.Load();  // carga el stream en memoria → seguro de disponer

                // Detener cualquier campanada anterior que siga sonando
                try { _activePlayer?.Stop(); _activePlayer?.Dispose(); } catch { }
                _activePlayer = player;

                player.Play();  // asíncrono, en su propio hilo
            }
            catch
            {
                // Si algo falla (audio bloqueado, dispositivo ocupado, etc.), silencio.
            }
        }

        private static byte[] BuildChimeWav()
        {
            const int sampleRate = 44100;
            const double totalDuration = 0.9;   // segundos
            int totalSamples = (int)(sampleRate * totalDuration);

            // Acumulador en int para evitar overflow al sumar armónicos
            int[] acc = new int[totalSamples];

            // Tres campanadas ascendentes: Do5, Mi5, Sol5 (arpegio mayor)
            double[] freqs = { 523.25, 659.25, 783.99 };
            double[] startTimes = { 0.0, 0.18, 0.36 };
            const double noteDuration = 0.5;

            for (int n = 0; n < freqs.Length; n++)
            {
                int start = (int)(startTimes[n] * sampleRate);
                int len = (int)(noteDuration * sampleRate);
                double f = freqs[n];

                for (int i = 0; i < len && start + i < totalSamples; i++)
                {
                    double t = (double)i / sampleRate;

                    // Ataque de 5 ms + decaimiento exponencial (como una campana)
                    double attack = Math.Min(1.0, t / 0.005);
                    double decay = Math.Exp(-t * 6.0);
                    double env = attack * decay;

                    // Timbre de campana: fundamental + armónicos con decaimiento más rápido
                    double v = Math.Sin(2 * Math.PI * f * t)
                             + Math.Sin(2 * Math.PI * f * 2.0 * t) * 0.35 * Math.Exp(-t * 12.0)
                             + Math.Sin(2 * Math.PI * f * 3.0 * t) * 0.15 * Math.Exp(-t * 18.0);

                    v *= env * 0.28;
                    acc[start + i] += (int)(v * short.MaxValue);
                }
            }

            // Fade-out global en los últimos 150 ms para evitar clic al terminar
            int fadeStart = (int)(totalSamples * 0.85);
            for (int i = fadeStart; i < totalSamples; i++)
            {
                double k = (double)(totalSamples - i) / (totalSamples - fadeStart);
                acc[i] = (int)(acc[i] * k);
            }

            // Clamp a rango de short (por si las 3 notas se solaparan con armónicos)
            short[] samples = new short[totalSamples];
            for (int i = 0; i < totalSamples; i++)
            {
                int v = acc[i];
                if (v > short.MaxValue) v = short.MaxValue;
                else if (v < short.MinValue) v = short.MinValue;
                samples[i] = (short)v;
            }

            return WriteWav(samples, sampleRate);
        }

        // ═══ Escritura manual de un WAV PCM 16-bit mono ═══
        private static byte[] WriteWav(short[] samples, int sampleRate)
        {
            int dataSize = samples.Length * 2;
            byte[] wav = new byte[44 + dataSize];

            WriteAscii(wav, 0, "RIFF");
            WriteInt(wav, 4, 36 + dataSize);
            WriteAscii(wav, 8, "WAVE");
            WriteAscii(wav, 12, "fmt ");
            WriteInt(wav, 16, 16);              // tamaño del chunk fmt
            WriteShort(wav, 20, 1);             // formato PCM
            WriteShort(wav, 22, 1);             // mono
            WriteInt(wav, 24, sampleRate);
            WriteInt(wav, 28, sampleRate * 2);  // byte rate
            WriteShort(wav, 32, 2);             // block align
            WriteShort(wav, 34, 16);            // bits por muestra
            WriteAscii(wav, 36, "data");
            WriteInt(wav, 40, dataSize);

            for (int i = 0; i < samples.Length; i++)
            {
                wav[44 + i * 2] = (byte)(samples[i] & 0xFF);
                wav[44 + i * 2 + 1] = (byte)((samples[i] >> 8) & 0xFF);
            }

            return wav;
        }

        private static void WriteAscii(byte[] buf, int offset, string s)
        {
            for (int i = 0; i < s.Length; i++) buf[offset + i] = (byte)s[i];
        }

        private static void WriteInt(byte[] buf, int offset, int v)
        {
            buf[offset] = (byte)(v & 0xFF);
            buf[offset + 1] = (byte)((v >> 8) & 0xFF);
            buf[offset + 2] = (byte)((v >> 16) & 0xFF);
            buf[offset + 3] = (byte)((v >> 24) & 0xFF);
        }

        private static void WriteShort(byte[] buf, int offset, short v)
        {
            buf[offset] = (byte)(v & 0xFF);
            buf[offset + 1] = (byte)((v >> 8) & 0xFF);
        }
    }
}