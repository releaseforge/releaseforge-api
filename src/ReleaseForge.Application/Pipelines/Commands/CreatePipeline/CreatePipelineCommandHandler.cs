using MediatR;
using ReleaseForge.Application.Common.Exceptions;
using ReleaseForge.Application.Pipelines.Dto;
using ReleaseForge.Application.Ports;

namespace ReleaseForge.Application.Pipelines.Commands.CreatePipeline;

internal sealed class CreatePipelineCommandHandler(
    IServiceRepository serviceRepository,
    IUnitOfWork unitOfWork) : IRequestHandler<CreatePipelineCommand, PipelineDto>
{
    public async Task<PipelineDto> Handle(CreatePipelineCommand request, CancellationToken cancellationToken)
    {
        var service = await serviceRepository.GetByIdAsync(request.ServiceId, cancellationToken)
            ?? throw new NotFoundException("Service", request.ServiceId);

        var pipeline = service.CreatePipeline(request.Name);

        serviceRepository.Update(service);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new PipelineDto(pipeline.Id, pipeline.ServiceId, pipeline.Name, pipeline.CreatedAt);
    }
}
