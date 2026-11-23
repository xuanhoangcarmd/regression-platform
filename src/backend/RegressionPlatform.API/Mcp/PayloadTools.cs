using System.ComponentModel;
using System.Text.Json;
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
    [McpServerTool(Name = "get_payload_defaults", ReadOnly = true)]
    [Description(
        "Returns the web Payload Generator form: its sections, field labels, the request field each maps to, the modal DEFAULT value "
        + "and allowed values. Call it to know what a payload contains when the user does not change a field, and to suggest "
        + "defaults to the user (e.g. 'LED Status defaults to Red, keep it?'). Defaults apply to every field generate_payload is not given."
    )]
    public static IReadOnlyList<PayloadFormSection> GetPayloadDefaults() => PayloadModalForm.Sections;

    [McpServerTool(Name = "generate_payload", ReadOnly = true)]
    [Description(
        "Generates a raw vehicle payload exactly like the web Payload Generator modal and returns a LINK to it, not the payload itself. "
        + "Give the link to the user: the page shows the payload with a Copy button and can generate another one. The link works for 5 minutes. "
        + "The input mirrors the modal (each field says [Section › Label], meaning, valid values and the modal default). "
        + "Set ONLY what the user asked for — every field left out keeps the MODAL DEFAULT (get_payload_defaults lists them; the default "
        + "vehicle is a 2013 Nissan, default OBDII DTC P0420, LED Red). Never invent values the user did not ask for (e.g. a year or model). "
        + "Mapping: 'OBDII / MIL codes' → BufECU_DTCs (not FF_DTC); 'freeze-frame DTC' → FF_DTC; manufacturer-specific codes → OEM_DTCs "
        + "with OemMakeEnum. A requirement given as a pattern (e.g. 'codes starting with P1') is not a code: ask the user for the exact code(s) "
        + "or propose concrete ones and say so. Ids (Vehicle Profile, OEM make/system/sub-system, freeze-frame item names) come from "
        + "lookup_payload_options — never guess an id. The modal's sync rules are applied: OBD2_MIL ↔ the MIL entry of ECU/TCU Monitors, "
        + "FF_DTC ↔ the ECU Freeze Frame DTC entry, VIN → Vehicle Profile. "
        + "PrimaryDtc (the MIL-causing DTC the decoder reports) is only set when FF_DTC is also one of the OBDII DTCs (BufECU_DTCs): "
        + "give only one of them and the tool fills the other to match; give both and keep them consistent. "
        + "Returns link, expiresAtUtc, totalLength, sha256, the full request sent, defaultsUsed (fields left at the modal default — tell the "
        + "user which defaults were used), notes (consistency warnings) and the generator's warnings."
    )]
    public static async Task<object> GeneratePayload(
        ISender sender,
        IOptions<McpOptions> options,
        [Description("The Payload Generator form. Only the fields the user asked for; the rest keep the modal defaults.")] PayloadRequestInput request,
        CancellationToken cancellationToken = default
    )
    {
        var (body, defaultsUsed, notes) = PayloadModalForm.Build(request);

        var ticket = McpToolSupport.Unwrap(
            await sender.Send(new GeneratePayloadQuery(JsonSerializer.SerializeToElement(body)), cancellationToken)
        );
        var link = $"{options.Value.WebBaseUrl.TrimEnd('/')}/payloads/{ticket.Token}";
        return new
        {
            link,
            ticket.ExpiresAtUtc,
            ticket.TotalLength,
            ticket.Sha256,
            defaultsUsed,
            notes,
            ticket.Warnings,
            ticket.Request,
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
}
