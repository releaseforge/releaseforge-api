using MediatR;
using ReleaseForge.Application.Common.Exceptions;
using ReleaseForge.Application.Emails;
using ReleaseForge.Application.Ports;
using ReleaseForge.Application.Products.Dto;

namespace ReleaseForge.Application.Products.Commands.UpdateProduct;

internal sealed class UpdateProductCommandHandler(
    IProductRepository productRepository,
    ServerEmailQueue emailQueue,
    IUserDirectory userDirectory,
    TeamAssignmentEmailBuilder emailBuilder,
    IUnitOfWork unitOfWork) : IRequestHandler<UpdateProductCommand, ProductDto>
{
    public async Task<ProductDto> Handle(UpdateProductCommand request, CancellationToken cancellationToken)
    {
        var product = await productRepository.GetByIdAsync(request.Id, cancellationToken)
            ?? throw new NotFoundException("Product", request.Id);

        var previousOwnerId = product.DevOpsOwnerId;
        var previousMembers = product.Members.Select(member => (member.UserId, member.Role)).ToList();

        product.SetName(request.Name);
        product.SetDescription(request.Description);
        product.SetDevOpsOwner(request.DevOpsOwnerId);

        if (request.Members is not null)
            product.SetMembers(request.Members.Select(member => (member.UserId, member.Role)));

        var assignmentsChanged =
            previousOwnerId != product.DevOpsOwnerId ||
            !previousMembers.SequenceEqual(product.Members.Select(member => (member.UserId, member.Role)));

        if (assignmentsChanged)
        {
            var users = await userDirectory.GetAllAsync(cancellationToken);
            var email = emailBuilder.BuildForProduct(product, users);
            if (email is not null)
                emailQueue.Add(email);
        }

        productRepository.Update(product);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return ProductDtoFactory.From(product);
    }
}
