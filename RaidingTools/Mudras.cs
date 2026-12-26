using System;
using System.Collections.Generic;

namespace RaidingTools;

/// <summary>(12/26) owner 1.3.0: what opens the Mudra Helper's list.</summary>
public enum MudraPhase
{
    None,
    Mudra,
    Kassatsu,
    TenChiJin,
}

/// <summary>(12/26) owner 1.3.0: the mudra state at one moment (from the game's statuses, or from "Show test").</summary>
public sealed class MudraState
{
    public MudraPhase Phase;
    public int Param;          // the pressed mudras: 2 bits each, first press lowest (1 = Ten, 2 = Chi, 3 = Jin)
    public double Remaining;   // seconds left for the counter
    public bool Kassatsu;      // Katon / Hyoton are Goka Mekkyaku / Hyosho Ranryu (lv76+)
}

/// <summary>(12/26) owner 1.3.0: one line of the list: a Ninjutsu and the mudras still to press (none = ready).</summary>
public sealed class MudraRow
{
    public uint Id;
    public int[] Still = Array.Empty<int>();
}

/// <summary>
/// (12/26) owner 1.3.0: "I want it to be showing what are available combinations and also check katon can be from jin ten as
/// well." / "One of any can be shutiken so never show that up." / Kassatsu: "auto show ninjutsu that get buff by kassatsu and
/// all available combinations" / Ten Chi Jin: "continues mudra showing whats available until tenchijin buff is gone".
/// The rules only (no game access), so they can be tested outside the game. The combinations are the ones in the game's skill
/// texts: the last mudra decides, every mudra at most once.
/// </summary>
public static class Mudras
{
    public const int Ten = 1;
    public const int Chi = 2;
    public const int Jin = 3;

    private const uint Katon = 2266;
    private const uint Raiton = 2267;
    private const uint Hyoton = 2268;
    private const uint Huton = 2269;
    private const uint Doton = 2270;
    private const uint Suiton = 2271;
    private const uint GokaMekkyaku = 16491;
    private const uint HyoshoRanryu = 16492;
    private const int EnhancedKassatsuLevel = 76;   // Goka Mekkyaku / Hyosho Ranryu

    private const double MudraTime = 6;
    private const double KassatsuTime = 15;
    private const double TenChiJinTime = 6;

    // every way to every Ninjutsu; WayIds[i] is made with WayPresses[i]
    private static readonly uint[] WayIds =
    {
        Katon, Katon, Raiton, Raiton, Hyoton, Hyoton, Huton, Huton, Doton, Doton, Suiton, Suiton,
    };

    private static readonly int[][] WayPresses =
    {
        new int[] { Chi, Ten }, new int[] { Jin, Ten },
        new int[] { Ten, Chi }, new int[] { Jin, Chi },
        new int[] { Ten, Jin }, new int[] { Chi, Jin },
        new int[] { Jin, Chi, Ten }, new int[] { Chi, Jin, Ten },
        new int[] { Ten, Jin, Chi }, new int[] { Jin, Ten, Chi },
        new int[] { Ten, Chi, Jin }, new int[] { Chi, Ten, Jin },
    };

    /// <summary>The mudra's action (its icon and name); 0 = no mudra.</summary>
    public static uint ActionOf(int mudra)
    {
        if (mudra == Ten)
            return 2259;
        if (mudra == Chi)
            return 2261;
        return mudra == Jin ? 2263u : 0u;
    }

    private static int LevelOf(int mudra)
    {
        if (mudra == Ten)
            return 30;
        return mudra == Chi ? 35 : 45;
    }

    private static bool Learned(int[] presses, int level)
    {
        foreach (int m in presses)
        {
            if (level < LevelOf(m))
                return false;
        }

        return true;
    }

    /// <summary>The pressed mudras in order, or null when they can't become a Ninjutsu (the same mudra twice = Rabbit Medium).</summary>
    public static int[]? Pressed(int param)
    {
        if (param < 0 || param > 63)
            return null;
        int a = param & 3;
        int b = (param >> 2) & 3;
        int c = (param >> 4) & 3;
        if (a == 0)
            return param == 0 ? new int[0] : null;
        if (b == 0)
            return c == 0 ? new int[] { a } : null;
        if (a == b)
            return null;
        if (c == 0)
            return new int[] { a, b };
        if (c == a || c == b)
            return null;
        return new int[] { a, b, c };
    }

    /// <summary>The state from the three statuses (a time below 0 = that status is not on). Ten Chi Jin first, then the mudras,
    /// then Kassatsu.</summary>
    public static MudraState FromStatuses(double mudraTime, int mudraParam, double kassatsuTime, double tenChiJinTime, int tenChiJinParam)
    {
        var st = new MudraState();
        st.Kassatsu = kassatsuTime >= 0;
        if (tenChiJinTime >= 0)
        {
            st.Phase = MudraPhase.TenChiJin;
            st.Param = tenChiJinParam;
            st.Remaining = tenChiJinTime;
        }
        else if (mudraTime >= 0)
        {
            st.Phase = MudraPhase.Mudra;
            st.Param = mudraParam;
            st.Remaining = mudraTime;
        }
        else if (kassatsuTime >= 0)
        {
            st.Phase = MudraPhase.Kassatsu;
            st.Remaining = kassatsuTime;
        }

        return st;
    }

    /// <summary>The list: what can still be made, the fewest mudras left first.</summary>
    public static List<MudraRow> Available(MudraState st, int level)
    {
        var rows = new List<MudraRow>();
        if (st.Phase == MudraPhase.None)
            return rows;
        var pressed = Pressed(st.Param);
        if (pressed == null || (st.Phase == MudraPhase.Mudra && pressed.Length == 0))
            return rows;

        for (int left = 0; left <= 3; left++)
        {
            for (int i = 0; i < WayIds.Length; i++)
            {
                int[] way = WayPresses[i];
                if (way.Length - pressed.Length != left || !Learned(way, level) || !StartsWith(way, pressed))
                    continue;
                if (left == 0 && st.Phase == MudraPhase.TenChiJin)
                    continue;   // Ten Chi Jin has thrown it already
                uint id = WayIds[i];
                if (st.Phase == MudraPhase.Kassatsu && id != Katon && id != Hyoton)
                    continue;   // before the first mudra: the two Ninjutsu that Kassatsu changes
                if (st.Kassatsu && st.Phase != MudraPhase.TenChiJin && level >= EnhancedKassatsuLevel)
                {
                    if (id == Katon)
                        id = GokaMekkyaku;
                    else if (id == Hyoton)
                        id = HyoshoRanryu;
                }

                var row = new MudraRow();
                row.Id = id;
                row.Still = new int[left];
                for (int k = 0; k < left; k++)
                    row.Still[k] = way[pressed.Length + k];
                rows.Add(row);
            }
        }

        return rows;
    }

    private static bool StartsWith(int[] way, int[] pressed)
    {
        for (int k = 0; k < pressed.Length; k++)
        {
            if (way[k] != pressed[k])
                return false;
        }

        return true;
    }

    // ------------------------------------------------------------------
    //  "Show test": mudra presses in a loop
    // ------------------------------------------------------------------
    private const double TestPause = 2;   // "-" between two rounds
    private const double TestOpen = 3;    // Kassatsu / Ten Chi Jin is on, nothing pressed yet
    private const double TestStep = 1.5;  // between two presses

    private static readonly MudraPhase[] TestPhases =
    {
        MudraPhase.Mudra, MudraPhase.Mudra, MudraPhase.Mudra, MudraPhase.Mudra, MudraPhase.Mudra, MudraPhase.Kassatsu, MudraPhase.TenChiJin,
    };

    private static readonly int[][] TestPresses =
    {
        new int[] { Ten },             // below lv35 there is only Fuma Shuriken: the counter alone
        new int[] { Ten, Chi },
        new int[] { Chi, Ten },
        new int[] { Ten, Chi, Jin },
        new int[] { Jin, Ten },
        new int[] { Ten, Jin },
        new int[] { Ten, Chi, Jin },
    };

    private static readonly int[] TestFrom = { 30, 35, 35, 45, 45, 50, 70 };
    private static readonly int[] TestTo = { 34, 44, 44, 999, 999, 999, 999 };

    private static double TestLength(int round)
    {
        double steps = TestPresses[round].Length * TestStep;
        if (TestPhases[round] == MudraPhase.Mudra)
            return TestPause + steps;
        if (TestPhases[round] == MudraPhase.Kassatsu)
            return TestPause + TestOpen + steps;
        return TestPause + TestOpen + steps - TestStep;   // the third press ends Ten Chi Jin
    }

    /// <summary>The test's state, "seconds" after it was started.</summary>
    public static MudraState Test(double seconds, int level)
    {
        double loop = 0;
        for (int r = 0; r < TestPhases.Length; r++)
        {
            if (level >= TestFrom[r] && level <= TestTo[r])
                loop += TestLength(r);
        }

        var st = new MudraState();
        if (loop <= 0)
            return st;
        double t = seconds % loop;
        for (int r = 0; r < TestPhases.Length; r++)
        {
            if (level < TestFrom[r] || level > TestTo[r])
                continue;
            if (t >= TestLength(r))
            {
                t -= TestLength(r);
                continue;
            }

            t -= TestPause;
            if (t < 0)
                return st;   // pause: nothing is on
            var opened = TestPhases[r] != MudraPhase.Mudra;
            double sincePress = opened ? t - TestOpen : t;
            int count = sincePress < 0 ? 0 : Math.Min(TestPresses[r].Length, 1 + (int)(sincePress / TestStep));
            int param = 0;
            for (int k = 0; k < count; k++)
                param |= TestPresses[r][k] << (2 * k);

            if (TestPhases[r] == MudraPhase.TenChiJin)
                return FromStatuses(-1, 0, -1, TenChiJinTime - t, param);
            double kassatsu = opened ? KassatsuTime - t : -1;
            return FromStatuses(count > 0 ? MudraTime - sincePress : -1, param, kassatsu, -1, 0);
        }

        return st;
    }

    // ------------------------------------------------------------------
    //  Layout boxes (which mudra is in which box; 0 = the empty box of the crosshotbar)
    // ------------------------------------------------------------------

    /// <summary>True if the saved boxes hold Ten, Chi and Jin once each (and, with 4 boxes, one empty box).</summary>
    public static bool ValidBoxes(List<int>? boxes, int count)
    {
        if (boxes == null || boxes.Count != count)
            return false;
        for (int m = count == 4 ? 0 : 1; m <= 3; m++)
        {
            if (!boxes.Contains(m))
                return false;
        }

        return true;
    }
}
