using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;

namespace MarketTools.Logic;

/// <summary>(12/26) Reads JSON where any part can be missing: a missing part is 0, false, empty text or an empty list.</summary>
public sealed class Json
{
    private readonly JsonElement element;   // ValueKind Undefined = missing

    private Json(JsonElement element) => this.element = element;

    /// <summary>Throws when the text is not JSON (the request then counts as failed).</summary>
    public static Json Parse(string text)
    {
        using var document = JsonDocument.Parse(text);
        return new Json(document.RootElement.Clone());
    }

    public bool Exists() => this.element.ValueKind != JsonValueKind.Undefined && this.element.ValueKind != JsonValueKind.Null;

    public Json Get(string name)
    {
        if (this.element.ValueKind == JsonValueKind.Object && this.element.TryGetProperty(name, out var child))
            return new Json(child);
        return new Json(default);
    }

    /// <summary>The elements of a list, or the values of an object.</summary>
    public List<Json> Items()
    {
        var list = new List<Json>();
        if (this.element.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in this.element.EnumerateArray())
                list.Add(new Json(child));
        }
        else if (this.element.ValueKind == JsonValueKind.Object)
        {
            foreach (var child in this.element.EnumerateObject())
                list.Add(new Json(child.Value));
        }

        return list;
    }

    public double Number()
    {
        if (this.element.ValueKind == JsonValueKind.Number && this.element.TryGetDouble(out var number))
            return number;
        return 0;
    }

    public long Long()
    {
        if (this.element.ValueKind == JsonValueKind.Number && this.element.TryGetInt64(out var number))
            return number;
        return (long)this.Number();
    }

    public int Int() => (int)this.Long();

    public bool Bool() => this.element.ValueKind == JsonValueKind.True;

    public string Text()
    {
        if (this.element.ValueKind == JsonValueKind.String)
            return this.element.GetString() ?? string.Empty;
        if (this.element.ValueKind == JsonValueKind.Number)
            return this.Long().ToString(CultureInfo.InvariantCulture);
        return string.Empty;
    }
}
