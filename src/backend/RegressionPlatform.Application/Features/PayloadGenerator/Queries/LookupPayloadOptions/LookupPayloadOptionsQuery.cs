using MediatR;
using RegressionPlatform.Application.Features.Compare.Review;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.PayloadGenerator.Queries.LookupPayloadOptions;

/// <summary>
/// Searches one of the Payload Generator's reference lists (the ids payload request fields expect), paged.
/// Kinds: manufacturer, year, make, model, trim, engine, transmission (VinProfile), oemMake, oemSystem,
/// oemSubsystem (OEM_DTCs; filter by MakeId), freezeFrameItem (ECU_FreezeFrame / TCU_FreezeFrame names).
/// </summary>
public sealed record LookupPayloadOptionsQuery(
    string Kind,
    string? Search = null,
    int? MakeId = null,
    int PageNumber = 1,
    int PageSize = 20
) : IRequest<Result<ReviewPage<PayloadOption>>>;
