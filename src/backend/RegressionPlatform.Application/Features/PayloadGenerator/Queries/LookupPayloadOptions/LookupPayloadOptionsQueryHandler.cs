using MediatR;
using Microsoft.Extensions.Caching.Memory;
using RegressionPlatform.Application.Features.Compare.Review;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.PayloadGenerator.Queries.LookupPayloadOptions;

public sealed class LookupPayloadOptionsQueryHandler(IPayloadGeneratorClient client, IMemoryCache cache)
    : IRequestHandler<LookupPayloadOptionsQuery, Result<ReviewPage<PayloadOption>>>
{
    /// <summary>Reference lists are stable data of the generator: cache them (caching.md: always expire).</summary>
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromMinutes(60);

    public async Task<Result<ReviewPage<PayloadOption>>> Handle(LookupPayloadOptionsQuery request, CancellationToken cancellationToken)
    {
        var kind = PayloadReferenceLists.Kinds.First(k => string.Equals(k, request.Kind.Trim(), StringComparison.OrdinalIgnoreCase));
        var path = PayloadReferenceLists.PathOf(kind);

        var cacheKey = $"payload-gen-ref:{path}";
        if (!cache.TryGetValue(cacheKey, out System.Text.Json.JsonElement reference))
        {
            var fetched = await client.GetReferenceAsync(path, cancellationToken);
            if (!fetched.IsSuccess)
            {
                return Result<ReviewPage<PayloadOption>>.Failure([.. fetched.Errors]);
            }
            reference = fetched.Value;
            cache.Set(cacheKey, reference, CacheLifetime);
        }

        var options = PayloadReferenceLists.Read(reference, kind)
            .Where(option => request.MakeId is null || option.MakeId == request.MakeId)
            .Where(option => PayloadReferenceLists.Matches(option, request.Search))
            .ToList();

        return Result<ReviewPage<PayloadOption>>.Success(ReviewValues.Page(options, request.PageNumber, request.PageSize));
    }
}
