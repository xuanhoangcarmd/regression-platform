using MediatR;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.PayloadGenerator.Queries.GetPayloadPage;

/// <summary>Another page of a payload generated earlier (by its payloadId), while it is still kept in memory.</summary>
public sealed record GetPayloadPageQuery(string PayloadId, int PageNumber, int PageSize = PayloadPaging.DefaultPageSize)
    : IRequest<Result<PayloadPageResponse>>;
