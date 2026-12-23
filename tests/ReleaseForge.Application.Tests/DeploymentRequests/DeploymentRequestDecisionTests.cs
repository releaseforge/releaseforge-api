using ReleaseForge.Domain.Common;
using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Application.Tests.DeploymentRequests;

public class DeploymentRequestDecisionTests
{
    private static readonly Guid RequesterId = Guid.NewGuid();
    private static readonly Guid ApproverId = Guid.NewGuid();
    private static readonly Guid OtherOperatorId = Guid.NewGuid();

    private static DeploymentRequest CreateRequest(params Guid[] approverIds) =>
        new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            [Guid.NewGuid()],
            "Application",
            ["Backend"],
            [],
            [],
            "<p>Deploy it</p>",
            null,
            [.. approverIds],
            [],
            RequesterId,
            null);

    [Fact]
    public void AListedApprover_CanApprove()
    {
        var request = CreateRequest(ApproverId);

        request.Decide(ApproverId, "Approved", "Looks good");

        Assert.Equal("Approved", request.Status);
        Assert.Equal(ApproverId, request.DecidedById);
        Assert.Equal("Looks good", request.DecisionNote);
    }

    [Fact]
    public void AListedApprover_CanReject()
    {
        var request = CreateRequest(ApproverId);

        request.Decide(ApproverId, "Rejected", "Not yet");

        Assert.Equal("Rejected", request.Status);
        Assert.Equal(ApproverId, request.DecidedById);
    }

    [Fact]
    public void AnOperatorWhoIsNotAnApprover_IsForbidden()
    {
        var request = CreateRequest(ApproverId);

        Assert.Throws<ForbiddenException>(() => request.Decide(OtherOperatorId, "Approved", null));

        Assert.Equal("PendingApproval", request.Status);
        Assert.Null(request.DecidedById);
    }

    [Fact]
    public void TheRequester_CannotDecideTheirOwnRequest_EvenWhenListedAsApprover()
    {
        var request = CreateRequest(RequesterId, ApproverId);

        Assert.Throws<ForbiddenException>(() => request.Decide(RequesterId, "Approved", null));
        Assert.Equal("PendingApproval", request.Status);
    }

    [Fact]
    public void AnAdmin_CanDecideEvenWhenNotListedAsApprover_AndIsRecordedAsDecider()
    {
        var request = CreateRequest(ApproverId);

        request.Decide(OtherOperatorId, "Approved", "Admin override", isAdmin: true);

        Assert.Equal("Approved", request.Status);
        Assert.Equal(OtherOperatorId, request.DecidedById);
        Assert.Equal("Admin override", request.DecisionNote);
        Assert.NotNull(request.DecidedAt);
    }

    [Fact]
    public void TheRequester_WhoIsAlsoAnAdmin_CannotDecideTheirOwnRequest()
    {
        var request = CreateRequest(ApproverId);

        Assert.Throws<ForbiddenException>(() =>
            request.Decide(RequesterId, "Approved", null, isAdmin: true));
        Assert.Equal("PendingApproval", request.Status);
        Assert.Null(request.DecidedById);
    }

    [Fact]
    public void ARequestWithoutApprovers_CannotBeDecided()
    {
        var request = CreateRequest();

        Assert.Throws<ForbiddenException>(() => request.Decide(OtherOperatorId, "Approved", null));
        Assert.Equal("PendingApproval", request.Status);
    }

    [Fact]
    public void ASecondDecision_IsRejected()
    {
        var request = CreateRequest(ApproverId);
        request.Decide(ApproverId, "Approved", null);

        Assert.Throws<InvalidOperationException>(() => request.Decide(OtherOperatorId, "Rejected", null));
        Assert.Equal("Approved", request.Status);
    }

    [Fact]
    public void AnUnknownStatus_IsRejected()
    {
        var request = CreateRequest(ApproverId);

        Assert.Throws<ArgumentException>(() => request.Decide(ApproverId, "Maybe", null));
        Assert.Equal("PendingApproval", request.Status);
    }
}
