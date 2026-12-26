using System;
using System.Collections.Generic;

namespace MarketTools.Logic;

/// <summary>(12/26) One request in the queue, with everyone who waits for its answer.</summary>
public sealed class QueuedRequest
{
    public string What = string.Empty;      // for the log box
    public string Url = string.Empty;
    public int TimeoutMs;
    public Func<string, object> Parse;      // answer text to lists, runs off the game's main thread
    public List<Action<object?>> Askers = new List<Action<object?>>();

    public QueuedRequest(string what, string url, int timeoutMs, Func<string, object> parse)
    {
        this.What = what;
        this.Url = url;
        this.TimeoutMs = timeoutMs;
        this.Parse = parse;
    }
}

/// <summary>(12/26) A request that was sent. The queue looks at it every frame until it is done.</summary>
public interface IRunningRequest
{
    bool IsDone();

    /// <summary>The parsed answer, or null when the request failed.</summary>
    object? Answer();

    /// <summary>Why it failed.</summary>
    string Error();
}

/// <summary>(12/26) Sends requests (the plugin: over the internet; the tests: made-up answers).</summary>
public interface IRequestSender
{
    IRunningRequest Send(QueuedRequest request);
}

/// <summary>
/// (12/26) Sends one request at a time, with at least 150 ms between an answer and the next request. The same request is
/// sent once and every asker gets the answer. At most 40 requests wait; more are refused and logged.
/// Used from the main thread only: Tick runs every frame, and the answers are handed out there.
/// </summary>
public sealed class RequestQueue
{
    public const int PauseMs = 150;
    public const int MaxWaiting = 40;

    private readonly IRequestSender sender;
    private readonly Action<string> log;
    private readonly List<QueuedRequest> waiting = new List<QueuedRequest>();
    private QueuedRequest? current;
    private IRunningRequest? running;
    private long nextSendAt;

    public RequestQueue(IRequestSender sender, Action<string> log)
    {
        this.sender = sender;
        this.log = log;
    }

    /// <summary>Requests that have no answer yet (waiting + sent).</summary>
    public int Pending()
    {
        return this.waiting.Count + (this.current != null ? 1 : 0);
    }

    /// <summary>"answer" gets the parsed answer, or null when the request failed or was refused.</summary>
    public void Ask(string what, string url, int timeoutMs, Func<string, object> parse, Action<object?> answer)
    {
        if (this.current != null && string.Equals(this.current.Url, url))
        {
            this.current.Askers.Add(answer);
            return;
        }

        foreach (var known in this.waiting)
        {
            if (string.Equals(known.Url, url))
            {
                known.Askers.Add(answer);
                return;
            }
        }

        if (this.waiting.Count >= MaxWaiting)
        {
            this.log.Invoke("Refused: " + what + " (" + MaxWaiting + " requests are already waiting)");
            answer.Invoke(null);
            return;
        }

        var request = new QueuedRequest(what, url, timeoutMs, parse);
        request.Askers.Add(answer);
        this.waiting.Add(request);
    }

    public void Tick(long nowMs)
    {
        if (this.current != null && this.running != null)
        {
            if (!this.running.IsDone())
                return;
            var done = this.current;
            var result = this.running.Answer();
            if (result != null)
                this.log.Invoke("Loaded: " + done.What);
            else
                this.log.Invoke("Failed: " + done.What + " (" + this.running.Error() + ")");
            this.current = null;
            this.running = null;
            this.nextSendAt = nowMs + PauseMs;
            foreach (var asker in done.Askers)
                asker.Invoke(result);
        }

        if (this.waiting.Count == 0 || nowMs < this.nextSendAt)
            return;
        this.current = this.waiting[0];
        this.waiting.RemoveAt(0);
        this.running = this.sender.Send(this.current);
    }
}
