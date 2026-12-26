namespace MarketTools.Logic;

/// <summary>
/// (12/26) When Best sellers and Buy and sell load again by themselves: at once for another scope, 10 minutes after a load,
/// 1 minute after a failed try.
/// </summary>
public sealed class ReloadTimer
{
    public const long AgainMs = 600000;
    public const long AfterFailMs = 60000;

    private string key = string.Empty;
    private long nextAt;
    private bool loading;
    private int run;

    public bool Loading()
    {
        return this.loading;
    }

    public string Key()
    {
        return this.key;
    }

    /// <summary>True when it is time to load. "wanted" is the scope that is chosen now.</summary>
    public bool Due(string wanted, long nowMs)
    {
        if (!string.Equals(wanted, this.key))
            return true;
        return !this.loading && nowMs >= this.nextAt;
    }

    /// <summary>Starts a load. The number tells later whether an answer still belongs to the newest load.</summary>
    public int Start(string wanted)
    {
        this.key = wanted;
        this.loading = true;
        this.run++;
        return this.run;
    }

    public bool IsCurrent(int startedRun)
    {
        return this.loading && startedRun == this.run;
    }

    public void Finish(bool failed, long nowMs)
    {
        this.loading = false;
        this.nextAt = nowMs + (failed ? AfterFailMs : AgainMs);
    }
}
