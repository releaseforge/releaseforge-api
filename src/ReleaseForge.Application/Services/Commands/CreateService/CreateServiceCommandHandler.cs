using MediatR;
using ReleaseForge.Application.Common.Exceptions;
using ReleaseForge.Application.Emails;
using ReleaseForge.Application.Ports;
using ReleaseForge.Application.Services.Dto;

namespace ReleaseForge.Application.Services.Commands.CreateService;

internal sealed class CreateServiceCommandHandler(
    IProductRepository productRepository,
    ServerEmailQueue emailQueue,
    IUserDirectory userDirectory,
    TeamAssignmentEmailBuilder emailBuilder,
    IUnitOfWork unitOfWork) : IRequestHandler<CreateServiceCommand, ServiceDto>
{
    public async Task<ServiceDto> Handle(CreateServiceCommand request, CancellationToken cancellationToken)
    {
        var product = await productRepository.GetByIdAsync(request.ProductId, cancellationToken)
            ?? throw new NotFoundException("Product", request.ProductId);

        var service = product.CreateService(
            request.Name,
            request.Kind,
            request.Description,
            request.RepositoryUrl,
            request.DefaultBranch,
            request.Path,
            request.DevOpsOwnerId);

        if (request.Members is { Count: > 0 })
            service.SetMembers(request.Members.Select(member => (member.UserId, member.Role)));

        if (request.SetupDefaults)
            service.CreatePipeline("CI/CD Build & Deploy");

        productRepository.Update(product);

        var users = await userDirectory.GetAllAsync(cancellationToken);
        var email = emailBuilder.BuildForService(product, service, users);
        if (email is not null)
            emailQueue.Add(email);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return ServiceDtoFactory.From(service);
    }
}
