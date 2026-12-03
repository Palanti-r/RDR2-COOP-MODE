using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using RDR2Coop.Net;

namespace RDR2Coop.Server;

public sealed class RoomRegistry : IDisposable
{
    readonly HttpClient _http;
    readonly string _baseUrl;

    public RoomRegistry(string baseUrl, HttpMessageHandler handler = null)
    {
        _baseUrl = baseUrl.TrimEnd('/');
        _http = handler == null ? new HttpClient() : new HttpClient(handler);
        _http.Timeout = TimeSpan.FromSeconds(10);
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("rdr2coop-relay/" + Protocol.Version);
    }

    async Task Post(string path, object payload, CancellationToken token)
    {
        using var response = await _http.PostAsJsonAsync(_baseUrl + path, payload, token);
        response.EnsureSuccessStatusCode();
    }

    public Task Announce(string name, int port, int players, CancellationToken token) =>
        Post("/v1/announce", new { name, port, players, max = 4, version = Protocol.Version, hasPassword = true }, token);

    public Task Remove(int port, CancellationToken token) =>
        Post("/v1/remove", new { port }, token);

    public async Task KeepListed(ServerConfig config, RelayHost host, CancellationToken token, Action<string> log)
    {
        string previous = null;
        while (!token.IsCancellationRequested)
        {
            string message;
            try
            {
                await Announce(config.Name, host.Port, host.PlayerCount, token);
                message = "listed online as '" + config.Name + "'";
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { break; }
            catch (Exception ex) when (ex is HttpRequestException || ex is OperationCanceledException)
            { message = "couldn't list online: " + ex.Message; }
            if (message != previous) { log(message); previous = message; }
            try { await Task.Delay(TimeSpan.FromMinutes(1), token); }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { break; }
        }
    }

    public void Dispose() => _http.Dispose();
}
