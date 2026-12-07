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
}
