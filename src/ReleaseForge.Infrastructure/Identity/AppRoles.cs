namespace ReleaseForge.Infrastructure.Identity;

/// <summary>Roles stored by ASP.NET Core Identity and sent in the JWT role claims.</summary>
public static class AppRoles
{
    public const string Admin = "Admin";
    public const string ReleaseManager = "ReleaseManager";
    public const string Developer = "Developer";
    public const string Viewer = "Viewer";
    public const string DevOps = "DevOps";
    public const string QA = "QA";

    /// <summary>Admin and ReleaseManager: manage products, services, environments, pipelines and releases.</summary>
    public const string Writers = Admin + "," + ReleaseManager;

    /// <summary>Writers plus Developer: create and drive deployments.</summary>
    public const string Operators = Admin + "," + ReleaseManager + "," + Developer;

    /// <summary>Admin, DevOps and ReleaseManager: create, start and close tracked deployments.</summary>
    public const string TrackerManagers = Admin + "," + DevOps + "," + ReleaseManager;

    /// <summary>TrackerManagers plus QA and Developer: post, edit and attach to tracker updates.</summary>
    public const string TrackerContributors = Admin + "," + DevOps + "," + QA + "," + Developer + "," + ReleaseManager;

    public static readonly string[] All = [Admin, ReleaseManager, Developer, Viewer, DevOps, QA];
}
