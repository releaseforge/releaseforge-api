using MediatR;
using ReleaseForge.Application.Common.Exceptions;
using ReleaseForge.Application.Emails;
using ReleaseForge.Application.Ports;
using ReleaseForge.Application.Services.Dto;

namespace ReleaseForge.Application.Services.Commands.UpdateService;

internal sealed class UpdateServiceCommandHandler(
    IServiceRepository serviceRepository,
    IProductRepository productRepository,
    ServerEmailQueue emailQueue,
    IUserDirectory userDirectory,
    TeamAssignmentEmailBuilder emailBuilder,
    IUnitOfWork unitOfWork) : IRequestHandler<UpdateServiceCommand, ServiceDto>
{
    public async Task<ServiceDto> Handle(UpdateServiceCommand request, CancellationToken cancellationToken)
    {
        var service = await serviceRepository.GetByIdAsync(request.Id, cancellationToken)
            ?? throw new NotFoundException("Service", request.Id);

        if (service.ProductId != request.ProductId)
            throw new NotFoundException("Service", request.Id);

        var previousOwnerId = service.DevOpsOwnerId;
        var previousMembers = service.Members.Select(member => (member.UserId, member.Role)).ToList();

        service.SetName(request.Name);
        service.SetKind(request.Kind);
        service.SetDescription(request.Description);
        service.SetRepository(request.RepositoryUrl, request.DefaultBranch, request.Path);
        service.SetDevOpsOwner(request.DevOpsOwnerId);

        if (request.Members is not null)
            service.SetMembers(request.Members.Select(member => (member.UserId, member.Role)));

        var assignmentsChanged =
            previousOwnerId != service.DevOpsOwnerId ||
            !previousMembers.SequenceEqual(service.Members.Select(member => (member.UserId, member.Role)));

        if (assignmentsChanged)
        {
            var product = await productRepository.GetByIdAsync(request.ProductId, cancellationToken);
            if (product is not null)
            {
                var users = await userDirectory.GetAllAsync(cancellationToken);
                var email = emailBuilder.BuildForService(product, service, users);
                if (email is not null)
                    emailQueue.Add(email);
            }
        }

        serviceRepository.Update(service);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return ServiceDtoFactory.From(service);
    }
}
