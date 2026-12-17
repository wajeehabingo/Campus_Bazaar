using System.Text.RegularExpressions;

namespace Campus_Bazaar_v1.Services;

public static class RegistrationNumberHelper
{
    private static readonly Regex RegistrationNumberPattern = new(
        @"^20\d{2}-(?:BS-)?(?<department>DS|SE|BDA|APC)-\d{1,3}$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static bool TryGetDepartmentCode(string? registrationNumber, out string departmentCode)
    {
        departmentCode = string.Empty;
        if (string.IsNullOrWhiteSpace(registrationNumber))
        {
            return false;
        }

        var match = RegistrationNumberPattern.Match(registrationNumber.Trim());
        if (!match.Success)
        {
            return false;
        }

        departmentCode = DepartmentCodeHelper.NormalizeCode(match.Groups["department"].Value);
        return true;
    }
}
