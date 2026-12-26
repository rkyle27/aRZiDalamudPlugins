using System.Collections.Generic;

namespace MarketTools.Logic;

/// <summary>(12/26) A data center with its region (the name in the requests) and the numbers of its worlds.</summary>
public sealed class DataCenter
{
    public string Name = string.Empty;
    public string Region = string.Empty;
    public List<int> Worlds = new List<int>();
}

/// <summary>
/// (12/26) v1.0.1: the data centers come from Universalis. The game's own world list now has only one data center per region
/// (every Japanese world is on "Elemental" there), so it cannot tell where a world really is.
/// Asked once, when it is first needed; after a failed try again 1 minute later.
/// </summary>
public sealed class DataCenterList
{
    public const long AfterFailMs = 60000;

    public List<DataCenter> Centers = new List<DataCenter>();   // empty until the answer is there

    private readonly RequestQueue queue;
    private readonly Clock clock;
    private bool asked;
    private bool failed;
    private long nextAt;

    public DataCenterList(RequestQueue queue, Clock clock)
    {
        this.queue = queue;
        this.clock = clock;
    }

    public bool Known()
    {
        return this.Centers.Count > 0;
    }

    /// <summary>True after a failed try, until the next one works.</summary>
    public bool Failed()
    {
        return this.failed;
    }

    /// <summary>Called every frame. "needed" = something wants prices or shows the data centers.</summary>
    public void Tick(bool needed)
    {
        if (!needed || this.asked || this.Known() || this.clock.Ms < this.nextAt)
            return;
        this.asked = true;
        this.queue.Ask("data centers", Requests.DataCenters(), Requests.TimeoutMs, text => Parser.DataCenters(text),
            answer => this.OnAnswer(answer));
    }

    private void OnAnswer(object? answer)
    {
        this.asked = false;
        if (answer != null)
            this.Centers = (List<DataCenter>)answer;
        this.failed = !this.Known();
        this.nextAt = this.clock.Ms + AfterFailMs;
    }
}
