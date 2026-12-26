using System;

namespace MarketTools.Logic;

/// <summary>
/// (12/26) One question about one item (Price history, Best time to sell, each half of Crafting profit).
/// Asks when the question changes or after Refresh, and keeps the answer on the page.
/// </summary>
public sealed class ItemQuery
{
    private readonly Loader loader;
    private string url = string.Empty;
    private object? answer;
    private bool loading;
    private int run;

    public ItemQuery(Loader loader)
    {
        this.loader = loader;
    }

    public bool Loading()
    {
        return this.loading;
    }

    public bool Failed()
    {
        return this.url.Length > 0 && !this.loading && this.answer == null;
    }

    /// <summary>The answer, or null while loading / after a failed request.</summary>
    public object? Answer()
    {
        return this.answer;
    }

    /// <summary>Called while the page is open. Asks only when this is another request than before.</summary>
    public void Tick(string what, string wantedUrl, Func<string, object> parse)
    {
        if (string.Equals(wantedUrl, this.url))
            return;
        this.url = wantedUrl;
        this.answer = null;
        this.loading = true;
        this.run++;
        int started = this.run;
        this.loader.Ask(what, wantedUrl, Loader.KeepItemMs, parse, result => this.OnAnswer(started, result));
    }

    /// <summary>Throws the kept answer away. The next Tick asks again.</summary>
    public void Refresh()
    {
        if (this.loading)
            return;
        this.loader.Forget(this.url);
        this.url = string.Empty;
    }

    /// <summary>No question (no item chosen).</summary>
    public void Clear()
    {
        this.url = string.Empty;
        this.answer = null;
        this.loading = false;
        this.run++;
    }

    private void OnAnswer(int started, object? result)
    {
        if (started != this.run)
            return;
        this.loading = false;
        this.answer = result;
    }
}
