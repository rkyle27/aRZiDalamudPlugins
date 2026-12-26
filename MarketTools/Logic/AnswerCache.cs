using System.Collections.Generic;

namespace MarketTools.Logic;

/// <summary>(12/26) Keeps answers for a while. When it is full, the oldest answer is dropped first.</summary>
public sealed class AnswerCache
{
    private readonly int max;
    private readonly Dictionary<string, object> answers = new Dictionary<string, object>();
    private readonly Dictionary<string, long> times = new Dictionary<string, long>();
    private readonly List<string> order = new List<string>();   // oldest first

    public AnswerCache(int max)
    {
        this.max = max;
    }

    public int Size()
    {
        return this.order.Count;
    }

    public void Put(string key, object answer, long nowMs)
    {
        this.Remove(key);
        while (this.order.Count >= this.max)
            this.Remove(this.order[0]);
        this.answers.Add(key, answer);
        this.times.Add(key, nowMs);
        this.order.Add(key);
    }

    /// <summary>The kept answer, however old it is (null = none).</summary>
    public object? Any(string key)
    {
        return this.answers.ContainsKey(key) ? this.answers[key] : null;
    }

    /// <summary>The kept answer when it is younger than "keepMs" (null = none).</summary>
    public object? Fresh(string key, long keepMs, long nowMs)
    {
        if (!this.answers.ContainsKey(key))
            return null;
        return nowMs - this.times[key] < keepMs ? this.answers[key] : null;
    }

    public void Remove(string key)
    {
        if (!this.answers.ContainsKey(key))
            return;
        this.answers.Remove(key);
        this.times.Remove(key);
        this.order.Remove(key);
    }

    public void DropOlder(long keepMs, long nowMs)
    {
        while (this.order.Count > 0 && nowMs - this.times[this.order[0]] >= keepMs)
            this.Remove(this.order[0]);
    }

    public void Clear()
    {
        this.answers.Clear();
        this.times.Clear();
        this.order.Clear();
    }
}
