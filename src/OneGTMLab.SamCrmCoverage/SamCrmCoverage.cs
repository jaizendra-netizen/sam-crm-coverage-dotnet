using System.Globalization;
using System.Text;

namespace OneGTMLab.SamCrmCoverage;

/// <summary>One CSV row: a segment, the accounts you could serve and how many of them are in your CRM. Line is the CSV line.</summary>
public sealed record SegmentRow(string Segment, long Serviceable, long InCrm, int Line);

/// <summary>Numbers for one segment. Coverage and GapShare are null when there is nothing to divide by (n/a). Missing is set only when a target was given.</summary>
public sealed record SegmentStats(string Segment, long Serviceable, long InCrm, long Gap, decimal? Coverage, decimal? GapShare, long? MissingToTarget);

/// <summary>Result: totals, per segment numbers (largest gap first), the largest gap and the lowest coverage. Target is the percent you set, or null.</summary>
public sealed record CoverageResult(
    long TotalServiceable, long TotalInCrm, long TotalGap, decimal? OverallCoverage,
    IReadOnlyList<SegmentStats> Segments, SegmentStats? LargestGap, SegmentStats? LowestCoverage,
    decimal? Target, long? TotalMissingToTarget);

public static class SamCrmCoverage
{
    /// <summary>Split one CSV line. Double quotes may wrap a cell, and "" inside quotes is a quote.</summary>
    public static List<string> SplitLine(string line)
    {
        var cells = new List<string>();
        var sb = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else sb.Append(c);
            }
            else if (c == '"') quoted = true;
            else if (c == ',') { cells.Add(sb.ToString()); sb.Clear(); }
            else sb.Append(c);
        }
        cells.Add(sb.ToString());
        return cells;
    }

    static long ParseCount(string raw, int line, string seg, string column)
    {
        if (raw.Length == 0 || !raw.All(char.IsAsciiDigit) || !long.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var v))
            throw new ArgumentException($"row {line} ({seg}): {column} '{raw}' is not a non-negative whole number");
        return v;
    }

    /// <summary>Parse the CSV text. Columns segment, serviceable_accounts and accounts_in_crm are found by header name (any order, any case).</summary>
    public static List<SegmentRow> ParseCsv(string text)
    {
        var all = text.TrimStart('﻿').Replace("\r", "").Split('\n');
        int headLine = -1;
        for (int i = 0; i < all.Length; i++) if (all[i].Trim().Length > 0) { headLine = i; break; }
        if (headLine < 0) throw new ArgumentException("empty input");
        var head = SplitLine(all[headLine]).Select(h => h.Trim().ToLowerInvariant()).ToList();
        int si = head.IndexOf("segment"), vi = head.IndexOf("serviceable_accounts"), ci = head.IndexOf("accounts_in_crm");
        var missing = new List<string>();
        if (si < 0) missing.Add("segment");
        if (vi < 0) missing.Add("serviceable_accounts");
        if (ci < 0) missing.Add("accounts_in_crm");
        if (missing.Count > 0) throw new ArgumentException("missing column(s): " + string.Join(", ", missing));
        int need = Math.Max(si, Math.Max(vi, ci)) + 1;
        var rows = new List<SegmentRow>();
        var seen = new Dictionary<string, int>();
        for (int i = headLine + 1; i < all.Length; i++)
        {
            if (all[i].Trim().Length == 0) continue;
            int line = i + 1;
            var f = SplitLine(all[i]);
            if (f.Count < need) throw new ArgumentException($"row {line}: expected at least {need} cells but found {f.Count}");
            var seg = f[si].Trim();
            if (seg.Length == 0) throw new ArgumentException($"row {line}: empty segment");
            var key = seg.ToLowerInvariant();
            if (seen.TryGetValue(key, out var first)) throw new ArgumentException($"row {line}: duplicate segment '{seg}' (first on row {first})");
            seen[key] = line;
            long v = ParseCount(f[vi].Trim(), line, seg, "serviceable_accounts");
            long c = ParseCount(f[ci].Trim(), line, seg, "accounts_in_crm");
            if (c > v) throw new ArgumentException($"row {line}: segment '{seg}' has accounts_in_crm {c} above serviceable_accounts {v}");
            rows.Add(new SegmentRow(seg, v, c, line));
        }
        if (rows.Count == 0) throw new ArgumentException("no data rows");
        return rows;
    }

    static decimal Pct(long part, long whole) => Math.Round(part * 100m / whole, 1, MidpointRounding.AwayFromZero);

    /// <summary>Compute coverage. target (0 to 100) is the coverage percent you want, set by you; null leaves it off. The accounts needed for a segment are ceil(serviceable x target / 100) minus the accounts already in the CRM, never below 0.</summary>
    public static CoverageResult Compute(IEnumerable<SegmentRow> input, decimal? target = null)
    {
        if (target is < 0 or > 100) throw new ArgumentException("--target must be a number from 0 to 100");
        var rows = input.ToList();
        if (rows.Count == 0) throw new ArgumentException("no data rows");
        long tv = rows.Sum(r => r.Serviceable), tc = rows.Sum(r => r.InCrm), tg = tv - tc;
        var stats = rows.Select(r =>
        {
            long gap = r.Serviceable - r.InCrm;
            long? miss = target == null ? null : Math.Max(0, (long)Math.Ceiling(r.Serviceable * target.Value / 100m) - r.InCrm);
            return new SegmentStats(r.Segment, r.Serviceable, r.InCrm, gap,
                r.Serviceable == 0 ? null : Pct(r.InCrm, r.Serviceable), tg == 0 ? null : Pct(gap, tg), miss);
        }).OrderByDescending(s => s.Gap).ThenBy(s => s.Segment, StringComparer.Ordinal).ToList();
        var largest = tg == 0 ? null : stats[0];
        var withCov = stats.Where(s => s.Serviceable > 0).ToList();
        var lowest = withCov.Count == 0 ? null : withCov.OrderBy(s => (decimal)(s.InCrm * 100m / s.Serviceable)).ThenBy(s => s.Segment, StringComparer.Ordinal).First();
        return new CoverageResult(tv, tc, tg, tv == 0 ? null : Pct(tc, tv), stats, largest, lowest, target,
            target == null ? null : stats.Sum(s => s.MissingToTarget!.Value));
    }

    static string One(decimal? v) => v == null ? "n/a" : v.Value.ToString("0.0", CultureInfo.InvariantCulture) + "%";
    static string N(long v) => v.ToString(CultureInfo.InvariantCulture);

    /// <summary>Plain text report. Percentages have one decimal, rounded half up.</summary>
    public static string Format(CoverageResult r)
    {
        var sb = new StringBuilder();
        sb.Append("segments: ").Append(r.Segments.Count).Append('\n');
        sb.Append("total serviceable: ").Append(N(r.TotalServiceable)).Append('\n');
        sb.Append("total in CRM: ").Append(N(r.TotalInCrm)).Append('\n');
        sb.Append("total gap: ").Append(N(r.TotalGap)).Append('\n');
        sb.Append("overall coverage: ").Append(One(r.OverallCoverage)).Append("\n\n");
        var rows = new List<string[]> { new[] { "segment", "serviceable", "in CRM", "gap", "coverage", "share of gap" } };
        foreach (var s in r.Segments)
            rows.Add(new[] { s.Segment, N(s.Serviceable), N(s.InCrm), N(s.Gap), One(s.Coverage), One(s.GapShare) });
        var w = new int[6];
        foreach (var row in rows) for (int i = 0; i < 6; i++) w[i] = Math.Max(w[i], row[i].Length);
        foreach (var row in rows)
        {
            sb.Append(row[0].PadRight(w[0]));
            for (int i = 1; i < 6; i++) sb.Append("  ").Append(row[i].PadLeft(w[i]));
            sb.Append('\n');
        }
        sb.Append('\n');
        sb.Append("largest gap: ").Append(r.LargestGap == null ? "none (no gap)" : $"{r.LargestGap.Segment} ({N(r.LargestGap.Gap)} accounts)").Append('\n');
        sb.Append("lowest coverage: ").Append(r.LowestCoverage == null ? "none (no serviceable accounts)" : $"{r.LowestCoverage.Segment} ({One(r.LowestCoverage.Coverage)})").Append('\n');
        if (r.Target != null)
        {
            sb.Append('\n');
            sb.Append("accounts still missing to reach ").Append(r.Target.Value.ToString("0.##", CultureInfo.InvariantCulture)).Append("% coverage:\n");
            int sw = r.Segments.Max(s => s.Segment.Length);
            foreach (var s in r.Segments) sb.Append(s.Segment.PadRight(sw)).Append("  ").Append(N(s.MissingToTarget!.Value).PadLeft(N(r.TotalMissingToTarget!.Value).Length)).Append('\n');
            sb.Append("total missing: ").Append(N(r.TotalMissingToTarget!.Value)).Append('\n');
        }
        return sb.ToString();
    }
}
