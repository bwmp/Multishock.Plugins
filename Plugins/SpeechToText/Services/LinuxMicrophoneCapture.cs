using System.Diagnostics;
using NAudio.Wave;

namespace SpeechToText.Services;

public sealed class LinuxMicrophoneCapture : IWaveIn
{
    private Process? _process;
    private Task? _reader;
    private volatile bool _stopping;

    public static bool IsAvailable => FindRecorder() is not null;
    public WaveFormat WaveFormat { get; set; } = new(16000, 16, 1);
    public event EventHandler<WaveInEventArgs>? DataAvailable;
    public event EventHandler<StoppedEventArgs>? RecordingStopped;

    public void StartRecording()
    {
        if (_process is not null)
            throw new InvalidOperationException("Microphone capture is already started.");

        var executable = FindRecorder()
            ?? throw new InvalidOperationException("Install pulseaudio-utils to provide parec for microphone capture.");
        var info = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        foreach (var argument in new[] { "--raw", "--format=s16le", "--rate=16000", "--channels=1", "--latency-msec=125" })
            info.ArgumentList.Add(argument);

        _stopping = false;
        var process = Process.Start(info) ?? throw new IOException("Could not start parec.");
        _process = process;
        _reader = ReadAsync(process);
    }

    private async Task ReadAsync(Process process)
    {
        Exception? failure = null;
        var errorTask = process.StandardError.ReadToEndAsync();
        try
        {
            var buffer = new byte[4000];
            var pending = 0;
            while (!_stopping)
            {
                var count = await process.StandardOutput.BaseStream.ReadAsync(buffer.AsMemory(pending));
                if (count == 0)
                    break;

                count += pending;
                var aligned = count & ~1;
                if (aligned > 0 && !_stopping)
                    DataAvailable?.Invoke(this, new WaveInEventArgs(buffer, aligned));
                pending = count - aligned;
                if (pending > 0)
                    buffer[0] = buffer[aligned];
            }

            await process.WaitForExitAsync();
            var error = (await errorTask).Trim();
            if (!_stopping)
                failure = new IOException($"Linux microphone capture stopped (exit {process.ExitCode}). {error}");
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or ObjectDisposedException)
        {
            if (!_stopping)
                failure = ex;
        }
        finally
        {
            RecordingStopped?.Invoke(this, new StoppedEventArgs(failure));
        }
    }

    public void StopRecording()
    {
        _stopping = true;
        if (_process is { } process)
        {
            try
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException) when (process.HasExited)
            {
                // The recorder may have exited between HasExited and Kill.
            }
        }
        _reader?.GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        StopRecording();
        _process?.Dispose();
        _process = null;
        _reader = null;
    }

    private static string? FindRecorder() => (Environment.GetEnvironmentVariable("PATH") ?? "")
        .Split(Path.PathSeparator)
        .Where(directory => !string.IsNullOrWhiteSpace(directory))
        .Select(directory => Path.Combine(directory, "parec"))
        .FirstOrDefault(File.Exists);
}
