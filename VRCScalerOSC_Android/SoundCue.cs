using Android.Content;
using Android.Media;
using Android.Util;

namespace VRCScalerOSC_Android
{
    /// <summary>
    /// Short sounds for events in the background. PICO OS shows neither notifications nor toasts of an application
    /// without an open window.
    /// </summary>
    public static class SoundCue
    {
        private const int SampleRate = 44100;
        private const double ToneSeconds = 0.16;
        private const double Volume = 0.35;

        /// <summary>Two rising tones.</summary>
        public static Task PlayConnected(Context context) => Play(context, 659.3, 987.8);

        /// <summary>Two falling tones.</summary>
        public static Task PlayClosed(Context context) => Play(context, 987.8, 659.3);

        /// <summary>Completes when the sound has ended. Does nothing when sounds are turned off.</summary>
        private static async Task Play(Context context, params double[] frequencies)
        {
            if (!AppPreferences.GetSound(context))
            {
                return;
            }
            try
            {
                short[] samples = CreateSamples(frequencies);
                using AudioTrack track = new AudioTrack.Builder()
                    .SetAudioAttributes(new AudioAttributes.Builder()
                        .SetUsage(AudioUsageKind.Media)!
                        .SetContentType(AudioContentType.Sonification)!
                        .Build()!)
                    .SetAudioFormat(new AudioFormat.Builder()
                        .SetEncoding(Encoding.Pcm16bit)!
                        .SetSampleRate(SampleRate)!
                        .SetChannelMask(ChannelOut.Mono)!
                        .Build()!)
                    .SetTransferMode(AudioTrackMode.Static)
                    .SetBufferSizeInBytes(samples.Length * sizeof(short))
                    .Build();
                track.Write(samples, 0, samples.Length);
                track.Play();
                await Task.Delay(TimeSpan.FromSeconds((double)samples.Length / SampleRate + 0.3));
                track.Release();
            }
            catch (Exception ex)
            {
                // A missing sound must not stop the scaler.
                Log.Warn("VRCScalerOSC", $"Sound: {ex.Message}");
            }
        }

        private static short[] CreateSamples(double[] frequencies)
        {
            int toneLength = (int)(SampleRate * ToneSeconds);
            short[] samples = new short[toneLength * frequencies.Length];
            for (int i = 0; i < samples.Length; i++)
            {
                double position = (double)(i % toneLength) / toneLength;
                // Fades in and out, otherwise every tone starts and ends with a click.
                double envelope = Math.Sin(Math.PI * position);
                double wave = Math.Sin(2 * Math.PI * frequencies[i / toneLength] * i / SampleRate);
                samples[i] = (short)(short.MaxValue * Volume * envelope * wave);
            }
            return samples;
        }
    }
}
