using System.ComponentModel;
using System.Text.Json;
using MediatR;
using ModelContextProtocol.Server;
using RegressionPlatform.Application.Features.PayloadGenerator;
using RegressionPlatform.Application.Features.PayloadGenerator.Queries.GeneratePayload;
using RegressionPlatform.Application.Features.PayloadGenerator.Queries.GetPayloadPage;

namespace RegressionPlatform.API.Mcp;

/// <summary>
/// MCP tools to build a raw vehicle payload with the Payload V6 Generator service (the same service the
/// web UI's Payload Generator calls). Payloads are long, so they are returned in pages of characters.
/// </summary>
[McpServerToolType]
public sealed class PayloadTools
{
    [McpServerTool(Name = "generate_payload", ReadOnly = true)]
    [Description(
        "Generates a raw payload (base64 text) with the Payload V6 Generator from the user's requirements and returns PAGE 1. "
        + "Put ONLY what the user asked for into `request` (PascalCase keys); leave everything else out — the generator fills defaults. "
        + "Common fields: Vin (string), UsbProductId (number), OBD2_MIL (bool), FF_DTC (freeze-frame DTC, e.g. 'P0420'), "
        + "LedStatus ('Green'|'Yellow'|'Red'), SIL ('ON'|'OFF'), ABSLightStatus ('ON'|'OFF'), TPMSLightStatus ('ON'|'OFF'), "
        + "BufECU_DTCs / BufTCU_DTCs ([{Code:'P0300', Type:'Stored'|'Pending'|'Permanent'|'Current'|'History'|...}]), "
        + "OEM_DTCs ([{MakeEnum, System, SubSystem, Code, Group, Types:['Active'|'Pending'|'History'|...]}]), "
        + "ECU_Monitors / TCU_Monitors ([{Name, Key}]), ECU_FreezeFrame / TCU_FreezeFrame ([{Name, Unit, Values:[...]}]), "
        + "OdometerValue (number), OdometerUnit ('km'|'mi'), BatteryVoltage (e.g. '12.6 V'), BatteryConditionStatus, "
        + "VinProfile ({Vin, Manufacturer, Year, Make, Model, Trim, BodyCode, Engine, Transmission, MakeGroup, VehID}), "
        + "RecordTime, OFM ({Items:[...]}), BasePayload (an existing base64 payload to start from). "
        + "Returns payloadId, totalLength, sha256 and the first chunk. Paged: when page.hasNextPage is true, call get_payload_page "
        + "with payloadId and pageNumber = page.nextPageNumber, and join the chunks in order to rebuild the payload. "
        + "Nothing is saved; the payload is kept in memory for 30 minutes."
    )]
    public static async Task<PayloadPageResponse> GeneratePayload(
        ISender sender,
        [Description("GenerateRawPayloadRequest JSON object with only the fields the user asked for, e.g. {\"Vin\":\"1FTFW1ET5DFC10312\",\"FF_DTC\":\"P0420\",\"LedStatus\":\"Red\"}.")]
            JsonElement request,
        [Description("Characters per page (default 20000, 1000–50000).")] int pageSize = PayloadPaging.DefaultPageSize,
        CancellationToken cancellationToken = default
    ) => McpToolSupport.Unwrap(await sender.Send(new GeneratePayloadQuery(request, pageSize), cancellationToken));

    [McpServerTool(Name = "get_payload_page", ReadOnly = true)]
    [Description(
        "Gets another page (chunk) of a payload made by generate_payload, by its payloadId. Use the same pageSize as before so pages line up. "
        + "When page.hasNextPage is false this is the last chunk. Fails if the payload expired (30 minutes) — generate it again."
    )]
    public static async Task<PayloadPageResponse> GetPayloadPage(
        ISender sender,
        [Description("payloadId returned by generate_payload.")] string payloadId,
        [Description("Page, 1-based (page.nextPageNumber of the previous call).")] int pageNumber,
        [Description("Characters per page (default 20000, 1000–50000); keep it the same across pages.")] int pageSize = PayloadPaging.DefaultPageSize,
        CancellationToken cancellationToken = default
    ) => McpToolSupport.Unwrap(await sender.Send(new GetPayloadPageQuery(payloadId, pageNumber, pageSize), cancellationToken));
}
