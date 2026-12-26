#if ANDROID
namespace ChristmasBox.Services;

internal static class SuccessSound
{
    public static async Task PlayAsync(CancellationToken cancellationToken)
    {
        const int sampleRate = 44100;
        const double noteDuration = 0.48;
        const double noteSpacing = 0.16;
        double[] frequencies = [523.25, 659.25, 783.99];
        var duration = noteDuration + noteSpacing * (frequencies.Length - 1);
        var samples = new short[(int)(sampleRate * duration)];
        for (var i = 0; i < samples.Length; i++)
        {
            var time = (double)i / sampleRate;
            double value = 0;
            for (var note = 0; note < frequencies.Length; note++)
            {
                var elapsed = time - note * noteSpacing;
                if (elapsed < 0 || elapsed >= noteDuration)
                {
                    continue;
                }
                var attack = Math.Min(1, elapsed / 0.01);
                var decay = 1 - elapsed / noteDuration;
                var phase = 2 * Math.PI * frequencies[note] * elapsed;
                value += attack * decay * decay * (Math.Sin(phase) + 0.2 * Math.Sin(2 * phase));
            }
            samples[i] = (short)(value * 0.24 * short.MaxValue);
        }

        using var attributesBuilder = new Android.Media.AudioAttributes.Builder();
        attributesBuilder.SetUsage(Android.Media.AudioUsageKind.Media);
        attributesBuilder.SetContentType(Android.Media.AudioContentType.Sonification);
        using var attributes = attributesBuilder.Build();
        using var formatBuilder = new Android.Media.AudioFormat.Builder();
        formatBuilder.SetSampleRate(sampleRate);
        formatBuilder.SetChannelMask(Android.Media.ChannelOut.Mono);
        formatBuilder.SetEncoding(Android.Media.Encoding.Pcm16bit);
        using var format = formatBuilder.Build();
        using var audio = new Android.Media.AudioTrack(attributes, format, samples.Length * sizeof(short),
            Android.Media.AudioTrackMode.Static, Android.Media.AudioManager.AudioSessionIdGenerate);
        try
        {
            if (audio.State == Android.Media.AudioTrackState.Uninitialized
                || audio.Write(samples, 0, samples.Length) != samples.Length
                || audio.State != Android.Media.AudioTrackState.Initialized)
            {
                throw new InvalidOperationException("Het succesgeluid kon niet worden voorbereid.");
            }
            cancellationToken.ThrowIfCancellationRequested();
            audio.Play();
            await Task.Delay(TimeSpan.FromSeconds(duration), cancellationToken);
        }
        finally
        {
            audio.Release();
        }
    }
}
#endif
