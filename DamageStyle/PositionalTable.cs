using System.Collections.Generic;

namespace DamageStyle;

/// <summary>
/// (12/06) The built-in positional table. Since v0.3.1 (owner's choice B) it is only the FALLBACK, used when
/// DamageInfo's table can't be downloaded and there is no saved copy.
/// UPDATE THIS FILE when a patch changes MNK / DRG / NIN / SAM / RPR / VPR potencies or traits
/// (see Documents/Claude Dalamud/UPDATE_LIST.md on the owner's PC).
/// HitValues = the damage effect's bonus percent (Param2) when the positional landed:
/// floor(bonus potency / potency dealt * 100), bonus = combo bonus + positional bonus.
/// Numbers worked out from the official Job Guide potencies. Each action also accepts the rounded value (floor + 1
/// where rounding differs) in case the game rounds; no hit value equals a miss value of the same action.
/// NOT included: Viper's Flanksting Strike, Flanksbane Fang, Hindsting Strike, Hindsbane Fang. Their numbers don't
/// fit the tooltips (the game seems to count a hidden combo bonus); they need an in-game check first.
/// Their bonus values are written to the Dalamud log (/xllog) so they can be added later.
/// </summary>
public static class PositionalTable
{
    /// <summary>Patch the numbers were made for (official Job Guide, Patch 7.5, checked 2026-12-06).</summary>
    public const string Patch = "7.5";

    /// <summary>Character level the numbers are for (other levels: no positional result).</summary>
    public const byte Level = 100;

    public sealed record PositionalAction(string Name, string Side, HashSet<byte> HitValues);

    public static readonly Dictionary<uint, PositionalAction> Actions = new()
    {
        // MNK
        [66] = new("Demolish", "rear", new HashSet<byte> { 14 }),
        // MNK: plain 16, Coeurl's Fury 11 (12)
        [36947] = new("Pouncing Coeurl", "flank", new HashSet<byte> { 16, 11, 12 }),
        // DRG: 22, comboed 58 (59); miss comboed 53
        [25772] = new("Chaotic Spring", "rear", new HashSet<byte> { 22, 58, 59 }),
        // DRG
        [3556] = new("Wheeling Thrust", "rear", new HashSet<byte> { 22, 58, 59 }),
        // DRG
        [3554] = new("Fang and Claw", "flank", new HashSet<byte> { 22, 58, 59 }),
        // NIN: 21, Kazematoi 15 (16), comboed 52, comboed + Kazematoi 42 (43); misses 0/45/36
        [2255] = new("Aeolian Edge", "rear", new HashSet<byte> { 21, 15, 16, 52, 42, 43 }),
        // NIN: 20, comboed 52; miss comboed 45
        [3563] = new("Armor Crush", "flank", new HashSet<byte> { 20, 52 }),
        // SAM: 23 (24), comboed / Meikyo 61 (62); miss comboed 56 (57)
        [7481] = new("Gekko", "rear", new HashSet<byte> { 23, 24, 61, 62 }),
        // SAM
        [7482] = new("Kasha", "flank", new HashSet<byte> { 23, 24, 61, 62 }),
        // RPR: 10 (11), Enhanced 9 (10)
        [24382] = new("Gibbet", "flank", new HashSet<byte> { 10, 11, 9 }),
        // RPR
        [24383] = new("Gallows", "rear", new HashSet<byte> { 10, 11, 9 }),
        // RPR: 7 (8), Enhanced 7
        [36970] = new("Executioner's Gibbet", "flank", new HashSet<byte> { 7, 8 }),
        // RPR
        [36971] = new("Executioner's Gallows", "rear", new HashSet<byte> { 7, 8 }),
        // VPR
        [34621] = new("Hunter's Coil", "flank", new HashSet<byte> { 7 }),
        // VPR
        [34622] = new("Swiftskin's Coil", "rear", new HashSet<byte> { 7 }),
    };

    /// <summary>Viper finishers: not judged yet, only logged (see above).</summary>
    public static readonly HashSet<uint> LogOnly = new() { 34610, 34611, 34612, 34613 };
}
