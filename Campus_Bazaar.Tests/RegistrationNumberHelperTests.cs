using System.Reflection;
using Campus_Bazaar_v1.Controllers;
using Campus_Bazaar_v1.Services;
using Microsoft.AspNetCore.Authorization;
using Xunit;

namespace Campus_Bazaar.Tests;

public class RegistrationNumberHelperTests
{
    [Theory]
    [InlineData("2025-DS-04", "DS")]
    [InlineData("2025-SE-201", "SE")]
    [InlineData("2025-BDA-01", "BDA")]
    [InlineData("2025-APC-12", "APC")]
    [InlineData("2023-BS-DS-01", "DS")]
    [InlineData("2025-bs-apc-12", "APC")]
    public void TryGetDepartmentCodeParsesSupportedFormats(string registrationNumber, string expectedDepartment)
    {
        Assert.True(RegistrationNumberHelper.TryGetDepartmentCode(registrationNumber, out var department));
        Assert.Equal(expectedDepartment, department);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("2025-XX-01")]
    [InlineData("2025-DS-")]
    [InlineData("2025-DS-1234")]
    [InlineData("2025-BS-SE-01-extra")]
    public void TryGetDepartmentCodeRejectsUnsupportedFormats(string? registrationNumber)
    {
        Assert.False(RegistrationNumberHelper.TryGetDepartmentCode(registrationNumber, out var department));
        Assert.Equal(string.Empty, department);
    }

    [Fact]
    public void AiAssistantControllerRequiresAuthentication()
    {
        Assert.NotNull(typeof(AiAssistantController).GetCustomAttribute<AuthorizeAttribute>());
        Assert.Null(typeof(AiAssistantController).GetCustomAttribute<AllowAnonymousAttribute>());
    }
}
