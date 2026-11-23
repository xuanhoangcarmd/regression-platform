using MediatR;
using RegressionPlatform.Application.Features.RequestPool.Contracts;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.RequestPool.Queries.GetRequestInputs;

/// <summary>
/// Full inputs (headers, query string, body) of the requests in a dataset OR a run, optionally for one
/// API or one request, paged. Exactly one of <paramref name="DatasetId"/> / <paramref name="RunId"/>.
/// For an executed run: the requests it ran with their result, plus the environment headers it sent.
/// </summary>
public sealed record GetRequestInputsQuery(
    string ProjectCode,
    int? DatasetId = null,
    long? RunId = null,
    int? ApiId = null,
    long? RequestId = null,
    string? Search = null,
    bool IncludeInactive = false,
    int PageNumber = 1,
    int PageSize = 20,
    int MaxBodyChars = 5000
) : IRequest<Result<RequestInputsResponse>>;
