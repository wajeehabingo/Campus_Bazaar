namespace Campus_Bazaar_v1.Services;

public static class DepartmentCodeHelper
{
    private static readonly HashSet<string> AppliedComputingCodes =
        new(StringComparer.OrdinalIgnoreCase) { "APC", "AC", "ACP" };

    public static string NormalizeCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return string.Empty;

        var trimmed = code.Trim().ToUpperInvariant();
        return AppliedComputingCodes.Contains(trimmed) ? "APC" : trimmed;
    }

    public static bool IsAppliedComputing(string? code)
    {
        return !string.IsNullOrWhiteSpace(code) &&
               AppliedComputingCodes.Contains(code.Trim());
    }
}
