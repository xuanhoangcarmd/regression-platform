using MediatR;
using Microsoft.Extensions.Caching.Memory;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.PayloadGenerator.Queries.GetGeneratedPayload;

public sealed class GetGeneratedPayloadQueryHandler(IMemoryCache cache)
    : IRequestHandler<GetGeneratedPayloadQuery, Result<GeneratedPayloadResponse>>
{
    public Task<Result<GeneratedPayloadResponse>> Handle(GetGeneratedPayloadQuery request, CancellationToken cancellationToken)
    {
        var stored = PayloadStore.Find(cache, request.Token);
        return Task.FromResult(
            stored is null
                ? Result<GeneratedPayloadResponse>.NotFound(
                    new Error("Payload.Expired", "This payload link has expired or does not exist. Generate the payload again.")
                )
                : Result<GeneratedPayloadResponse>.Success(stored)
        );
    }
}
