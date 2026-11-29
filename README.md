# OneGTMLab.SamCrmCoverage

.NET library and command line tool (samcover). Give it a CSV of market segments with the number of accounts you could serve in each and how many of those accounts are already in your CRM, and it shows how much of your serviceable addressable market your CRM covers. The counts are your own; the tool never looks anything up and never calls a network. The report shows the number of segments, the total serviceable accounts, the total in the CRM, the total gap (accounts not yet in the CRM) and the overall coverage, then per segment the serviceable accounts, the accounts in the CRM, the gap, the coverage and the segment's share of the total gap, sorted by gap (largest first, then by name). It also names the segment with the largest gap and the segment with the lowest coverage (ties by name); a segment with 0 serviceable accounts has no coverage (shown as n/a) and is ignored for the lowest coverage. --target P is a coverage percent from 0 to 100 that is set by you and is off by default: when given, the report adds the accounts still missing in each segment to reach P, rounded up to a whole account (never below 0, so a segment already above the target needs none), and the total. Percentages have one decimal and are rounded half up. Segment names are compared trimmed and case-insensitively. A count that is not a non-negative whole number (the row is named), accounts_in_crm above serviceable_accounts (the segment is named), a duplicate segment, missing columns, a missing file, no rows, or a --target outside 0 to 100 stops the run with an error and a non-zero exit code.

Part of the [OneGTMLab](https://www.onegtmlab.dev) free GTM tools. Background on the idea: [serviceable addressable market](https://www.onegtmlab.dev/glossary/serviceable-addressable-market).

## Install

```
dotnet tool install --global OneGTMLab.SamCrmCoverage
# or as a library: dotnet add package OneGTMLab.SamCrmCoverage
```

## Use

CSV columns: segment, serviceable_accounts (accounts you could serve, from your own count), accounts_in_crm (how many of those are already in your CRM, never more than serviceable_accounts). Library: SamCrmCoverage.Compute(SamCrmCoverage.ParseCsv(text), target) returns the totals and one SegmentStats per segment. Command line: samcover segments.csv --target 80 (in the example below the project is run from source).

```
$ dotnet run --project src/OneGTMLab.SamCrmCoverage -- sample.csv --target 80
segments: 5
total serviceable: 1000
total in CRM: 610
total gap: 390
overall coverage: 61.0%

segment    serviceable  in CRM  gap  coverage  share of gap
Segment B          250     100  150     40.0%         38.5%
Segment D          200      60  140     30.0%         35.9%
Segment A          400     300  100     75.0%         25.6%
Segment C          150     150    0    100.0%          0.0%
Segment E            0       0    0       n/a          0.0%

largest gap: Segment B (150 accounts)
lowest coverage: Segment D (30.0%)

accounts still missing to reach 80% coverage:
Segment B  100
Segment D  100
Segment A   20
Segment C    0
Segment E    0
total missing: 220
```

## Test

```
dotnet run --project tests
```

Offline, no network calls, no dependencies beyond the language runtime. MIT licensed.
