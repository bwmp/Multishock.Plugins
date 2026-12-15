namespace SpeechToText.Services;

internal sealed class VoiceActivityDetector(int maximumDurationMs, double silenceThreshold)
{
    internal const int SampleRate = 16000;
    private const int FrameMs = 20;
    private const int FrameSize = SampleRate * FrameMs / 1000;
    private const int PreRollFrames = 200 / FrameMs;
    private const int EndPauseFrames = 400 / FrameMs;
    private readonly float[] _buffer = new float[maximumDurationMs / FrameMs * FrameSize];
    private int _position;
    private int _frames;
    private int _voicedFrames;
    private int _quietFrames;
    private bool _speaking;

    internal float[]? AddSample(float sample)
    {
        _buffer[_position++] = sample;
        if (_position % FrameSize != 0)
            return null;

        var voiced = IsVoiced(_buffer.AsSpan(_position - FrameSize, FrameSize));
        if (_position == _buffer.Length)
            _position = 0;

        _frames++;
        if (!_speaking)
        {
            _frames = Math.Min(_frames, PreRollFrames);
            _voicedFrames = voiced ? _voicedFrames + 1 : 0;
            if (_voicedFrames < 2)
                return null;

            _speaking = true;
        }

        _quietFrames = voiced ? 0 : _quietFrames + 1;
        var length = _frames * FrameSize;
        if (_quietFrames < EndPauseFrames && length < _buffer.Length)
            return null;

        // Whisper needs at least one second, even for a single short word.
        var phrase = new float[Math.Max(length, SampleRate)];
        var start = (_position - length + _buffer.Length) % _buffer.Length;
        var first = Math.Min(length, _buffer.Length - start);
        _buffer.AsSpan(start, first).CopyTo(phrase);
        _buffer.AsSpan(0, length - first).CopyTo(phrase.AsSpan(first));
        _frames = _voicedFrames = _quietFrames = 0;
        _speaking = false;
        return phrase;
    }

    private bool IsVoiced(ReadOnlySpan<float> frame)
    {
        // Average down to 4 kHz and remove DC before checking for a repeating pitch.
        Span<double> signal = stackalloc double[FrameSize / 4];
        double mean = 0;
        for (var i = 0; i < signal.Length; i++)
        {
            var j = i * 4;
            signal[i] = (frame[j] + frame[j + 1] + frame[j + 2] + frame[j + 3]) / 4;
            mean += signal[i];
        }

        mean /= signal.Length;
        double energy = 0;
        for (var i = 0; i < signal.Length; i++)
        {
            signal[i] -= mean;
            energy += signal[i] * signal[i];
        }

        if (energy < silenceThreshold * silenceThreshold * signal.Length)
            return false;

        // Normalized autocorrelation over pitch periods of 2 to 13 ms.
        double left = energy, right = energy;
        var crossedZero = false;
        for (var lag = 1; lag <= 52; lag++)
        {
            left -= signal[^lag] * signal[^lag];
            right -= signal[lag - 1] * signal[lag - 1];

            double correlation = 0;
            for (var i = lag; i < signal.Length; i++)
                correlation += signal[i] * signal[i - lag];

            crossedZero |= correlation < 0;
            if (lag >= 8 && crossedZero && correlation > 0.65 * Math.Sqrt(left * right))
                return true;
        }

        return false;
    }
}
