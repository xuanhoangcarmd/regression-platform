using MediatR;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.PayloadGenerator.Queries.GetGeneratedPayload;

/// <summary>A payload generated earlier, by its token, while it is still kept (a few minutes).</summary>
public sealed record GetGeneratedPayloadQuery(string Token) : IRequest<Result<GeneratedPayloadResponse>>;
