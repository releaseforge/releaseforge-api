namespace ReleaseForge.Application.Common.Dto;

public sealed record TeamMemberDto(Guid UserId, string Role);

public sealed record TeamMemberInput(Guid UserId, string Role);
