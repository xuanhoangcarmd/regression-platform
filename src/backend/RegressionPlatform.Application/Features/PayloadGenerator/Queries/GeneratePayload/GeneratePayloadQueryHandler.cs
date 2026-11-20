using MediatR;
using Microsoft.Extensions.Caching.Memory;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.PayloadGenerator.Queries.GeneratePayload;

public sealed class GeneratePayloadQueryHandler(IPayloadGeneratorClient client, IMemoryCache cache)
    : IRequestHandler<GeneratePayloadQuery, Result<PayloadPageResponse>>
{
    public async Task<Result<PayloadPageResponse>> Handle(GeneratePayloadQuery request, CancellationToken cancellationToken)
    {
        var generated = await client.GenerateRawPayloadAsync(request.Request, cancellationToken);
        if (!generated.IsSuccess)
        {
            return Result<PayloadPageResponse>.Failure([.. generated.Errors]);
        }

        var stored = PayloadPaging.Store(cache, generated.Value!, request.Request);
        return Result<PayloadPageResponse>.Success(PayloadPaging.Page(stored, 1, request.PageSize));
    }
}
