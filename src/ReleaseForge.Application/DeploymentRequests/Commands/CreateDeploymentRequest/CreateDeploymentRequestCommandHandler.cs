using MediatR;
using ReleaseForge.Application.Common.Exceptions;
using ReleaseForge.Application.DeploymentRequests.Dto;
using ReleaseForge.Application.Emails;
using ReleaseForge.Application.DeploymentRequests.Emails;
using ReleaseForge.Application.DeploymentTrackers;
using ReleaseForge.Application.Ports;
using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Application.DeploymentRequests.Commands.CreateDeploymentRequest;

internal sealed class CreateDeploymentRequestCommandHandler(
    IProductRepository productRepository,
    IReleaseRepository releaseRepository,
    IEnvironmentRepository environmentRepository,
    IDeploymentRequestRepository deploymentRequestRepository,
    ServerEmailQueue emailQueue,
    IUserDirectory userDirectory,
    IHtmlSanitizer sanitizer,
    DeploymentRequestEmailBuilder emailBuilder,
    IUnitOfWork unitOfWork) : IRequestHandler<CreateDeploymentRequestCommand, DeploymentRequestDto>
{
    /// <summary>Mirrors AppRoles.Operators: only these roles may approve a deployment.</summary>
    private static readonly HashSet<string> ApproverRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        "Admin",
        "ReleaseManager",
        "Developer"
    };

    public async Task<DeploymentRequestDto> Handle(
        CreateDeploymentRequestCommand request,
        CancellationToken cancellationToken)
    {
        var product = await productRepository.GetByIdAsync(request.ProductId, cancellationToken)
            ?? throw new NotFoundException("Product", request.ProductId);

        var release = await releaseRepository.GetByIdAsync(request.ProductId, request.ReleaseId, cancellationToken)
            ?? throw new NotFoundException("Release", request.ReleaseId);

        var environments = await environmentRepository.GetByProductIdAsync(request.ProductId, cancellationToken);
        var environment = environments.FirstOrDefault(environment => environment.Id == request.EnvironmentId)
            ?? throw new NotFoundException("Environment", request.EnvironmentId);

        var serviceIds = request.ServiceIds
            .Where(serviceId => release.Items.Any(item => item.ServiceId == serviceId))
            .Distinct()
            .ToList();

        if (serviceIds.Count == 0)
            throw new ValidationException("ServiceIds", "Select at least one service included in this release.");

        var notesHtml = sanitizer.Sanitize(request.NotesHtml);
        if (string.IsNullOrWhiteSpace(notesHtml))
            throw new ValidationException("NotesHtml", "Describe what is being deployed.");

        TrackerContentLimits.EnsureRichText(notesHtml, nameof(request.NotesHtml));

        var approverIds = (request.ApproverIds ?? []).Distinct().ToList();

        if (approverIds.Count == 0)
            throw new ValidationException("ApproverIds", "Choose at least one approver.");

        if (approverIds.All(approverId => approverId == request.RequestedById))
            throw new ValidationException("ApproverIds", "At least one approver must be someone other than the requester.");

        var users = await userDirectory.GetAllAsync(cancellationToken);
        var usersById = users
            .Where(user => user.Id != Guid.Empty)
            .GroupBy(user => user.Id)
            .ToDictionary(group => group.Key, group => group.First());

        var invalidApproverIds = approverIds
            .Where(approverId =>
                !usersById.TryGetValue(approverId, out var user) ||
                !HasApproverRole(user.Role))
            .ToList();

        if (invalidApproverIds.Count > 0)
        {
            throw new ValidationException(
                "ApproverIds",
                "Approvers must hold an operator role (Admin, ReleaseManager or Developer).");
        }

        var deploymentRequest = new DeploymentRequest(
            request.ProductId,
            request.ReleaseId,
            request.EnvironmentId,
            serviceIds,
            request.DeploymentType,
            request.Technologies ?? [],
            request.Contributors
                .Select(contributor => new DeploymentContributor
                {
                    UserId = contributor.UserId,
                    Role = string.IsNullOrWhiteSpace(contributor.Role) ? "Developer" : contributor.Role
                })
                .ToList(),
            request.PreflightChecks ?? [],
            notesHtml,
            request.DevOpsOwnerId,
            approverIds,
            request.NotifyUserIds ?? [],
            request.RequestedById,
            request.ScheduledAt);

        deploymentRequestRepository.Add(deploymentRequest);

        // The approval notification is built and sanitized here, in the same transaction as
        // the request, instead of being composed by the web client.
        var email = emailBuilder.BuildApproval(
            deploymentRequest,
            product,
            release,
            environment,
            product.Services,
            users);
        if (email is not null)
            emailQueue.Add(email);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return DeploymentRequestDtoFactory.From(deploymentRequest);
    }

    private static bool HasApproverRole(string? roles)
    {
        if (string.IsNullOrWhiteSpace(roles))
            return false;

        return roles
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(ApproverRoles.Contains);
    }
}
