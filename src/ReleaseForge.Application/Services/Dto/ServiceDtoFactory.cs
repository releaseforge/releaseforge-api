using ReleaseForge.Application.Common.Dto;
using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Application.Services.Dto;

internal static class ServiceDtoFactory
{
    public static ServiceDto From(Service service) => new(
        service.Id,
        service.ProductId,
        service.Name,
        service.Slug,
        service.Kind.ToString(),
        service.Description,
        service.RepositoryUrl,
        service.DefaultBranch,
        service.Path,
        service.DevOpsOwnerId,
        service.CreatedAt,
        service.UpdatedAt,
        service.Members
            .Select(member => new TeamMemberDto(member.UserId, member.Role))
            .ToList());
}
