using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace GalinaServerManager;

public sealed record SshResult(int ExitCode, string Stdout, string Stderr);

/// <summary>Windows OpenSSH with public-key authentication and strict host-key checking.</summary>
public static class SshClient
{
    private static readonly Regex HostPattern = new("^[a-zA-Z0-9._:-]+$", RegexOptions.Compiled);
    private static readonly Regex UserPattern = new("^[a-zA-Z_][a-zA-Z0-9_.-]*$", RegexOptions.Compiled);
    internal static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(25);

    public static async Task<SshResult> RunAsync(string host, string user, string keyPath, string remoteCommand, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(RequestTimeout);
        using var process = Start(host, user, keyPath, remoteCommand);
        using var registration = timeout.Token.Register(() => Stop(process));
        var stdout = process.StandardOutput.ReadToEndAsync(timeout.Token);
        var stderr = process.StandardError.ReadToEndAsync(timeout.Token);
        try
        {
            await Task.WhenAll(process.WaitForExitAsync(timeout.Token), stdout, stderr).ConfigureAwait(false);
            return new SshResult(process.ExitCode, stdout.Result.Trim(), stderr.Result.Trim());
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new TimeoutException("SSH: превышен тайм-аут запроса (25 секунд).");
        }
    }

    internal static Process Start(string host, string user, string keyPath, string remoteCommand, bool monitor = false)
    {
        if (host.StartsWith('-') || !HostPattern.IsMatch(host) || !UserPattern.IsMatch(user))
            throw new ArgumentException("Недопустимый адрес сервера или пользователь.");
        if (!string.IsNullOrWhiteSpace(keyPath) && !File.Exists(keyPath))
            throw new FileNotFoundException("Приватный SSH-ключ не найден.", keyPath);

        var info = new ProcessStartInfo
        {
            FileName = "ssh",
            UseShellExecute = false,
            RedirectStandardInput = monitor,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        info.ArgumentList.Add("-T");
        Option("BatchMode=yes");
        Option("ConnectTimeout=8");
        Option("StrictHostKeyChecking=yes");
        if (monitor)
        {
            info.StandardInputEncoding = new UTF8Encoding(false);
            Option("ServerAliveInterval=10");
            Option("ServerAliveCountMax=2");
        }
        if (!string.IsNullOrWhiteSpace(keyPath))
        {
            info.ArgumentList.Add("-i");
            info.ArgumentList.Add(keyPath);
            Option("IdentitiesOnly=yes");
        }
        info.ArgumentList.Add(user + "@" + host);
        info.ArgumentList.Add(remoteCommand.ReplaceLineEndings("\n"));

        return Process.Start(info) ?? throw new IOException("Не удалось запустить ssh.exe");

        void Option(string value)
        {
            info.ArgumentList.Add("-o");
            info.ArgumentList.Add(value);
        }
    }

    internal static void Stop(Process process)
    {
        try
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException) { }
        catch (System.ComponentModel.Win32Exception) { }
    }
}
