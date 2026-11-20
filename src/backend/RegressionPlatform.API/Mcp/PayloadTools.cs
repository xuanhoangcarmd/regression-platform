using System.ComponentModel;
using System.Text.Json;
using MediatR;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Server;
using RegressionPlatform.Application.Features.PayloadGenerator.Queries.GeneratePayload;

namespace RegressionPlatform.API.Mcp;

/// <summary>
/// MCP tool to build a raw vehicle payload with the Payload V6 Generator service (the same service the
/// web UI's Payload Generator calls). The payload is NOT returned to the AI: it is kept for a few minutes
/// and the user opens it from a link on the web UI (copy it there, or generate another one).
/// </summary>
[McpServerToolType]
public sealed class PayloadTools
{
    [McpServerTool(Name = "generate_payload", ReadOnly = true)]
    [Description(
        "Generates a raw payload with the Payload V6 Generator from the user's requirements and returns a LINK to it — "
        + "not the payload itself. Give the link to the user: the web page shows the payload with a Copy button and can "
        + "generate another one. The link works for 5 minutes. "
        + "Put ONLY what the user asked for into `request` (PascalCase keys); leave everything else out — the generator fills defaults. "
        + "Common fields: Vin (string), UsbProductId (number), OBD2_MIL (bool), FF_DTC (freeze-frame DTC, e.g. 'P0420'), "
        + "LedStatus ('Green'|'Yellow'|'Red'), SIL ('ON'|'OFF'), ABSLightStatus ('ON'|'OFF'), TPMSLightStatus ('ON'|'OFF'), "
        + "BufECU_DTCs / BufTCU_DTCs ([{Code:'P0300', Type:'Stored'|'Pending'|'Permanent'|'Current'|'History'|...}]), "
        + "OEM_DTCs ([{MakeEnum, System, SubSystem, Code, Group, Types:['Active'|'Pending'|'History'|...]}]), "
        + "ECU_Monitors / TCU_Monitors ([{Name, Key}]), ECU_FreezeFrame / TCU_FreezeFrame ([{Name, Unit, Values:[...]}]), "
        + "OdometerValue (number), OdometerUnit ('km'|'mi'), BatteryVoltage (e.g. '12.6 V'), BatteryConditionStatus, "
        + "VinProfile ({Vin, Manufacturer, Year, Make, Model, Trim, BodyCode, Engine, Transmission, MakeGroup, VehID}), "
        + "RecordTime, OFM ({Items:[...]}), BasePayload (an existing base64 payload to start from). "
        + "Returns link, expiresAtUtc, totalLength, sha256, the request used and the generator's warnings (report any to the user)."
    )]
    public static async Task<object> GeneratePayload(
        ISender sender,
        IOptions<McpOptions> options,
        [Description("GenerateRawPayloadRequest JSON object with only the fields the user asked for, e.g. {\"Vin\":\"1FTFW1ET5DFC10312\",\"FF_DTC\":\"P0420\",\"LedStatus\":\"Red\"}.")]
            JsonElement request,
        CancellationToken cancellationToken = default
    )
    {
        var ticket = McpToolSupport.Unwrap(await sender.Send(new GeneratePayloadQuery(request), cancellationToken));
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
}
