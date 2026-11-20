using System.ComponentModel;
using System.Text.Json.Serialization;

namespace RegressionPlatform.API.Mcp;

// Typed input of the generate_payload tool. The [Description] of every field is published in the MCP tool
// schema so the AI knows what each field means and which values are valid. JSON names match the Payload V6
// Generator's GenerateRawPayloadRequest exactly (it is forwarded as is). Rule for every field: leave it out
// (null) unless the user asked for it — the generator then keeps its own default/template value.
// Values and formats mirror the web UI's Payload Generator (payload-generator-modal).

/// <summary>Raw payload request for the Payload V6 Generator.</summary>
[Description("What the generated payload must contain. Fill ONLY the fields the user asked for; leave the rest out so the generator uses its defaults.")]
public sealed class PayloadRequestInput
{
    // ----- Vehicle -----

    [JsonPropertyName("Vin")]
    [Description("Vehicle VIN, 17 characters, e.g. '1FTFW1ET5DFC10312'. Also copied into VinProfile.Vin when VinProfile is set.")]
    public string? Vin { get; init; }

    [JsonPropertyName("VinProfile")]
    [Description("Decoded vehicle identity (year/make/model/engine…) as generator ids. Set only when the user specifies the vehicle beyond the VIN; look every id up with lookup_payload_options.")]
    public PayloadVinProfileInput? VinProfile { get; init; }

    [JsonPropertyName("UsbProductId")]
    [Description("USB product id of the scan tool that 'captured' the payload, 0–65535. Web UI default 1688 (0x698). Leave out unless the user names a tool/product id.")]
    public int? UsbProductId { get; init; }

    // ----- Lamps / status -----

    [JsonPropertyName("OBD2_MIL")]
    [Description("OBD-II Malfunction Indicator Lamp (check-engine light): true = ON, false = OFF.")]
    public bool? Obd2Mil { get; init; }

    [JsonPropertyName("LedStatus")]
    [Description("Tool LED result: 'Red' (problems found), 'Yellow' (warning / pending) or 'Green' (no problems). Exact casing.")]
    public string? LedStatus { get; init; }

    [JsonPropertyName("SIL")]
    [Description("Service Indicator Lamp: 'ON' or 'OFF'.")]
    public string? Sil { get; init; }

    [JsonPropertyName("ABSLightStatus")]
    [Description("ABS warning light: 'ON', 'OFF', 'Not Supported', or '' (empty = no ABS light data).")]
    public string? AbsLightStatus { get; init; }

    [JsonPropertyName("TPMSLightStatus")]
    [Description("TPMS (tire pressure) warning light: 'ON', 'OFF', 'Not Supported', or '' (empty = no TPMS light data).")]
    public string? TpmsLightStatus { get; init; }

    // ----- DTCs -----

    [JsonPropertyName("FF_DTC")]
    [Description("DTC that triggered the freeze frame. SAE format: first letter P/C/B/U, then 0–3, then 3 hex digits (e.g. 'P0420', 'U0100'); 3-byte SAE codes add 2 more hex digits (e.g. 'U021200').")]
    public string? FfDtc { get; init; }

    [JsonPropertyName("BufECU_DTCs")]
    [Description("Generic OBD-II DTCs read from the engine computer (ECU/PCM). Sending a list replaces the template's ECU DTCs; [] = none.")]
    public IReadOnlyList<PayloadDtcInput>? EcuDtcs { get; init; }

    [JsonPropertyName("BufTCU_DTCs")]
    [Description("Generic OBD-II DTCs read from the transmission computer (TCU/TCM). Sending a list replaces the template's TCU DTCs; [] = none.")]
    public IReadOnlyList<PayloadDtcInput>? TcuDtcs { get; init; }

    [JsonPropertyName("OEM_DTCs")]
    [Description("Manufacturer-specific (enhanced) DTCs from OEM modules such as ABS, SRS, body. Sending a list replaces the template's OEM DTCs; [] = none.")]
    public IReadOnlyList<PayloadOemDtcInput>? OemDtcs { get; init; }

    // ----- Monitors / freeze frame -----

    [JsonPropertyName("ECU_Monitors")]
    [Description("Engine computer readiness monitors. Sending a list replaces the template's ECU monitors; [] = none.")]
    public IReadOnlyList<PayloadMonitorInput>? EcuMonitors { get; init; }

    [JsonPropertyName("TCU_Monitors")]
    [Description("Transmission computer readiness monitors. Same format as ECU_Monitors.")]
    public IReadOnlyList<PayloadMonitorInput>? TcuMonitors { get; init; }

    [JsonPropertyName("ECU_FreezeFrame")]
    [Description("Engine freeze-frame data (sensor values captured when the FF_DTC was set). Sending a list replaces the template's; [] = none.")]
    public IReadOnlyList<PayloadFreezeFrameInput>? EcuFreezeFrame { get; init; }

    [JsonPropertyName("TCU_FreezeFrame")]
    [Description("Transmission freeze-frame data. Same format as ECU_FreezeFrame.")]
    public IReadOnlyList<PayloadFreezeFrameInput>? TcuFreezeFrame { get; init; }

    // ----- Other segments -----

    [JsonPropertyName("OdometerValue")]
    [Description("Odometer reading as a number, e.g. 42892 (web UI default). Unit in OdometerUnit.")]
    public double? OdometerValue { get; init; }

    [JsonPropertyName("OdometerUnit")]
    [Description("Odometer unit: 'miles' or 'km'.")]
    public string? OdometerUnit { get; init; }

    [JsonPropertyName("BatteryVoltage")]
    [Description("Battery voltage as text with the unit, e.g. '12.6 V' (web UI default '11.65 V').")]
    public string? BatteryVoltage { get; init; }

    [JsonPropertyName("BatteryConditionStatus")]
    [Description("Battery condition, exactly one of: 'Battery status unknown', 'Battery Good', 'Battery Warning', 'Battery Bad', 'Battery Not Detect', 'Battery Low'.")]
    public string? BatteryConditionStatus { get; init; }

    [JsonPropertyName("RecordTime")]
    [Description("Per-section record time values the generator writes into the payload. Rarely needed: leave out unless the user gives them.")]
    public PayloadRecordTimeInput? RecordTime { get; init; }

    [JsonPropertyName("OFM")]
    [Description("OEM feature/maintenance items (manufacturer-specific readings). Rarely needed: leave out unless the user gives them.")]
    public PayloadOfmInput? Ofm { get; init; }

    [JsonPropertyName("BasePayload")]
    [Description("An existing payload (base64) to start from instead of the generator template; the other fields then modify it. Only when the user provides one.")]
    public string? BasePayload { get; init; }
}

[Description("A generic OBD-II DTC.")]
public sealed class PayloadDtcInput
{
    [JsonPropertyName("Code")]
    [Description("SAE DTC: P/C/B/U + 0–3 + 3 hex digits, e.g. 'P0300' (3-byte SAE: 2 more hex digits, e.g. 'U021200').")]
    public required string Code { get; init; }

    [JsonPropertyName("Type")]
    [Description("DTC status, one of: 'Stored', 'Pending', 'Permanent', 'Current', 'History', 'Past', 'Active', 'MIL', 'FSC', 'Memory'. Default choice 'Stored'.")]
    public required string Type { get; init; }
}

[Description("A manufacturer-specific (OEM) DTC.")]
public sealed class PayloadOemDtcInput
{
    [JsonPropertyName("MakeEnum")]
    [Description("OEM make id (lookup_payload_options kind 'oemMake'; or the oemMakeId of the vehicle's manufacturer from kind 'manufacturer').")]
    public required int MakeEnum { get; init; }

    [JsonPropertyName("System")]
    [Description("OEM system id for this make (lookup_payload_options kind 'oemSystem' with makeId = MakeEnum).")]
    public required int System { get; init; }

    [JsonPropertyName("SubSystem")]
    [Description("OEM sub-system id for this make (lookup_payload_options kind 'oemSubsystem' with makeId = MakeEnum); 65535 = not set.")]
    public int SubSystem { get; init; } = 65535;

    [JsonPropertyName("Code")]
    [Description("DTC code: SAE form like 'C0035' or the manufacturer's own code text; special values 'No code' and 'Available'.")]
    public required string Code { get; init; }

    [JsonPropertyName("Group")]
    [Description("Innova module group byte: 0 All, 1 OBDII, 2 ABS, 4 SRS, 8 TCM, 16 PCM, 32 OBDI, 64 TPMS, 128 ADAS, 255 All. Web UI default 2 (ABS).")]
    public int Group { get; init; } = 2;

    [JsonPropertyName("Types")]
    [Description(
        "Status names (one or more); they decide the repair status. Recommend Repair: 'Confirmed', 'Current', 'Active', 'Permanent', 'MIL', 'Test Failed', 'Present', 'Static', '1 Trip'. "
        + "Warning: 'Pending', 'Intermittent', 'Unconfirmed', 'Temporary', 'Not Confirmed', 'FSC'. History: 'History', 'Stored', 'Past', 'Not Active', 'Not Present', 'Historic'."
    )]
    public required IReadOnlyList<string> Types { get; init; }
}

[Description("A readiness monitor and its state.")]
public sealed class PayloadMonitorInput
{
    [JsonPropertyName("Name")]
    [Description(
        "One of: 'Malfunction Indicator Lamp (MIL)', 'Comprehensive Component Monitoring', 'Fuel System Monitoring', 'Misfire Monitoring', "
        + "'Catalyst Monitoring', 'Heated Catalyst Monitoring', 'Evaporative System Monitoring', 'Secondary Air System Monitoring', "
        + "'Oxygen Sensor Monitoring', 'Oxygen Sensor Heater Monitoring', 'EGR and/or VVT System Monitoring'."
    )]
    public required string Name { get; init; }

    [JsonPropertyName("Key")]
    [Description("State: 0 = OFF (for the MIL entry), 1 = ON (for the MIL entry), 2 = Not Supported, 3 = Not Complete, 4 = Complete / Ready.")]
    public required int Key { get; init; }
}

[Description("A freeze-frame item and its value(s).")]
public sealed class PayloadFreezeFrameInput
{
    [JsonPropertyName("Name")]
    [Description("Freeze-frame item name exactly as listed by lookup_payload_options kind 'freezeFrameItem', e.g. 'Fuel Sys 1'.")]
    public required string Name { get; init; }

    [JsonPropertyName("Unit")]
    [Description("Unit of that item from the same lookup (may be empty).")]
    public string Unit { get; init; } = string.Empty;

    [JsonPropertyName("Values")]
    [Description("Value(s) as text, e.g. ['2500'] for RPM. A DTC item takes an SAE code like ['P0420'].")]
    public required IReadOnlyList<string> Values { get; init; }

    [JsonPropertyName("Pid")]
    [Description("OBD PID of the item from the lookup. Optional.")]
    public int? Pid { get; init; }
}

[Description("Decoded vehicle identity, as generator ids (look each up with lookup_payload_options).")]
public sealed class PayloadVinProfileInput
{
    [JsonPropertyName("Vin")]
    [Description("VIN; filled from the top-level Vin when left out.")]
    public string? Vin { get; init; }

    [JsonPropertyName("Manufacturer")]
    [Description("Manufacturer id (kind 'manufacturer').")]
    public int? Manufacturer { get; init; }

    [JsonPropertyName("Year")]
    [Description("Model year id (kind 'year'; the id, NOT the year number — e.g. search '2015').")]
    public int? Year { get; init; }

    [JsonPropertyName("Make")]
    [Description("Make id (kind 'make').")]
    public int? Make { get; init; }

    [JsonPropertyName("Model")]
    [Description("Model id (kind 'model').")]
    public int? Model { get; init; }

    [JsonPropertyName("Trim")]
    [Description("Trim id (kind 'trim'); 65535 = not set.")]
    public int? Trim { get; init; }

    [JsonPropertyName("BodyCode")]
    [Description("Body code id; 65535 = not set.")]
    public int? BodyCode { get; init; }

    [JsonPropertyName("Engine")]
    [Description("Engine id (kind 'engine').")]
    public int? Engine { get; init; }

    [JsonPropertyName("Transmission")]
    [Description("Transmission id (kind 'transmission'): 0 = Not Set, 1 = Automatic, 2 = Manual.")]
    public int? Transmission { get; init; }

    [JsonPropertyName("MakeGroup")]
    [Description("Make group id; 0 when unknown.")]
    public int? MakeGroup { get; init; }

    [JsonPropertyName("VehID")]
    [Description("Vehicle id; 0 when unknown.")]
    public int? VehId { get; init; }
}

[Description("Record time per payload section (numbers as the generator expects them).")]
public sealed class PayloadRecordTimeInput
{
    [JsonPropertyName("OBD2")] public int? Obd2 { get; init; }
    [JsonPropertyName("ABS")] public int? Abs { get; init; }
    [JsonPropertyName("TCM")] public int? Tcm { get; init; }
    [JsonPropertyName("ODO")] public int? Odo { get; init; }
    [JsonPropertyName("ECM_PCM")] public int? EcmPcm { get; init; }
    [JsonPropertyName("SIL")] public int? Sil { get; init; }
    [JsonPropertyName("ABS_LIGHT")] public int? AbsLight { get; init; }
    [JsonPropertyName("OFM_ITEMS")] public int? OfmItems { get; init; }
    [JsonPropertyName("TPMS")] public int? Tpms { get; init; }
    [JsonPropertyName("TPMS_LIGHT")] public int? TpmsLight { get; init; }
}

[Description("OEM feature/maintenance items.")]
public sealed class PayloadOfmInput
{
    [JsonPropertyName("Items")]
    [Description("The items; [] = none.")]
    public required IReadOnlyList<PayloadOfmItemInput> Items { get; init; }
}

[Description("One OEM feature/maintenance item.")]
public sealed class PayloadOfmItemInput
{
    [JsonPropertyName("ItemId")] [Description("Item id.")] public required int ItemId { get; init; }
    [JsonPropertyName("ItemName")] [Description("Item name.")] public required string ItemName { get; init; }
    [JsonPropertyName("Value")] [Description("Value as text.")] public required string Value { get; init; }
    [JsonPropertyName("Unit")] [Description("Unit (may be empty).")] public string Unit { get; init; } = string.Empty;
    [JsonPropertyName("ItemDescriptionEnum")] [Description("Item description enum; 0 when unknown.")] public int ItemDescriptionEnum { get; init; }
}
