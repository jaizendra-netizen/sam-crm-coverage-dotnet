using System.Globalization;
using OneGTMLab.SamCrmCoverage;

const string Usage = "usage: samcover segments.csv [--target P]\nCSV columns: segment, serviceable_accounts (accounts you could serve, from your own count), accounts_in_crm (how many of those are already in your CRM). --target P is the coverage percent you want (0 to 100); it is set by you and is off by default. More: https://www.onegtmlab.dev/glossary/serviceable-addressable-market";

if (args.Length == 0 || args[0] is "-h" or "--help")
{
    Console.Error.WriteLine(Usage);
    return 2;
}
try
{
    string? path = null;
    decimal? target = null;
    for (int i = 0; i < args.Length; i++)
    {
        if (args[i] == "--target")
        {
            if (i + 1 >= args.Length) throw new ArgumentException("--target needs a number from 0 to 100");
            if (!decimal.TryParse(args[++i], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var t) || t < 0 || t > 100)
                throw new ArgumentException($"--target '{args[i]}' must be a number from 0 to 100");
            target = t;
        }
        else if (args[i].StartsWith("--", StringComparison.Ordinal)) throw new ArgumentException("unknown option " + args[i]);
        else if (path == null) path = args[i];
        else throw new ArgumentException("only one CSV file is allowed");
    }
    if (path == null) throw new ArgumentException("no CSV file given");
    Console.Write(SamCrmCoverage.Format(SamCrmCoverage.Compute(SamCrmCoverage.ParseCsv(File.ReadAllText(path)), target)));
    return 0;
}
catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException)
{
    Console.Error.WriteLine("error: " + e.Message);
    return 1;
}
