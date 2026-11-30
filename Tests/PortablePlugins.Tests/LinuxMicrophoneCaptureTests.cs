using SpeechToText.Services;

namespace PortablePlugins.Tests;

[CollectionDefinition("Recorder environment", DisableParallelization = true)]
public sealed class RecorderEnvironmentCollection;

[Collection("Recorder environment")]
public sealed class LinuxMicrophoneCaptureTests
{
    [LinuxFact]
    public async Task PreservesSampleAlignmentAndReportsRecorderFailure()
    {
        using var recorder = new RecorderFixture("printf '\\001\\002\\003'; sleep 0.1; printf '\\004'; echo 'test recorder failure' >&2; exit 17");
        using var capture = new LinuxMicrophoneCapture();
        var samples = new List<byte>();
        var stopped = new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);
        capture.DataAvailable += (_, e) =>
        {
            Assert.Equal(0, e.BytesRecorded % 2);
            samples.AddRange(e.Buffer.Take(e.BytesRecorded));
        };
        capture.RecordingStopped += (_, e) => stopped.TrySetResult(e.Exception);

        capture.StartRecording();
        var error = await stopped.Task.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(new byte[] { 1, 2, 3, 4 }, samples);
        Assert.NotNull(error);
        Assert.Contains("exit 17", error.Message);
        Assert.Contains("test recorder failure", error.Message);
    }

    [LinuxFact]
    public async Task ExplicitStopClosesRecorderWithoutReportingFailure()
    {
        using var recorder = new RecorderFixture("printf '\\001\\002'; exec sleep 30");
        using var capture = new LinuxMicrophoneCapture();
        var received = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stopped = new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);
        capture.DataAvailable += (_, _) => received.TrySetResult();
        capture.RecordingStopped += (_, e) => stopped.TrySetResult(e.Exception);
        capture.StartRecording();
        await received.Task.WaitAsync(TimeSpan.FromSeconds(10));

        capture.StopRecording();

        Assert.Null(await stopped.Task.WaitAsync(TimeSpan.FromSeconds(10)));
    }

    private sealed class RecorderFixture : IDisposable
    {
        private readonly string? _previousPath = Environment.GetEnvironmentVariable("PATH");
        private readonly string _directory = Directory.CreateTempSubdirectory("multishock-pcm-").FullName;

        public RecorderFixture(string script)
        {
            var path = Path.Combine(_directory, "parec");
            File.WriteAllText(path, "#!/bin/sh\n" + script + "\n");
            if (OperatingSystem.IsLinux())
                File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            Environment.SetEnvironmentVariable("PATH", _directory + Path.PathSeparator + _previousPath);
        }

        public void Dispose()
        {
            Environment.SetEnvironmentVariable("PATH", _previousPath);
            Directory.Delete(_directory, recursive: true);
        }
    }

    public sealed class LinuxFactAttribute : FactAttribute
    {
        public LinuxFactAttribute()
        {
            if (!OperatingSystem.IsLinux())
                Skip = "Linux process-backed microphone capture test.";
        }
    }
}
