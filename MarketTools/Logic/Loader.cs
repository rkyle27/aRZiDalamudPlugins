using System;

namespace MarketTools.Logic;

/// <summary>(12/26) What the pages use to ask: a kept answer when it is young enough, otherwise a request in the queue.</summary>
public sealed class Loader
{
    public const long KeepPricesMs = 300000;    // Best sellers, Buy and sell: 5 minutes
    public const long KeepItemMs = 180000;      // Price history, Best time to sell, Crafting profit: 3 minutes
    public const int MaxAnswers = 120;

    private readonly RequestQueue queue;
    private readonly Clock clock;
    private readonly AnswerCache cache = new AnswerCache(MaxAnswers);

    public Loader(RequestQueue queue, Clock clock)
    {
        this.queue = queue;
        this.clock = clock;
    }

    /// <summary>Asks with kept answers. The answer can come at once.</summary>
    public void Ask(string what, string url, long keepMs, Func<string, object> parse, Action<object?> answer)
    {
        var kept = this.cache.Fresh(url, keepMs, this.clock.Ms);
        if (kept != null)
        {
            answer.Invoke(kept);
            return;
        }

        this.queue.Ask(what, url, Requests.TimeoutMs, parse, result => this.Keep(url, result, answer));
    }

    /// <summary>Asks for something that is never kept (the "most recently updated" lists).</summary>
    public void AskNew(string what, string url, Func<string, object> parse, Action<object?> answer)
    {
        this.queue.Ask(what, url, Requests.TimeoutMs, parse, answer);
    }

    /// <summary>Refresh: throws one kept answer away.</summary>
    public void Forget(string url)
    {
        this.cache.Remove(url);
    }

    public void Clear()
    {
        this.cache.Clear();
    }

    private void Keep(string url, object? result, Action<object?> answer)
    {
        if (result != null)
            this.cache.Put(url, result, this.clock.Ms);
        answer.Invoke(result);
    }
}
