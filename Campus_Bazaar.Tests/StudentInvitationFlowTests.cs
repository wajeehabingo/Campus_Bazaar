using System.ComponentModel.DataAnnotations;
using System.Reflection;
using Campus_Bazaar_v1.Controllers;
using Campus_Bazaar_v1.DTOs;
using Microsoft.AspNetCore.Authorization;
using Xunit;

namespace Campus_Bazaar.Tests;

public class StudentInvitationFlowTests
{
    [Fact]
    public void RosterImportRequiresAdminRole()
    {
        var authorization = typeof(StudentInvitationsController).GetCustomAttribute<AuthorizeAttribute>();

        Assert.NotNull(authorization);
        Assert.Equal("Admin", authorization.Roles);
    }

    [Fact]
    public void RegistrationRequiresOneTimeInvitationCode()
    {
        var property = typeof(RegisterRequestDto).GetProperty(nameof(RegisterRequestDto.InvitationCode));

        Assert.NotNull(property);
        Assert.NotNull(property.GetCustomAttribute<RequiredAttribute>());
        Assert.Equal(32, property.GetCustomAttribute<MinLengthAttribute>()?.Length);
    }
}
