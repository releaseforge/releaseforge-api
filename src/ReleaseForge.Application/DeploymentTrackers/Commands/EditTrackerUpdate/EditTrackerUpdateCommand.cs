using MediatR;
using ReleaseForge.Application.DeploymentTrackers.Dto;

namespace ReleaseForge.Application.DeploymentTrackers.Commands.EditTrackerUpdate;

/// <summary>
/// <paramref name="EditorCanEditAny"/> is true for DevOps and Admin, who may correct any
/// update. Everyone else may only edit an update they posted themselves.
/// </summary>
public sealed record EditTrackerUpdateCommand(
    Guid UpdateId,
    Guid EditedById,
    bool EditorCanEditAny,
    string Summary,
    string? DetailsHtml,
    string? Notes,
    uint RowVersion) : IRequest<DeploymentTrackerUpdateDto>;
