using SpeechToText.Services;

namespace PortablePlugins.Tests;

public sealed class VoiceActivityTests
{
    private readonly VoiceActivityDetector _detector = new(3500, 0.0015);

    [Fact]
    public void IgnoresSilenceClicksQuietSpeechAndBroadbandNoise()
    {
        var random = new Random(42);
        Assert.Empty(Feed(4000, _ => 0));
        Assert.Empty(Feed(1000, i => i == 500 ? 1 : 0));
        Assert.Empty(Feed(1000, i => Voice(i) * 0.001f));
        Assert.Empty(Feed(5000, _ => random.NextSingle() - 0.5f));
        Assert.Empty(Feed(500, _ => 0));
    }

    [Fact]
    public void PreservesOnsetAcrossBufferWrapAndBridgesBriefPauses()
    {
        Assert.Empty(Feed(3440, _ => 0));
        Assert.Empty(Feed(300, Voice));
        Assert.Empty(Feed(300, _ => 0));
        Assert.Empty(Feed(300, Voice));
        Assert.Empty(Feed(380, _ => 0));
        var phrase = Assert.Single(Feed(20, _ => 0));
        Assert.Equal(1460 * 16, phrase.Length);
        Assert.Equal(Voice(5), phrase[160 * 16 + 5]);
        Assert.Equal(Voice(5), phrase[760 * 16 + 5]);
        Assert.Empty(Feed(4000, _ => 0));
    }

    [Fact]
    public void PadsShortWordsAndSeparatesPhrases()
    {
        for (var i = 0; i < 2; i++)
        {
            Assert.Empty(Feed(160, Voice));
            var phrase = Assert.Single(Feed(400, _ => 0));
            Assert.Equal(16000, phrase.Length);
            Assert.Equal(Voice(5), phrase[5]);
            Assert.Equal(0, phrase[^1]);
        }
    }

    [Fact]
    public void CapsContinuousSpeechWithoutRepeatingAudio()
    {
        var chunks = Feed(7000, i => i < 3500 * 16 ? Voice(i) : Voice(i) / 2);
        Assert.Equal(2, chunks.Count);
        Assert.All(chunks, chunk => Assert.Equal(3500 * 16, chunk.Length));
        Assert.Equal(Voice(5) / 2, chunks[1][5], 5);
        Assert.Empty(Feed(600, _ => 0));
    }

    private List<float[]> Feed(int milliseconds, Func<int, float> sample)
    {
        List<float[]> chunks = [];
        for (var i = 0; i < milliseconds * 16; i++)
            if (_detector.AddSample(sample(i)) is { } phrase)
                chunks.Add(phrase);
        return chunks;
    }

    private static float Voice(int i) => (float)(0.2 * Math.Sin(2 * Math.PI * 200 * i / 16000));
}
