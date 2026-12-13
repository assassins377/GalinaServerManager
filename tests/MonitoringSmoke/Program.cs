using GalinaServerManager;

using var session = new SshMonitorSession("127.0.0.1", args[0], args[1]);
for (var index = 0; index < 2; index++)
{
    var result = await session.SampleAsync(CancellationToken.None);
    if (result.ExitCode != 0)
        throw new InvalidOperationException($"SSH sample failed: {result.Stdout} {result.Stderr}");
    var sample = MonitorSample.Parse(result.Stdout);
    if (!sample.Service.Contains(args[2], StringComparison.Ordinal) ||
        !double.IsFinite(sample.Cpu) || !double.IsFinite(sample.Ram) ||
        !sample.DiskAndLoad.Contains("LOAD", StringComparison.Ordinal))
        throw new InvalidOperationException("Incomplete monitoring sample.");
}
Console.WriteLine($"Two samples received over one SSH session with {args[2]}.");
