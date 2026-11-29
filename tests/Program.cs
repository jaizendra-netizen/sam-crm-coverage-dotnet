using System.Diagnostics;
using OneGTMLab.SamCrmCoverage;
var fail = 0;
void Check(string name, bool ok) { Console.WriteLine((ok ? "ok   " : "FAIL ") + name); if (!ok) fail++; }
bool Near(decimal? a, decimal b) => a != null && Math.Abs(a.Value - b) < 0.0000001m;
static bool Throws(Action a, string? contains = null) { try { a(); return false; } catch (ArgumentException e) { return contains == null || e.Message.Contains(contains); } }

var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
var csv = File.ReadAllText(Path.Combine(root, "sample.csv"));
var rows = SamCrmCoverage.ParseCsv(csv);
Check("5 rows read", rows.Count == 5 && rows[0].Segment == "Segment A" && rows[3].InCrm == 60);
var r = SamCrmCoverage.Compute(rows);
// Hand count. Serviceable 400+250+150+200+0 = 1000. In CRM 300+100+150+60+0 = 610. Gap 390. Overall 610/1000 = 61.0%.
// Gaps: A 100, B 150, C 0, D 140, E 0 (sum 390). Coverage: A 75.0, B 40.0, C 100.0, D 30.0, E n/a (0 serviceable).
// Share of gap: A 100/390 = 25.6, B 150/390 = 38.5, D 140/390 = 35.9, C 0.0, E 0.0.
Check("totals 1000 / 610 / gap 390, overall 61.0", r.TotalServiceable == 1000 && r.TotalInCrm == 610 && r.TotalGap == 390 && Near(r.OverallCoverage, 61.0m));
Check("sorted by gap desc then name: B, D, A, C, E", r.Segments.Select(s => s.Segment).SequenceEqual(new[] { "Segment B", "Segment D", "Segment A", "Segment C", "Segment E" }));
Check("gaps 150, 140, 100, 0, 0", r.Segments.Select(s => s.Gap).SequenceEqual(new long[] { 150, 140, 100, 0, 0 }));
Check("coverage 40.0, 30.0, 75.0, 100.0 and n/a for 0 serviceable", Near(r.Segments[0].Coverage, 40.0m) && Near(r.Segments[1].Coverage, 30.0m) && Near(r.Segments[2].Coverage, 75.0m) && Near(r.Segments[3].Coverage, 100.0m) && r.Segments[4].Coverage == null);
Check("share of gap 38.5, 35.9, 25.6, 0.0, 0.0", Near(r.Segments[0].GapShare, 38.5m) && Near(r.Segments[1].GapShare, 35.9m) && Near(r.Segments[2].GapShare, 25.6m) && Near(r.Segments[3].GapShare, 0.0m) && Near(r.Segments[4].GapShare, 0.0m));
Check("largest gap Segment B (150)", r.LargestGap?.Segment == "Segment B" && r.LargestGap.Gap == 150);
Check("lowest coverage Segment D, the zero-serviceable segment is ignored", r.LowestCoverage?.Segment == "Segment D");
Check("no target means no missing numbers", r.Target == null && r.TotalMissingToTarget == null && r.Segments.All(s => s.MissingToTarget == null));
var t = SamCrmCoverage.Compute(rows, 80m);
// Target 80: ceil(400 x 0.8) = 320 - 300 = 20; B 200 - 100 = 100; C 120 - 150 below 0 so 0; D 160 - 60 = 100; E 0. Total 220.
Check("target 80: A 20, B 100, C 0, D 100, E 0, total 220", t.Segments.Select(s => s.MissingToTarget).SequenceEqual(new long?[] { 100, 100, 20, 0, 0 }) && t.TotalMissingToTarget == 220);
Check("target 33.3 rounds up: 10 accounts need ceil(3.33) = 4", SamCrmCoverage.Compute(new[] { new SegmentRow("X", 10, 0, 2) }, 33.3m).TotalMissingToTarget == 4);
Check("target 0 needs nothing and target 100 needs the whole gap", SamCrmCoverage.Compute(rows, 0m).TotalMissingToTarget == 0 && SamCrmCoverage.Compute(rows, 100m).TotalMissingToTarget == 390);
var text = SamCrmCoverage.Format(t);
Check("format has totals, n/a, largest gap, lowest coverage and target section", text.Contains("total serviceable: 1000") && text.Contains("overall coverage: 61.0%") && text.Contains("n/a") && text.Contains("largest gap: Segment B (150 accounts)") && text.Contains("lowest coverage: Segment D (30.0%)") && text.Contains("reach 80% coverage") && text.Contains("total missing: 220"));
// Ties by name for the largest gap and the lowest coverage.
var tie = SamCrmCoverage.Compute(SamCrmCoverage.ParseCsv("segment,serviceable_accounts,accounts_in_crm\nZed,10,5\nAbe,10,5\n"));
Check("ties are broken by name", tie.LargestGap?.Segment == "Abe" && tie.LowestCoverage?.Segment == "Abe");
var none = SamCrmCoverage.Compute(SamCrmCoverage.ParseCsv("segment,serviceable_accounts,accounts_in_crm\nOnly,5,5\n"));
Check("no gap at all: no largest gap and share of gap n/a", none.LargestGap == null && none.Segments[0].GapShare == null && Near(none.OverallCoverage, 100.0m));
Check("columns in any order, quoted segment with a comma", SamCrmCoverage.ParseCsv("accounts_in_crm,Segment,serviceable_accounts\n1,\"a, b\",2\n")[0].Segment == "a, b");

// Errors.
Check("accounts_in_crm above serviceable names the segment", Throws(() => SamCrmCoverage.ParseCsv("segment,serviceable_accounts,accounts_in_crm\nBig,5,6\n"), "'Big'"));
Check("bad number names the row", Throws(() => SamCrmCoverage.ParseCsv("segment,serviceable_accounts,accounts_in_crm\nA,5,1\nB,x,1\n"), "row 3"));
Check("negative number is refused", Throws(() => SamCrmCoverage.ParseCsv("segment,serviceable_accounts,accounts_in_crm\nA,-5,1\n"), "non-negative"));
Check("decimal number is refused", Throws(() => SamCrmCoverage.ParseCsv("segment,serviceable_accounts,accounts_in_crm\nA,5.5,1\n"), "row 2"));
Check("duplicate segment is refused", Throws(() => SamCrmCoverage.ParseCsv("segment,serviceable_accounts,accounts_in_crm\nA,5,1\na ,6,1\n"), "duplicate segment"));
Check("missing column", Throws(() => SamCrmCoverage.ParseCsv("segment,serviceable_accounts\nA,5\n"), "accounts_in_crm"));
Check("no rows", Throws(() => SamCrmCoverage.ParseCsv("segment,serviceable_accounts,accounts_in_crm\n"), "no data rows"));
Check("empty input", Throws(() => SamCrmCoverage.ParseCsv("")));
Check("target above 100 is refused", Throws(() => SamCrmCoverage.Compute(rows, 101m), "--target"));
Check("target below 0 is refused", Throws(() => SamCrmCoverage.Compute(rows, -1m), "--target"));

// Command line.
var dll = Path.Combine(AppContext.BaseDirectory, "OneGTMLab.SamCrmCoverage.dll");
(int code, string err, string outp) Run(params string[] a)
{
    var psi = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet") { RedirectStandardError = true, RedirectStandardOutput = true };
    psi.ArgumentList.Add(dll);
    foreach (var x in a) psi.ArgumentList.Add(x);
    using var p = Process.Start(psi)!;
    var o = p.StandardOutput.ReadToEnd(); var e = p.StandardError.ReadToEnd();
    p.WaitForExit();
    return (p.ExitCode, e, o);
}
var miss = Run(Path.Combine(root, "does-not-exist.csv"));
Check("CLI: missing file exits non-zero with an error message", miss.code != 0 && miss.err.StartsWith("error:"));
var bad = Run(Path.Combine(root, "sample.csv"), "--target", "150");
Check("CLI: --target 150 exits non-zero", bad.code != 0 && bad.err.Contains("--target"));
var good = Run(Path.Combine(root, "sample.csv"), "--target", "80");
Check("CLI: sample with target runs with exit 0", good.code == 0 && good.outp.Contains("total missing: 220"));
return fail;
