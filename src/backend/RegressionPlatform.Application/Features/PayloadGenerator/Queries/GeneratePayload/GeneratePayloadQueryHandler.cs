using MediatR;
using Microsoft.Extensions.Caching.Memory;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.PayloadGenerator.Queries.GeneratePayload;

public sealed class GeneratePayloadQueryHandler(IPayloadGeneratorClient client, IMemoryCache cache)
    : IRequestHandler<GeneratePayloadQuery, Result<GeneratedPayloadTicket>>
{
    public async Task<Result<GeneratedPayloadTicket>> Handle(GeneratePayloadQuery request, CancellationToken cancellationToken)
    {
        var generated = await client.GenerateRawPayloadAsync(request.Request, cancellationToken);
        if (!generated.IsSuccess)
        {
            return Result<GeneratedPayloadTicket>.Failure([.. generated.Errors]);
        }

        var stored = PayloadStore.Save(cache, generated.Value!, request.Request);
        return Result<GeneratedPayloadTicket>.Success(
            new GeneratedPayloadTicket(stored.Token, stored.ExpiresAtUtc, stored.TotalLength, stored.Sha256, stored.Request, stored.Warnings)
        );
    }
}
