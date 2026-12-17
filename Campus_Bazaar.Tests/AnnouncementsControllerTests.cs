using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Security.Claims;
using Campus_Bazaar_v1.Controllers;
using Campus_Bazaar_v1.DTOs;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Campus_Bazaar.Tests;

public class AnnouncementsControllerTests
{
    [Fact]
    public void CreateRequestRejectsBlankAndOversizeFields()
    {
        var request = new CreateAnnouncementRequestDto
        {
            Title = new string('T', 201),
            Body = " ",
            Department = "DS"
        };
        var results = new List<ValidationResult>();

        var isValid = Validator.TryValidateObject(
            request,
            new ValidationContext(request),
            results,
            validateAllProperties: true);

        Assert.False(isValid);
        Assert.NotEmpty(results);
    }

    [Fact]
    public async Task GetRejectsInvalidDepartmentBeforeOpeningDatabase()
    {
        var controller = CreateController();

        var result = await controller.GetAnnouncements(departmentId: 0);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task CreateRequiresAnAuthenticatedAdminIdentity()
    {
        var controller = CreateController();
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity())
            }
        };

        var result = await controller.CreateAnnouncement(
            new CreateAnnouncementRequestDto { Title = "Notice", Body = "Message", Department = "ALL" },
            CancellationToken.None);

        var status = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status403Forbidden, status.StatusCode);
    }

    [Fact]
    public void AdminListingAndMutationsRequireAdminRoleWhileStudentListingIsPublic()
    {
        var adminList = typeof(AnnouncementsController).GetMethod(nameof(AnnouncementsController.GetAdminAnnouncements));
        var create = typeof(AnnouncementsController).GetMethod(nameof(AnnouncementsController.CreateAnnouncement));
        var delete = typeof(AnnouncementsController).GetMethod(nameof(AnnouncementsController.DeleteAnnouncement));
        var studentList = typeof(AnnouncementsController).GetMethod(nameof(AnnouncementsController.GetAnnouncements));

        Assert.Equal("Admin", adminList?.GetCustomAttribute<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>()?.Roles);
        Assert.Equal("Admin", create?.GetCustomAttribute<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>()?.Roles);
        Assert.Equal("Admin", delete?.GetCustomAttribute<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>()?.Roles);
        Assert.NotNull(studentList?.GetCustomAttribute<Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute>());
    }

    [Fact]
    public void SqlScriptDefinesAdditiveAnnouncementPersistenceContract()
    {
        var scriptPath = Path.Combine(AppContext.BaseDirectory, "14_Announcements.sql");
        var script = File.ReadAllText(scriptPath);

        Assert.Contains("IF OBJECT_ID(N'dbo.Announcements', N'U') IS NULL", script, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("AnnouncementId INT IDENTITY", script, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Title NVARCHAR(200)", script, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Body NVARCHAR(4000)", script, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("PostedByUserId INT NOT NULL", script, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("FK_Announcements_Departments", script, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("FK_Announcements_Users", script, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("DROP TABLE", script, StringComparison.OrdinalIgnoreCase);
    }

    private static AnnouncementsController CreateController()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=CampusBazaarDb;Trusted_Connection=True;TrustServerCertificate=True;"
            })
            .Build();

        return new AnnouncementsController(configuration, NullLogger<AnnouncementsController>.Instance);
    }
}
