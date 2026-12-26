using System;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MarketTools.Logic;

namespace MarketTools;

/// <summary>
/// (12/26) The only network code of this plugin: GET requests to https://universalis.app, read off the game's main thread.
/// No cookies, no redirects to another address, no account and no key.
/// </summary>
public sealed class UniversalisClient : IRequestSender, IDisposable
{
    private readonly HttpClient http;
    private readonly CancellationTokenSource stop = new();
    private Task? last;

    public UniversalisClient()
    {
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            AutomaticDecompression = DecompressionMethods.All,
        };
        this.http = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };   // each request has its own time limit
        var version = typeof(UniversalisClient).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";
        this.http.DefaultRequestHeaders.UserAgent.ParseAdd("MarketTools/" + version);
    }

    public IRunningRequest Send(QueuedRequest request)
    {
        var running = new RunningRequest();
        this.last = Task.Run(() => this.FetchAsync(request, running));
        return running;
    }

    /// <summary>Stops the request that is running and waits for its end, so nothing of the plugin is left when it unloads.</summary>
    public void Dispose()
    {
        this.stop.Cancel();
        try
        {
            this.last?.Wait(TimeSpan.FromSeconds(2));
        }
        catch (AggregateException e)
        {
            Services.Log.Warning(e, "The last request did not stop cleanly");
        }

        this.http.Dispose();
        this.stop.Dispose();
    }

    private async Task FetchAsync(QueuedRequest request, RunningRequest running)
    {
        try
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(this.stop.Token);
            limit.CancelAfter(request.TimeoutMs);
            using var response = await this.http.GetAsync(request.Url, limit.Token).ConfigureAwait(false);
            var code = (int)response.StatusCode;
            if (code >= 400)
            {
                running.Finish(null, "HTTP " + code);
                return;
            }

            var text = await response.Content.ReadAsStringAsync(limit.Token).ConfigureAwait(false);
            running.Finish(request.Parse(text), string.Empty);
        }
        catch (OperationCanceledException)
        {
            running.Finish(null, "no answer after " + (request.TimeoutMs / 1000) + " seconds");
        }
        catch (JsonException)
        {
            running.Finish(null, "the answer is not JSON");
        }
        catch (Exception e)
        {
            running.Finish(null, e.Message);
        }
    }

    /// <summary>Written once by the network thread, read by the main thread after "done" is set.</summary>
    private sealed class RunningRequest : IRunningRequest
    {
        private object? answer;
        private string error = string.Empty;
        private volatile bool done;

        public bool IsDone() => this.done;

        public object? Answer() => this.answer;

        public string Error() => this.error;

        public void Finish(object? result, string why)
        {
            this.answer = result;
            this.error = why;
            this.done = true;
        }
    }
}
