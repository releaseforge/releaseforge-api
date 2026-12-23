using MediatR;
using ReleaseForge.Application.Common.Exceptions;
using ReleaseForge.Application.DeploymentRequests.Dto;
using ReleaseForge.Application.DeploymentRequests.Emails;
using ReleaseForge.Application.Emails;
using ReleaseForge.Application.Ports;
using ReleaseForge.Domain.Common;
using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Application.DeploymentRequests.Commands.DecideDeploymentRequest;

internal sealed class DecideDeploymentRequestCommandHandler(
    IDeploymentRequestRepository deploymentRequestRepository,
    IReleaseRepository releaseRepository,
    IDeploymentRepository deploymentRepository,
    IProductRepository productRepository,
    IEnvironmentRepository environmentRepository,
    ServerEmailQueue emailQueue,
    IUserDirectory userDirectory,
    DeploymentRequestEmailBuilder emailBuilder,
    IUnitOfWork unitOfWork) : IRequestHandler<DecideDeploymentRequestCommand, DeploymentRequestDto>
{
    private static readonly string[] OperatorRoles = ["Admin", "ReleaseManager", "Developer"];

    public async Task<DeploymentRequestDto> Handle(
        DecideDeploymentRequestCommand request,
        CancellationToken cancellationToken)
    {
        var deploymentRequest = await deploymentRequestRepository.GetByIdAsync(request.Id, cancellationToken)
            ?? throw new NotFoundException("DeploymentRequest", request.Id);

        // Resolve the deciding user from the live directory (active accounts only) instead of
        // trusting stale JWT role claims: an approver must still hold an operator role.
        var users = await userDirectory.GetAllAsync(cancellationToken);
        var decidingUser = users.FirstOrDefault(user => user.Id == request.DecidedById)
            ?? throw new ForbiddenException(
                "Only an active user with an operator role can decide a deployment request.");

        if (!HasAnyRole(decidingUser.Role, OperatorRoles))
            throw new ForbiddenException(
                "Approvers must hold an operator role (Admin, ReleaseManager or Developer).");

        // Admin override is deliberate: an active Admin may decide even when not listed as an
        // approver, but the requester still cannot approve their own request (enforced below).
        var isAdmin = HasAnyRole(decidingUser.Role, ["Admin"]);

        deploymentRequest.Decide(request.DecidedById, request.Status, request.Note, isAdmin);

        if (deploymentRequest.Status == "Approved")
        {
            var release = await releaseRepository.GetByIdAsync(
                deploymentRequest.ProductId,
                deploymentRequest.ReleaseId,
                cancellationToken)
                ?? throw new NotFoundException("Release", deploymentRequest.ReleaseId);

            foreach (var serviceId in deploymentRequest.ServiceIds)
            {
                var version = release.VersionFor(serviceId);
                if (version is null)
                    continue;

                deploymentRepository.Add(new Deployment(
                    serviceId,
                    release.Id,
                    deploymentRequest.EnvironmentId,
                    version,
                    deploymentRequest.Id));
            }
        }

        var decisionEmail = await BuildDecisionEmailAsync(deploymentRequest, users, cancellationToken);
        if (decisionEmail is not null)
            emailQueue.Add(decisionEmail);

        deploymentRequestRepository.Update(deploymentRequest);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return DeploymentRequestDtoFactory.From(deploymentRequest);
    }

    /// <summary>
    /// Builds the decision notification on the server. The note is escaped and the request
    /// notes are re-sanitized by the builder; a client never supplies this body.
    /// </summary>
    private async Task<EmailMessage?> BuildDecisionEmailAsync(
        DeploymentRequest deploymentRequest,
        IReadOnlyList<DirectoryUser> users,
        CancellationToken cancellationToken)
    {
        var product = await productRepository.GetByIdAsync(deploymentRequest.ProductId, cancellationToken);
        if (product is null)
            return null;

        var release = await releaseRepository.GetByIdAsync(
            deploymentRequest.ProductId,
            deploymentRequest.ReleaseId,
            cancellationToken);
        if (release is null)
            return null;

        var environment = await environmentRepository.GetByIdAsync(
            deploymentRequest.ProductId,
            deploymentRequest.EnvironmentId,
            cancellationToken);
        if (environment is null)
            return null;

        return emailBuilder.BuildDecision(
            deploymentRequest,
            product,
            release,
            environment,
            product.Services,
            users);
    }

    private static bool HasAnyRole(string? roles, IEnumerable<string> allowed)
    {
        if (string.IsNullOrWhiteSpace(roles))
            return false;

        var actual = roles
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return actual.Any(role => allowed.Contains(role, StringComparer.OrdinalIgnoreCase));
    }
}
