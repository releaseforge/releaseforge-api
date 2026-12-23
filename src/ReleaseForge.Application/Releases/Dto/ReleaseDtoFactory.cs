using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Application.Releases.Dto;

internal static class ReleaseDtoFactory
{
    public static ReleaseDto From(Release release) => new(
        release.Id,
        release.ProductId,
        release.Version,
        release.Title,
        release.Description,
        release.Status.ToString(),
        release.CreatedAt,
        release.ReleasedAt,
        release.Items
            .Select(item => new ReleaseItemDto(item.ServiceId, item.ServiceVersion))
            .OrderBy(item => item.ServiceId)
            .ToList());
}
