using MediatR;
using Microsoft.Extensions.Caching.Memory;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.PayloadGenerator.Queries.GetPayloadPage;

public sealed class GetPayloadPageQueryHandler(IMemoryCache cache) : IRequestHandler<GetPayloadPageQuery, Result<PayloadPageResponse>>
{
    public Task<Result<PayloadPageResponse>> Handle(GetPayloadPageQuery request, CancellationToken cancellationToken)
    {
        var stored = PayloadPaging.Find(cache, request.PayloadId);
        if (stored is null)
        {
            return Task.FromResult(
                Result<PayloadPageResponse>.NotFound(
                    new Error("Payload.NotFound", $"Payload '{request.PayloadId}' was not found or has expired. Generate it again.")
                )
            );
        }

        var totalPages = stored.Payload.Length == 0 ? 0 : (int)Math.Ceiling(stored.Payload.Length / (double)request.PageSize);
        if (request.PageNumber > Math.Max(totalPages, 1))
        {
            return Task.FromResult(
                Result<PayloadPageResponse>.ValidationFailure(
                    [new Error("PageNumber", $"Page {request.PageNumber} is past the last page ({totalPages}) for pageSize {request.PageSize}.")]
                )
            );
        }

        return Task.FromResult(Result<PayloadPageResponse>.Success(PayloadPaging.Page(stored, request.PageNumber, request.PageSize)));
    }
}
