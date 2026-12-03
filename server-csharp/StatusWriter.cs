using System;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using RDR2Coop.Net;

namespace RDR2Coop.Server;

public static class StatusWriter
{
    static double Epoch(DateTimeOffset t) => t.ToUnixTimeMilliseconds() / 1000.0;

    public static void Write(string path, string[] names, DateTimeOffset? emptySince, DateTimeOffset now)
    {
        string full = Path.GetFullPath(path);
        string temporary = full + "." + Guid.NewGuid().ToString("N") + ".tmp";
        var value = new
        {
            players = names.Length,
            names,
            empty_since = emptySince.HasValue ? (double?)Epoch(emptySince.Value) : null,
            updated = Epoch(now)
        };
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(value));
            File.Move(temporary, full, overwrite: true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    public static async Task Run(string path, RelayHost host, CancellationToken token, Action<string> log)
    {
        while (!token.IsCancellationRequested)
        {
            var snapshot = host.Snapshot();
            try { Write(path, snapshot.names, snapshot.emptySince, DateTimeOffset.UtcNow); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            { log("status file: " + ex.Message); }
            try { await Task.Delay(TimeSpan.FromSeconds(5), token); }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { break; }
        }
    }
}
