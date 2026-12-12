using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace GalinaServerManager;

/// <summary>SSH via Windows OpenSSH. No passwords, no local shell interpolation, no host-key bypass.</summary>
public static class SshClient
{
    private static readonly Regex HostPattern = new("^[a-zA-Z0-9._:-]+$", RegexOptions.Compiled);
    private static readonly Regex UserPattern = new("^[a-zA-Z_][a-zA-Z0-9_.-]*$", RegexOptions.Compiled);

    public static async Task<string> RunAsync(string host, string user, string keyPath, string remoteCommand, CancellationToken token = default)
    {
        if (host.StartsWith("-") || !HostPattern.IsMatch(host) || !UserPattern.IsMatch(user))
            throw new ArgumentException("Недопустимый адрес сервера или пользователь.");
        if (!string.IsNullOrWhiteSpace(keyPath) && !File.Exists(keyPath))
            throw new FileNotFoundException("Приватный SSH-ключ не найден.", keyPath);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(25));
        token = timeout.Token;
        var psi = new ProcessStartInfo
        {
            FileName = "ssh",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        psi.ArgumentList.Add("-o");
        psi.ArgumentList.Add("BatchMode=yes");
        psi.ArgumentList.Add("-o");
        psi.ArgumentList.Add("ConnectTimeout=8");
        psi.ArgumentList.Add("-o");
        psi.ArgumentList.Add("StrictHostKeyChecking=yes");
        if (!string.IsNullOrWhiteSpace(keyPath))
        {
            psi.ArgumentList.Add("-i");
            psi.ArgumentList.Add(keyPath);
            psi.ArgumentList.Add("-o");
            psi.ArgumentList.Add("IdentitiesOnly=yes");
        }
        psi.ArgumentList.Add(user + "@" + host);
        psi.ArgumentList.Add(remoteCommand);

        using var process = new Process { StartInfo = psi };
        if (!process.Start()) throw new IOException("Не удалось запустить ssh.exe");
        using var registration = token.Register(() => { try { if (!process.HasExited) process.Kill(true); } catch { } });
        var stdout = process.StandardOutput.ReadToEndAsync(token);
        var stderr = process.StandardError.ReadToEndAsync(token);
        try { await process.WaitForExitAsync(token); }
        catch (OperationCanceledException) { throw new TimeoutException("SSH: превышен тайм-аут запроса (25 секунд)."); }
        var output = await stdout;
        var error = await stderr;
        if (process.ExitCode != 0)
            throw new IOException((string.IsNullOrWhiteSpace(error) ? $"SSH завершился с кодом {process.ExitCode}." : error.Trim()) + (process.ExitCode == 255 ? "\nПроверь имя разрешённого SSH-пользователя, ключ, known_hosts и Fail2Ban. Не включай root ради приложения." : "\nУдалённая команда завершилась ошибкой; проверь права доступа."));
        return output.Trim();
    }
}
