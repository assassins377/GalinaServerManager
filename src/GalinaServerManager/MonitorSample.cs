using System.Globalization;
using System.IO;

namespace GalinaServerManager;

internal sealed record MonitorSample(double Cpu, double Ram, double? Swap, string Service, string DiskAndLoad)
{
    public static MonitorSample Parse(string output)
    {
        var lines = output.Split('\n', StringSplitOptions.TrimEntries);
        var service = Array.IndexOf(lines, "SERVICE");
        var disk = Array.IndexOf(lines, "DISK");
        if (service < 0 || disk <= service)
            throw new IOException("Не получен статус службы.");

        double[] CpuCounters(string prefix)
        {
            var values = Fields(prefix + " ");
            if (values.Length != 9) throw new IOException("Некорректные счётчики CPU.");
            return values.Skip(1).Select(Number).ToArray();
        }

        double Memory(string prefix)
        {
            var values = Fields(prefix + ":");
            if (values.Length != 2) throw new IOException("Некорректные данные о памяти.");
            return Number(values[1]);
        }

        string[] Fields(string prefix) => (lines.Take(service).FirstOrDefault(line =>
                line.StartsWith(prefix, StringComparison.Ordinal)) ?? "")
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);

        static double Number(string value) =>
            double.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) && double.IsFinite(parsed)
                ? parsed
                : throw new IOException("Получено некорректное значение счётчика.");

        var before = CpuCounters("CPU1");
        var after = CpuCounters("CPU2");
        var total = after.Sum() - before.Sum();
        if (total <= 0) throw new IOException("Некорректные счётчики CPU.");

        var memory = Memory("MemTotal");
        if (memory <= 0) throw new IOException("Не получен объём памяти.");
        var swap = Memory("SwapTotal");
        return new MonitorSample(
            Math.Clamp(100 * (1 - (after[3] + after[4] - before[3] - before[4]) / total), 0, 100),
            Math.Clamp(100 * (1 - Memory("MemAvailable") / memory), 0, 100),
            swap > 0 ? Math.Clamp(100 * (1 - Memory("SwapFree") / swap), 0, 100) : null,
            string.Join("\n", lines.Skip(service + 1).Take(disk - service - 1)),
            string.Join("\n", lines.Skip(disk + 1)));
    }
}
