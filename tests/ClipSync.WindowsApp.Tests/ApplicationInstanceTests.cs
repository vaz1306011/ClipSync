using System.IO.Pipes;
using System.Text;

namespace ClipSync.WindowsApp.Tests;

public class ApplicationInstanceTests
{
    [Theory]
    [InlineData("3.3.3.0", false, (int)LaunchReply.OpenSettings)]
    [InlineData("3.3.2.0", false, (int)LaunchReply.OpenSettings)]
    [InlineData("3.3.4.0", false, (int)LaunchReply.WaitForExit)]
    [InlineData("3.3.4.0", true, (int)LaunchReply.SettingsBusy)]
    public async Task RelaunchReportsVersionAndDecision(string requested, bool settingsBusy, int expectedReply)
    {
        var pipe = $"ClipSync.Tests.{Guid.NewGuid():N}";
        using var stop = new CancellationTokenSource();
        var applied = new TaskCompletionSource<LaunchReply>(TaskCreationOptions.RunContinuationsAsynchronously);
        var listener = ApplicationInstance.ListenAsync(pipe, new Version(3, 3, 3, 0),
            (isNewer, _) => Task.FromResult(!isNewer ? LaunchReply.OpenSettings
                : settingsBusy ? LaunchReply.SettingsBusy : LaunchReply.WaitForExit),
            reply => applied.SetResult(reply), stop.Token);

        try
        {
            var response = await ApplicationInstance.ForwardAsync(pipe, Version.Parse(requested));

            Assert.Equal((LaunchReply)expectedReply, response);
            Assert.Equal((LaunchReply)expectedReply, await applied.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        }
        finally
        {
            stop.Cancel();
            await listener;
        }
    }

    [Fact]
    public async Task ListenerServesNextLaunchWhilePreviousLauncherIsStillConnected()
    {
        var pipe = $"ClipSync.Tests.{Guid.NewGuid():N}";
        var version = new Version(3, 3, 3, 0);
        using var stop = new CancellationTokenSource();
        var listener = ApplicationInstance.ListenAsync(pipe, version,
            (_, _) => Task.FromResult(LaunchReply.OpenSettings), _ => { }, stop.Token);

        try
        {
            // Stays open past its reply, as a launcher that is slow to exit would.
            using var previous = new NamedPipeClientStream(".", pipe, PipeDirection.InOut, PipeOptions.Asynchronous);
            await previous.ConnectAsync(5000);
            var frame = new byte[ApplicationInstance.VersionBytes];
            Encoding.ASCII.GetBytes(version.ToString(), frame);
            await previous.WriteAsync(frame);
            await previous.ReadExactlyAsync(new byte[1]).AsTask().WaitAsync(TimeSpan.FromSeconds(5));

            Assert.Equal(LaunchReply.OpenSettings, await ApplicationInstance.ForwardAsync(pipe, version));
        }
        finally
        {
            stop.Cancel();
            await listener;
        }
    }
}
