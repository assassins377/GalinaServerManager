using System.Diagnostics;
using System.IO;
using System.Text;

namespace GalinaServerManager;

internal sealed class SshMonitorSession : IDisposable
{
    private const string Begin = "GALINA_MONITOR_BEGIN";
    private const string End = "GALINA_MONITOR_END ";
    private const int MaxSampleLength = 64 * 1024;
    private static readonly Lazy<string> RemoteCommand = new(() =>
    {
        using var script = typeof(SshMonitorSession).Assembly.GetManifestResourceStream("GalinaServerManager.monitor.sh")
            ?? throw new IOException("Сценарий мониторинга отсутствует в сборке.");
        using var reader = new StreamReader(script);
        // The command contains only the embedded script. Requests go over stdin.
        return "sh -c '" + reader.ReadToEnd().ReplaceLineEndings("\n").Replace("'", "'\\''") + "'";
    });

    private readonly Process _process;
    private volatile string _lastError = "";
    private bool _disposed;

    public SshMonitorSession(string host, string user, string keyPath)
    {
        _process = SshClient.Start(host, user, keyPath, RemoteCommand.Value, monitor: true);
        try
        {
            _process.StandardInput.NewLine = "\n";
            _process.ErrorDataReceived += (_, entry) =>
            {
                if (!string.IsNullOrWhiteSpace(entry.Data)) _lastError = entry.Data;
            };
            _process.BeginErrorReadLine();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public async Task<SshResult> SampleAsync(CancellationToken token)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(SshClient.RequestTimeout);
        var request = timeout.Token;
        using var registration = request.Register(() => SshClient.Stop(_process));
        try
        {
            await _process.StandardInput.WriteLineAsync("sample".AsMemory(), request).ConfigureAwait(false);
            await _process.StandardInput.FlushAsync(request).ConfigureAwait(false);
            while (await ReadLineAsync(request).ConfigureAwait(false) != Begin) { }

            var sample = new StringBuilder();
            while (true)
            {
                var line = await ReadLineAsync(request).ConfigureAwait(false);
                if (line.StartsWith(End, StringComparison.Ordinal))
                {
                    if (!int.TryParse(line.AsSpan(End.Length), out var exitCode))
                        throw new IOException("Некорректный ответ мониторинга.");
                    return new SshResult(exitCode, sample.ToString().Trim(), _lastError);
                }
                if (sample.Length + line.Length > MaxSampleLength)
                    throw new IOException("Ответ мониторинга превышает допустимый размер.");
                sample.AppendLine(line);
            }
        }
        catch (Exception) when (request.IsCancellationRequested)
        {
            token.ThrowIfCancellationRequested();
            throw new TimeoutException("SSH: мониторинг не получил ответ за 25 секунд.");
        }
        catch (IOException ex) when (_process.HasExited && !string.IsNullOrEmpty(_lastError))
        {
            throw new IOException($"Сессия SSH завершилась: {_lastError}", ex);
        }
    }

    private async Task<string> ReadLineAsync(CancellationToken token)
    {
        var line = await _process.StandardOutput.ReadLineAsync(token).ConfigureAwait(false);
        if (line is not null) return line;

        await _process.WaitForExitAsync(token).ConfigureAwait(false);
        throw new IOException(string.IsNullOrEmpty(_lastError)
            ? $"Сессия SSH завершилась с кодом {_process.ExitCode}."
            : $"Сессия SSH завершилась: {_lastError}");
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        SshClient.Stop(_process);
        _process.Dispose();
    }
}
