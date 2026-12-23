using MediatR;
using ReleaseForge.Application.Emails;
using ReleaseForge.Application.Ports;
using ReleaseForge.Application.Products.Dto;
using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Application.Products.Commands.CreateProduct;

internal sealed class CreateProductCommandHandler(
    IProductRepository productRepository,
    ServerEmailQueue emailQueue,
    IUserDirectory userDirectory,
    TeamAssignmentEmailBuilder emailBuilder,
    IUnitOfWork unitOfWork) : IRequestHandler<CreateProductCommand, ProductDto>
{
    private static readonly string[] DefaultEnvironments = ["Development", "Staging", "Production"];

    public async Task<ProductDto> Handle(CreateProductCommand request, CancellationToken cancellationToken)
    {
        var product = new Product(request.Name, request.Description, request.DevOpsOwnerId);

        if (request.Members is { Count: > 0 })
            product.SetMembers(request.Members.Select(member => (member.UserId, member.Role)));

        if (request.SetupDefaults)
        {
            foreach (var environment in DefaultEnvironments)
                product.CreateEnvironment(environment);
        }

        productRepository.Add(product);

        var users = await userDirectory.GetAllAsync(cancellationToken);
        var email = emailBuilder.BuildForProduct(product, users);
        if (email is not null)
            emailQueue.Add(email);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return ProductDtoFactory.From(product);
    }
}
