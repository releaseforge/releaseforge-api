using ReleaseForge.Infrastructure.Identity;

namespace ReleaseForge.Application.Tests;

public class AppRolesTests
{
    [Fact]
    public void ReleaseManager_CanManageTrackedDeployments()
    {
        var managers = AppRoles.TrackerManagers.Split(',');

        Assert.Contains(AppRoles.ReleaseManager, managers);
        Assert.Contains(AppRoles.DevOps, managers);
        Assert.Contains(AppRoles.Admin, managers);
    }

    [Fact]
    public void Contributors_CanPostUpdates_ButOnlyManagersCanCreateOrClose()
    {
        var contributors = AppRoles.TrackerContributors.Split(',');
        var managers = AppRoles.TrackerManagers.Split(',');

        Assert.Contains(AppRoles.QA, contributors);
        Assert.Contains(AppRoles.Developer, contributors);
        Assert.DoesNotContain(AppRoles.QA, managers);
        Assert.DoesNotContain(AppRoles.Developer, managers);
    }
}
