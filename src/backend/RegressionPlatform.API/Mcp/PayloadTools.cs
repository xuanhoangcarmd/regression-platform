using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using MediatR;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Server;
using RegressionPlatform.Application.Features.Compare.Review;
using RegressionPlatform.Application.Features.PayloadGenerator;
using RegressionPlatform.Application.Features.PayloadGenerator.Queries.GeneratePayload;
using RegressionPlatform.Application.Features.PayloadGenerator.Queries.LookupPayloadOptions;

namespace RegressionPlatform.API.Mcp;

/// <summary>
/// MCP tools to build a raw vehicle payload with the Payload V6 Generator service (the same service the
/// web UI's Payload Generator calls). The payload is NOT returned to the AI: it is kept for a few minutes
/// and the user opens it from a link on the web UI (copy it there, or generate another one).
/// </summary>
[McpServerToolType]
public sealed class PayloadTools
{
    /// <summary>Fields left null are omitted, so the generator keeps its own defaults for them.</summary>
    private static readonly JsonSerializerOptions RequestJson = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    [McpServerTool(Name = "generate_payload", ReadOnly = true)]
    [Description(
        "Generates a raw vehicle payload with the Payload V6 Generator from the user's requirements and returns a LINK to it, "
        + "not the payload itself. Give the link to the user: the web page shows the payload with a Copy button and can generate "
        + "another one. The link works for 5 minutes. "
        + "Fill ONLY the request fields the user asked for (each field's description says what it means and which values are valid); "
        + "leave the rest out so the generator keeps its defaults. For ids (VinProfile, OEM_DTCs make/system/sub-system, freeze-frame "
        + "item names) call lookup_payload_options first — never guess an id. Ask the user when a requirement is ambiguous. "
        + "Returns link, expiresAtUtc, totalLength, sha256, the request sent and the generator's warnings (report any warnings to the user)."
    )]
    public static async Task<object> GeneratePayload(
        ISender sender,
        IOptions<McpOptions> options,
        [Description("The payload requirements. Only the fields the user asked for.")] PayloadRequestInput request,
        CancellationToken cancellationToken = default
    )
    {
        var body = ToGeneratorRequest(request);

        var ticket = McpToolSupport.Unwrap(await sender.Send(new GeneratePayloadQuery(body), cancellationToken));
        var link = $"{options.Value.WebBaseUrl.TrimEnd('/')}/payloads/{ticket.Token}";
        return new
        {
            link,
            ticket.ExpiresAtUtc,
            ticket.TotalLength,
            ticket.Sha256,
            ticket.Request,
            ticket.Warnings,
        };
    }

    [McpServerTool(Name = "lookup_payload_options", ReadOnly = true)]
    [Description(
        "Looks up the ids / names that generate_payload fields expect, from the Payload Generator's reference lists. Kinds: "
        + "'manufacturer', 'year', 'make', 'model', 'trim', 'engine', 'transmission' (VinProfile ids; a manufacturer also returns oemMakeId), "
        + "'oemMake' (OEM_DTCs.MakeEnum), 'oemSystem' / 'oemSubsystem' (OEM_DTCs.System / SubSystem — pass makeId = the OEM make id), "
        + "'freezeFrameItem' (ECU_FreezeFrame / TCU_FreezeFrame Name, Unit, Pid). "
        + "search: words matched in name/description (case-insensitive), or a number for an exact id. "
        + "Paged: when page.hasNextPage is true, call again with pageNumber = page.nextPageNumber (better: narrow the search)."
    )]
    public static async Task<ReviewPage<PayloadOption>> LookupPayloadOptions(
        ISender sender,
        [Description("List to search: manufacturer, year, make, model, trim, engine, transmission, oemMake, oemSystem, oemSubsystem, freezeFrameItem.")]
            string kind,
        [Description("Text to find (e.g. 'ford', 'f-150', '2015', 'rpm'), or an id. Optional.")] string? search = null,
        [Description("oemSystem / oemSubsystem only: the OEM make id to list systems of. Optional.")] int? makeId = null,
        [Description("Page, 1-based (default 1).")] int pageNumber = 1,
        [Description("Items per page (default 20, max 100).")] int pageSize = 20,
        CancellationToken cancellationToken = default
    ) =>
        McpToolSupport.Unwrap(
            await sender.Send(new LookupPayloadOptionsQuery(kind, search, makeId, pageNumber, pageSize), cancellationToken)
        );

    /// <summary>
    /// The generator request JSON: null fields omitted; like the web UI, the VIN is mirrored into
    /// VinProfile.Vin when a profile is given without one.
    /// </summary>
    private static JsonElement ToGeneratorRequest(PayloadRequestInput request)
    {
        var node = JsonSerializer.SerializeToNode(request, RequestJson)!.AsObject();
        if (request.Vin is not null && node["VinProfile"] is JsonObject profile && profile["Vin"] is null)
        {
            profile["Vin"] = request.Vin;
        }
        return JsonSerializer.SerializeToElement(node);
    }
}
