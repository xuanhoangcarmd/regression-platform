using System.ComponentModel;
using System.Text.Json.Serialization;

namespace RegressionPlatform.API.Mcp;

// Input of the generate_payload tool, laid out like the web UI's Payload Generator modal. Every field's
// [Description] (published in the MCP tool schema) gives: [Section › Label] as shown in the modal, what it
// means, valid values, and the modal's default. A field left out (null) takes the MODAL DEFAULT — exactly as
// if the user had opened the modal and only changed what they asked for. get_payload_defaults lists them all.
// The tool then applies the modal's sync rules (MIL → MIL monitor, Freeze Frame DTC → ECU freeze frame,
// VIN → Vehicle Profile) and sends the full form to the Payload V6 Generator.

/// <summary>Payload Generator form (same sections and fields as the web modal).</summary>
[Description("The Payload Generator form. Set only what the user asked for; every field left out keeps the modal default (see get_payload_defaults).")]
public sealed class PayloadRequestInput
{
    // ===== Vehicle =====

    [JsonPropertyName("Vin")]
    [Description("[Vehicle › VIN] 17-character VIN. Modal default '1N4BL3AP5DC125177' (2013 Nissan). Also written to Vehicle Profile.")]
    public string? Vin { get; init; }

    [JsonPropertyName("UsbProductId")]
    [Description("[Vehicle › USB Product ID] Product id of the scan tool that captured the payload, 0–65535. Modal default 1688 (0x698).")]
    public int? UsbProductId { get; init; }

    // ===== Payload Settings =====

    [JsonPropertyName("OBD2_MIL")]
    [Description("[Payload Settings › OBD2 MIL (Check Engine)] Check-engine lamp: true = ON, false = OFF. Modal default true. Synced into the 'Malfunction Indicator Lamp (MIL)' entry of ECU and TCU Monitors (1 = ON, 0 = OFF).")]
    public bool? Obd2Mil { get; init; }

    [JsonPropertyName("FF_DTC")]
    [Description("[Payload Settings › Freeze Frame DTC] The ONE DTC that triggered the freeze-frame snapshot (not the DTC list — that is BufECU_DTCs). SAE format P/C/B/U + 0–3 + 3 hex, e.g. 'P0420'. Modal default 'P0420'. Synced into ECU Freeze Frame as 'DTC that caused required freeze frame data storage'. '' = no freeze-frame DTC. PrimaryDtc rule: the payload's PrimaryDtc (MIL-causing DTC) is set only when FF_DTC is ALSO in BufECU_DTCs; left out, it becomes the first OBDII DTC.")]
    public string? FfDtc { get; init; }

    [JsonPropertyName("LedStatus")]
    [Description("[Payload Settings › LED Status] Tool LED result: 'Red' (faults), 'Yellow' (warning / pending), 'Green' (no faults). Modal default 'Red'.")]
    public string? LedStatus { get; init; }

    [JsonPropertyName("SIL")]
    [Description("[Payload Settings › SIL (Service Light)] 'ON' or 'OFF'. Modal default 'ON'.")]
    public string? Sil { get; init; }

    [JsonPropertyName("ABSLightStatus")]
    [Description("[Payload Settings › ABS Light] 'ON', 'OFF', 'Not Supported' or '' (empty). Modal default 'ON'.")]
    public string? AbsLightStatus { get; init; }

    [JsonPropertyName("TPMSLightStatus")]
    [Description("[Payload Settings › TPMS Light] 'ON', 'OFF', 'Not Supported' or '' (empty). Modal default 'OFF'.")]
    public string? TpmsLightStatus { get; init; }

    // ===== OBDII DTCs / TCU DTCs / OEM DTCs =====

    [JsonPropertyName("BufECU_DTCs")]
    [Description("[OBDII DTCs (ECU → DtcsEcmRaw)] Generic OBD-II DTC list of the engine computer — use this for 'OBDII / MIL codes'. Modal default [{Code:'P0420', Type:'Stored'}]; left out, it holds FF_DTC. [] = no ECU DTCs. Include the FF_DTC code here for the payload to have a PrimaryDtc.")]
    public IReadOnlyList<PayloadDtcInput>? EcuDtcs { get; init; }

    [JsonPropertyName("BufTCU_DTCs")]
    [Description("[TCU DTCs (→ DtcsTcmRaw)] Generic OBD-II DTC list of the transmission computer. Modal default []. ")]
    public IReadOnlyList<PayloadDtcInput>? TcuDtcs { get; init; }

    [JsonPropertyName("OEM_DTCs")]
    [Description("[OEM DTCs] Manufacturer-specific (enhanced) DTCs of OEM modules (ABS, SRS, body…). Modal default []. Each uses OemMakeEnum unless it sets MakeEnum.")]
    public IReadOnlyList<PayloadOemDtcInput>? OemDtcs { get; init; }

    // ===== Advanced fields =====

    [JsonPropertyName("BatteryConditionStatus")]
    [Description("[Advanced fields › Battery Condition Status] One of 'Battery status unknown', 'Battery Good', 'Battery Warning', 'Battery Bad', 'Battery Not Detect', 'Battery Low'. Modal default 'Battery status unknown'.")]
    public string? BatteryConditionStatus { get; init; }

    [JsonPropertyName("OdometerValue")]
    [Description("[Advanced fields › Odometer] Reading as a number. Modal default 42892.")]
    public double? OdometerValue { get; init; }

    [JsonPropertyName("OdometerUnit")]
    [Description("[Advanced fields › Odometer unit] 'miles' or 'km'. Modal default 'miles'.")]
    public string? OdometerUnit { get; init; }

    [JsonPropertyName("BatteryVoltage")]
    [Description("[Advanced fields › Battery Voltage (V)] Volts as a number, e.g. 12.6 (sent as '12.6 V'). Modal default 11.65.")]
    public double? BatteryVoltage { get; init; }

    [JsonPropertyName("RecordTime")]
    [Description("[Advanced fields › Record Time (ms per segment)] Only the segments given are changed. Modal defaults: OBD2 7266, ABS 1404, TCM 1929, ODO 2381, ECM_PCM null, SIL 1668, ABS_LIGHT 1017, OFM_ITEMS 11514, TPMS 2346, TPMS_LIGHT 3307.")]
    public PayloadRecordTimeInput? RecordTime { get; init; }

    // ===== Vehicle Profile =====

    [JsonPropertyName("VinProfile")]
    [Description("[Vehicle Profile] Decoded vehicle as generator ids (lookup_payload_options). Only the given ids change; the rest keep the modal default (2013 Nissan: Manufacturer 12, Year 33, Make 29, Model 4, Engine 48, Trim 65535, Transmission 0). When the user names another vehicle, set at least Manufacturer, Year, Make and Model.")]
    public PayloadVinProfileInput? VinProfile { get; init; }

    [JsonPropertyName("OemMakeEnum")]
    [Description("[Vehicle Profile › _Make_Enum] OEM make id used by every OEM DTC (lookup kind 'oemMake', or 'manufacturer' → oemMakeId). Modal default 4 (BMW, the first OEM make). Set it to the vehicle's make when adding OEM DTCs.")]
    public int? OemMakeEnum { get; init; }

    // ===== Monitors / Freeze Frame / OFM =====

    [JsonPropertyName("ECU_Monitors")]
    [Description("[Monitors › ECU Monitors (→ MonitorStatusEcmRaw)] Readiness monitors of the engine computer. Modal default: only the MIL entry (from OBD2_MIL). The MIL entry is always kept in sync with OBD2_MIL.")]
    public IReadOnlyList<PayloadMonitorInput>? EcuMonitors { get; init; }

    [JsonPropertyName("TCU_Monitors")]
    [Description("[Monitors › TCU Monitors (→ MonitorStatusTcmRaw)] Same as ECU Monitors for the transmission computer. Modal default: only the MIL entry.")]
    public IReadOnlyList<PayloadMonitorInput>? TcuMonitors { get; init; }

    [JsonPropertyName("ECU_FreezeFrame")]
    [Description("[Freeze Frame › ECU Freeze Frame (→ FreezeFrameEcmRaw)] Sensor values captured with the freeze-frame DTC. Modal default: the FF DTC entry + 'Fuel Sys 1' = 'OL' + 'Fuel Sys 2' = 'OL'. The FF DTC entry is always kept in sync with FF_DTC.")]
    public IReadOnlyList<PayloadFreezeFrameInput>? EcuFreezeFrame { get; init; }

    [JsonPropertyName("TCU_FreezeFrame")]
    [Description("[Freeze Frame › TCU Freeze Frame (→ FreezeFrameTcmRaw)] Modal default [].")]
    public IReadOnlyList<PayloadFreezeFrameInput>? TcuFreezeFrame { get; init; }

    [JsonPropertyName("OFM")]
    [Description("[OFM Items] OEM feature / maintenance readings. Modal default: no items.")]
    public PayloadOfmInput? Ofm { get; init; }

    [JsonPropertyName("BasePayload")]
    [Description("[Import › Base64 Payload] An existing payload to start from instead of the generator template (the form values are applied on top). Modal default none. Only when the user provides one.")]
    public string? BasePayload { get; init; }
}

[Description("A generic OBD-II DTC.")]
public sealed class PayloadDtcInput
{
    [JsonPropertyName("Code")]
    [Description("SAE DTC: P/C/B/U + 0–3 + 3 hex digits, e.g. 'P0300' (3-byte SAE adds 2 hex, e.g. 'U021200').")]
    public required string Code { get; init; }

    [JsonPropertyName("Type")]
    [Description("Status: 'Stored' (modal default), 'Pending', 'Permanent', 'Current', 'History', 'Past', 'Active', 'MIL', 'FSC', 'Memory'.")]
    public string Type { get; init; } = "Stored";
}

[Description("A manufacturer-specific (OEM) DTC.")]
public sealed class PayloadOemDtcInput
{
    [JsonPropertyName("MakeEnum")]
    [Description("OEM make id; leave out to use OemMakeEnum (_Make_Enum).")]
    public int? MakeEnum { get; init; }

    [JsonPropertyName("System")]
    [Description("[System] OEM system id of the make (lookup kind 'oemSystem', makeId = the OEM make).")]
    public required int System { get; init; }

    [JsonPropertyName("SubSystem")]
    [Description("[SubSystem] OEM sub-system id of the make (lookup kind 'oemSubsystem'); 65535 = not set (default).")]
    public int SubSystem { get; init; } = 65535;

    [JsonPropertyName("Group")]
    [Description("[Group] Innova module group: 0 All, 1 OBDII, 2 ABS (modal default), 4 SRS, 8 TCM, 16 PCM, 32 OBDI, 64 TPMS, 128 ADAS, 255 All.")]
    public int Group { get; init; } = 2;

    [JsonPropertyName("Code")]
    [Description("[Code] SAE form like 'C0035', the manufacturer's own code, or 'No code' / 'Available'.")]
    public required string Code { get; init; }

    [JsonPropertyName("Types")]
    [Description(
        "[Types] Status names (decide RepairStatus). Recommend Repair: 'Confirmed', 'Current', 'Active', 'Permanent', 'MIL', 'Test Failed', 'Present', 'Static', '1 Trip'. "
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
    [Description("State: 0 OFF (MIL), 1 ON (MIL), 2 Not Supported, 3 Not Complete, 4 Complete / Ready (modal default for a new monitor).")]
    public int Key { get; init; } = 4;
}

[Description("A freeze-frame item and its value(s).")]
public sealed class PayloadFreezeFrameInput
{
    [JsonPropertyName("Name")]
    [Description("Item name exactly as in lookup_payload_options kind 'freezeFrameItem', e.g. 'Eng RPM', 'Fuel Sys 1'.")]
    public required string Name { get; init; }

    [JsonPropertyName("Unit")]
    [Description("Unit from the same lookup (may be empty).")]
    public string Unit { get; init; } = string.Empty;

    [JsonPropertyName("Values")]
    [Description("Value(s) as text, e.g. ['2500'].")]
    public required IReadOnlyList<string> Values { get; init; }

    [JsonPropertyName("Pid")]
    [Description("OBD PID from the lookup. Optional.")]
    public int? Pid { get; init; }
}

[Description("Vehicle Profile ids (look each up with lookup_payload_options); fields left out keep the modal default.")]
public sealed class PayloadVinProfileInput
{
    [JsonPropertyName("Manufacturer")] [Description("[Manufacturer] id (kind 'manufacturer'). Modal default 12 (Nissan).")] public int? Manufacturer { get; init; }
    [JsonPropertyName("Year")] [Description("[Year] id, NOT the year number (kind 'year', search '2015'). Modal default 33 (2013).")] public int? Year { get; init; }
    [JsonPropertyName("Make")] [Description("[Make] id (kind 'make'). Modal default 29 (Nissan).")] public int? Make { get; init; }
    [JsonPropertyName("Model")] [Description("[Model] id (kind 'model'). Modal default 4.")] public int? Model { get; init; }
    [JsonPropertyName("Engine")] [Description("[Engine] id (kind 'engine'). Modal default 48.")] public int? Engine { get; init; }
    [JsonPropertyName("Trim")] [Description("[Trim] id (kind 'trim'); 65535 = not set (modal default).")] public int? Trim { get; init; }
    [JsonPropertyName("Transmission")] [Description("[Transmission] 0 Not Set (modal default), 1 Automatic, 2 Manual.")] public int? Transmission { get; init; }
    [JsonPropertyName("BodyCode")] [Description("Body code; 65535 = not set (modal default).")] public int? BodyCode { get; init; }
    [JsonPropertyName("MakeGroup")] [Description("Make group; 0 (modal default).")] public int? MakeGroup { get; init; }
    [JsonPropertyName("VehID")] [Description("Vehicle id; 0 (modal default).")] public int? VehId { get; init; }
}

[Description("Record time in ms per segment; only the given segments change.")]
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
