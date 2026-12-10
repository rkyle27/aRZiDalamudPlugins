using System;
using System.Collections.Generic;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Game.Text.SeStringHandling;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace DamageStyle;

/// <summary>
/// (12/10) owner: "all crit, direct hit, critical direct hit text seems too far to the left. is it possible to align to
/// the right side? not moving but the last character of the number like the "!" will align with "t" of the hit"
/// (12/10) owner: "A& B as options so i can test which ever works" -> this is option A ("A. Move the label line"):
/// every frame, just before the game draws its fly text (addon "FlyText", PreDraw), the label line that carries one of
/// OUR crit / direct hit / critical direct hit labels is moved so its right edge = the right edge of its number
/// (incl. the game's "!" / "!!"). Widths are the nodes' real draw widths (AtkTextNode.GetTextDrawSize).
/// Only our label lines are moved. The game reuses its fly text nodes, so the original X of every node we moved is kept
/// and put back as soon as that node no longer shows our label (and when A is turned off / the plugin unloads).
/// </summary>
public sealed unsafe class LabelAligner : IDisposable
{
    private const string FlyTextAddon = "FlyText";

    private readonly Configuration config;

    // (12/10) owner: original X of the label nodes we moved (node address -> X), to put them back.
    private readonly Dictionary<nint, float> movedNodes = new();
    private nint movedAddon;

    // Filled by the node walk each frame: visible text nodes and the node each node was reached from.
    private readonly List<nint> textNodes = new();
    private readonly Dictionary<nint, nint> walkParent = new();

    public LabelAligner(Configuration config)
    {
        this.config = config;
        Services.AddonLifecycle.RegisterListener(AddonEvent.PreDraw, FlyTextAddon, this.OnPreDraw);
        Services.AddonLifecycle.RegisterListener(AddonEvent.PreFinalize, FlyTextAddon, this.OnPreFinalize);
    }

    public void Dispose()
    {
        Services.AddonLifecycle.UnregisterListener(this.OnPreDraw, this.OnPreFinalize);
        try
        {
            var addon = Services.GameGui.GetAddonByName(FlyTextAddon).Address;
            if (addon != nint.Zero && addon == this.movedAddon)
                this.RestoreAll();
        }
        catch (Exception ex)
        {
            Services.Log.Error(ex, "Damage Style: label position error.");
        }

        this.movedNodes.Clear();
    }

    // The addon is going away: its nodes are freed, so nothing is put back.
    private void OnPreFinalize(AddonEvent type, AddonArgs args)
    {
        this.movedNodes.Clear();
        this.movedAddon = nint.Zero;
    }

    private void OnPreDraw(AddonEvent type, AddonArgs args)
    {
        try
        {
            var addon = (AtkUnitBase*)args.Addon.Address;
            if (addon == null)
                return;
            if ((nint)addon != this.movedAddon)
            {
                this.movedNodes.Clear();
                this.movedAddon = (nint)addon;
            }

            if (this.config.LabelPositionMode != LabelPosition.MoveLine || !this.config.LabelsEnabled)
            {
                this.RestoreAll();
                return;
            }

            this.textNodes.Clear();
            this.walkParent.Clear();
            this.Walk(addon->RootNode, nint.Zero);

            var ours = new HashSet<nint>();
            foreach (var n in this.textNodes)
            {
                var text = (AtkTextNode*)n;
                if (!this.IsOurLabelLine(PlainText(text)))
                    continue;
                if (this.Align(text))
                    ours.Add(n);
            }

            // Nodes we moved before that no longer show our label go back to where the game had them.
            foreach (var (node, x) in new List<KeyValuePair<nint, float>>(this.movedNodes))
            {
                if (ours.Contains(node))
                    continue;
                ((AtkResNode*)node)->SetXFloat(x);
                this.movedNodes.Remove(node);
            }
        }
        catch (Exception ex)
        {
            Services.Log.Error(ex, "Damage Style: label position error.");
        }
    }

    private void RestoreAll()
    {
        foreach (var (node, x) in this.movedNodes)
            ((AtkResNode*)node)->SetXFloat(x);
        this.movedNodes.Clear();
    }

    /// <summary>A line is ours when it contains one of the three crit / direct hit labels from the settings.</summary>
    private bool IsOurLabelLine(string text)
    {
        if (text.Length == 0)
            return false;
        return Has(text, this.config.CritLabel) || Has(text, this.config.DirectHitLabel) || Has(text, this.config.CritDirectHitLabel);
    }

    private static bool Has(string text, HitLabel label) =>
        !string.IsNullOrEmpty(label.Text) && text.Contains(label.Text, StringComparison.Ordinal);

    /// <summary>The number as the game shows it: digits, maybe with "!" / "!!" (no letters).</summary>
    private static bool IsNumberText(string text)
    {
        var digit = false;
        foreach (var ch in text)
        {
            if (ch >= '0' && ch <= '9')
                digit = true;
            else if (ch != '!' && ch != ' ' && ch != ',' && ch != '.' && ch != '+')
                return false;
        }

        return digit;
    }

    /// <summary>Moves one label line so its right edge = its number's right edge. False if no number was found.</summary>
    private bool Align(AtkTextNode* label)
    {
        var labelPtr = (nint)label;
        if (!this.walkParent.TryGetValue(labelPtr, out var parent) || parent == nint.Zero)
            return false;

        // The number is in the same fly text entry: under the label's parent, else one level higher (never the root).
        var number = this.FindNumber(parent, labelPtr);
        var space = parent;
        if (number == null && this.walkParent.TryGetValue(parent, out var grand) && grand != nint.Zero
            && this.walkParent.TryGetValue(grand, out var aboveGrand) && aboveGrand != nint.Zero)
        {
            number = this.FindNumber(grand, labelPtr);
            space = grand;
        }

        if (number == null)
            return false;

        // Right edge of the number, in the coordinate space of "space".
        if (!this.ToSpace((nint)number, space, out var numA, out var numB))
            return false;
        var target = (numA * RightEdge(number)) + numB;

        // Where the label's parent sits in that space (identity when it is the same node).
        float pA = 1f, pB = 0f;
        if (parent != space && !this.ToSpace(parent, space, out pA, out pB))
            return false;
        if (pA == 0f)
            return false;

        var res = &label->AtkResNode;
        var sx = res->ScaleX;
        var x = ((target - pB) / pA) - (sx * RightEdge(label)) - (res->OriginX * (1f - sx));

        if (!this.movedNodes.ContainsKey(labelPtr))
            this.movedNodes[labelPtr] = res->X;
        res->SetXFloat(x);
        return true;
    }

    private AtkTextNode* FindNumber(nint under, nint skip)
    {
        foreach (var n in this.textNodes)
        {
            if (n == skip || !this.IsUnder(n, under))
                continue;
            var text = (AtkTextNode*)n;
            if (IsNumberText(PlainText(text).Trim()))
                return text;
        }

        return null;
    }

    private bool IsUnder(nint node, nint ancestor)
    {
        var cur = node;
        while (this.walkParent.TryGetValue(cur, out var up) && up != nint.Zero)
        {
            if (up == ancestor)
                return true;
            cur = up;
        }

        return false;
    }

    /// <summary>x in the node's own space -> x in the ancestor's space is a*x + b (position, origin and scale of each node on the way).</summary>
    private bool ToSpace(nint node, nint ancestor, out float a, out float b)
    {
        a = 1f;
        b = 0f;
        var cur = node;
        while (cur != ancestor)
        {
            var r = (AtkResNode*)cur;
            var s = r->ScaleX;
            var off = r->X + (r->OriginX * (1f - s));
            b = (s * b) + off;
            a = s * a;
            if (!this.walkParent.TryGetValue(cur, out var up) || up == nint.Zero)
                return false;
            cur = up;
        }

        return true;
    }

    /// <summary>Right edge of the drawn text inside the node (its alignment inside its width), in the node's own space.</summary>
    private static float RightEdge(AtkTextNode* text)
    {
        ushort w = 0, h = 0;
        text->GetTextDrawSize(&w, &h);
        float width = text->AtkResNode.Width;
        var left = ((int)text->AlignmentType % 3) switch
        {
            1 => (width - w) / 2f, // center
            2 => width - w, // right
            _ => 0f, // left
        };
        return left + w;
    }

    private static string PlainText(AtkTextNode* text)
    {
        var bytes = text->NodeText.AsSpan();
        return bytes.Length == 0 ? string.Empty : SeString.Parse(bytes).TextValue;
    }

    /// <summary>Collects the visible text nodes of the addon and remembers which node each one was reached from.</summary>
    private void Walk(AtkResNode* first, nint parent)
    {
        for (var n = first; n != null; n = n->PrevSiblingNode)
            this.Visit(n, parent);
        if (first != null)
        {
            for (var n = first->NextSiblingNode; n != null; n = n->NextSiblingNode)
                this.Visit(n, parent);
        }
    }

    private void Visit(AtkResNode* node, nint parent)
    {
        var ptr = (nint)node;
        if (this.walkParent.ContainsKey(ptr) || !node->IsVisible())
            return;
        this.walkParent[ptr] = parent;

        if (node->Type == NodeType.Text)
            this.textNodes.Add(ptr);

        if ((ushort)node->Type >= 1000)
        {
            var component = node->GetComponent();
            if (component != null)
                this.Walk(component->UldManager.RootNode, ptr);
        }

        this.Walk(node->ChildNode, ptr);
    }
}
