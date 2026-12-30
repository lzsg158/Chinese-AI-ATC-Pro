using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>One project airport identity choice for the offline confirmation window.</summary>
public sealed record HostFlightPlanAirportChoice(
    string Id,
    string AirportName,
    string? SimulatorAirportIdent)
{
    public string DisplayName => $"{Id} · {AirportName}";

    public override string ToString() => DisplayName;
}

/// <summary>
/// Caller-supplied offline confirmation input. The workspace never reads
/// SimBrief over the network, reads simulator files, or changes Host sessions.
/// </summary>
public sealed record HostFlightPlanConfirmationInput
{
    public string? SessionAircraftKey { get; init; }
    public string? SessionId { get; init; }
    public SimBriefPlanResult? SimBriefPlan { get; init; }
    public FlightPlanNavigationSnapshot? AircraftFms { get; init; }
    public FlightPlanNavigationSnapshot? MsfsWorldNavigation { get; init; }
    public string? OriginAirportRecordId { get; init; }
    public string? DestinationAirportRecordId { get; init; }
    public FrequencyPlan? FrequencyPlan { get; init; }
    public IReadOnlyList<FormalRouteSegmentClaim?>? AtcRouteClaims { get; init; }
    public string? NavigationVersion { get; init; }
}

/// <summary>
/// In-memory Host workspace for phase 1C offline flight-plan confirmation.
/// It calls the phase 1B service only with caller-supplied snapshots. Until the
/// operator explicitly selects a usable source and confirms it, the workspace
/// exposes only a non-actionable diagnostic binding and never a confirmed ATC
/// chain. Changing an input, refreshing, or losing the session clears the
/// confirmation state. Nothing here writes files, opens a network connection,
/// tunes a radio, or mutates a Host session.
/// </summary>
public sealed class HostFlightPlanConfirmationWorkspace
{
    public const string AirportCatalogFileName = "airport-catalog.json";
    public const string UnconfirmedSource = "待确认（尚未形成正式 ATC 链路）";

    private FlightPlanNavigationSourceKind? _selectedSource;
    private string _notice = string.Empty;

    public HostFlightPlanConfirmationWorkspace(HostFlightPlanConfirmationInput? input = null)
    {
        Input = NormalizeInput(input);
        Evaluate();
    }

    public HostFlightPlanConfirmationInput Input { get; private set; }

    public FlightPlanConfirmationResult Result { get; private set; } = null!;

    /// <summary>Raw 1B binding for diagnostic display only; null after confirmation.</summary>
    public FlightPlanAtcBinding? PreviewAtcBinding { get; private set; }

    /// <summary>Present only after explicit source selection and confirmation.</summary>
    public FlightPlanAtcBinding? ConfirmedAtcBinding { get; private set; }

    public FlightPlanConfirmedSnapshot? ConfirmedPlan { get; private set; }

    public bool IsConfirmed => ConfirmedAtcBinding is not null && ConfirmedPlan is not null;

    public bool HasConfirmedAtcChain => IsConfirmed;

    public bool HasSession => !string.IsNullOrWhiteSpace(Input.SessionAircraftKey);

    public bool HasSimBriefPlan => Input.SimBriefPlan is not null;

    public bool HasAcceptedSimBriefPlan => Input.SimBriefPlan?.IsAccepted == true;

    public FlightPlanNavigationSourceKind? SelectedSource => _selectedSource;

    public bool IsSelectedSourceAvailable => _selectedSource is { } selected
        && Result.Sources.Any(source => source.Source == selected && source.IsUsable);

    public bool HasSelectedSourceUnavailable => _selectedSource is not null
        && !IsSelectedSourceAvailable;

    public bool CanConfirmSelectedSource =>
        !IsConfirmed && _selectedSource is not null && IsSelectedSourceAvailable;

    public string Notice => _notice;

    /// <summary>Loads project airport choices, never guessing a record id from ICAO.</summary>
    public static IReadOnlyList<HostFlightPlanAirportChoice> LoadAirports(
        string? dataDirectory,
        FrequencyPlan? frequencyPlan = null)
    {
        if (!string.IsNullOrWhiteSpace(dataDirectory))
        {
            try
            {
                var path = Path.Combine(dataDirectory, AirportCatalogFileName);
                if (File.Exists(path))
                {
                    var catalog = AirportCatalogJson.Deserialize(File.ReadAllText(path));
                    var fromCatalog = catalog.AirportRecords
                        .Where(record => !string.IsNullOrWhiteSpace(record.Id))
                        .Select(record => new HostFlightPlanAirportChoice(
                            record.Id.Trim(),
                            string.IsNullOrWhiteSpace(record.AirportName)
                                ? record.Id.Trim()
                                : record.AirportName.Trim(),
                            record.SimulatorAirportIdent))
                        .GroupBy(choice => choice.Id, StringComparer.Ordinal)
                        .Select(group => group.First())
                        .OrderBy(choice => choice.Id, StringComparer.Ordinal)
                        .ToArray();
                    if (fromCatalog.Length > 0)
                        return fromCatalog;
                }
            }
            catch (Exception error) when (IsDataError(error))
            {
                // Fall back to the plan below; the window shows a degraded state.
            }
        }

        if (frequencyPlan is null)
            return [];

        return frequencyPlan.Airports
            .Where(airport => !string.IsNullOrWhiteSpace(airport.AirportRecordId))
            .Select(airport => new HostFlightPlanAirportChoice(
                airport.AirportRecordId!.Trim(),
                string.IsNullOrWhiteSpace(airport.Name)
                    ? airport.AirportRecordId!.Trim()
                    : airport.Name.Trim(),
                null))
            .GroupBy(choice => choice.Id, StringComparer.Ordinal)
            .Select(group => group.First())
            .OrderBy(choice => choice.Id, StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>Re-evaluates the current input and clears any confirmation or selection.</summary>
    public void Refresh()
    {
        _selectedSource = null;
        _notice = string.Empty;
        Evaluate();
    }

    /// <summary>
    /// Replaces the complete input (new plan, session, airports or snapshots).
    /// Any change clears selection and confirmation and requires confirming again.
    /// </summary>
    public void UpdateInput(HostFlightPlanConfirmationInput? input)
    {
        Input = NormalizeInput(input);
        _selectedSource = null;
        _notice = string.Empty;
        Evaluate();
    }

    /// <summary>
    /// Explicitly records an operator source choice without confirming it. An
    /// unavailable choice is retained so confirmation cannot silently switch to
    /// another source and the unavailable-source issue stays visible.
    /// </summary>
    public void SelectSource(FlightPlanNavigationSourceKind source)
    {
        _selectedSource = source;
        _notice = string.Empty;
        Evaluate();
    }

    /// <summary>
    /// Confirms only the explicitly selected source. Returns true only when the
    /// resulting confirmed snapshot actually belongs to that source.
    /// </summary>
    public bool ConfirmSelectedSource()
    {
        if (_selectedSource is not { } selected)
        {
            _notice = "请先选择可用来源，再确认所选来源。";
            Evaluate();
            return false;
        }

        var request = BuildRequest(selected, operatorConfirmed: true);
        var raw = FlightPlanConfirmationService.Confirm(request);
        if (raw.IsConfirmed
            && raw.SelectedSource == selected
            && raw.ConfirmedPlan is not null)
        {
            Result = raw;
            ConfirmedAtcBinding = raw.AtcBinding;
            ConfirmedPlan = raw.ConfirmedPlan;
            PreviewAtcBinding = null;
            _notice = $"已确认来源：{raw.ConfirmedPlan.SourceLabel}。";
            return true;
        }

        _selectedSource = selected;
        _notice = HasUnavailableSelection(raw, selected)
            ? "所选来源不可用，未确认，也不会自动切换到其他来源。"
            : "所选来源未通过确认，请刷新或重新选择来源。";
        SetUnconfirmed(raw);
        return false;
    }

    private void Evaluate()
    {
        if (_selectedSource is { } selected)
        {
            // A usable selection is only previewed until ConfirmSelectedSource is
            // called; phase 1B treats SelectedSource as immediate confirmation.
            var probe = FlightPlanConfirmationService.Confirm(
                BuildRequest(selected: null, operatorConfirmed: false));
            if (!probe.Sources.Any(source => source.Source == selected && source.IsUsable))
            {
                var unavailable = FlightPlanConfirmationService.Confirm(
                    BuildRequest(selected, operatorConfirmed: false));
                SetUnconfirmed(unavailable);
                return;
            }

            SetUnconfirmed(probe);
            return;
        }

        SetUnconfirmed(FlightPlanConfirmationService.Confirm(
            BuildRequest(selected: null, operatorConfirmed: false)));
    }

    private void SetUnconfirmed(FlightPlanConfirmationResult raw)
    {
        ConfirmedAtcBinding = null;
        ConfirmedPlan = null;
        PreviewAtcBinding = raw.AtcBinding;
        var safeBinding = SafeUnconfirmedBinding(raw.AtcBinding);
        Result = raw with
        {
            IsConfirmed = false,
            ConfirmedPlan = null,
            AtcBinding = safeBinding
        };
    }

    private FlightPlanConfirmationRequest BuildRequest(
        FlightPlanNavigationSourceKind? selected,
        bool operatorConfirmed) => new()
    {
        SimBrief = Input.SimBriefPlan,
        AircraftFms = Input.AircraftFms,
        MsfsWorldNavigation = Input.MsfsWorldNavigation,
        OriginAirportRecordId = Input.OriginAirportRecordId,
        DestinationAirportRecordId = Input.DestinationAirportRecordId,
        FrequencyPlan = Input.FrequencyPlan,
        NavigationVersion = Input.NavigationVersion,
        AtcRouteClaims = Input.AtcRouteClaims,
        SelectedSource = selected,
        OperatorConfirmed = operatorConfirmed
    };

    private static FlightPlanAtcBinding SafeUnconfirmedBinding(FlightPlanAtcBinding raw)
    {
        var degraded = raw.Status == FlightPlanAtcSource.Degraded;
        return raw with
        {
            Status = degraded
                ? FlightPlanAtcSource.Degraded
                : FlightPlanAtcSource.NotRequested,
            Source = degraded ? raw.Source : UnconfirmedSource,
            UsedBasicFallback = false,
            UsedFormalRouteResolver = false,
            Positions = [],
            Handoffs = [],
            FormalRoute = null,
            DepartureChain = null,
            ArrivalChain = null
        };
    }

    private static bool HasUnavailableSelection(
        FlightPlanConfirmationResult result,
        FlightPlanNavigationSourceKind selected) =>
        result.Issues.Any(issue => issue.Code == "SELECTED_SOURCE_UNAVAILABLE")
        && !result.Sources.Any(source => source.Source == selected && source.IsUsable);

    private static HostFlightPlanConfirmationInput NormalizeInput(
        HostFlightPlanConfirmationInput? input) => input is null
        ? new HostFlightPlanConfirmationInput()
        : input with
        {
            SessionAircraftKey = NormalizeOptional(input.SessionAircraftKey),
            SessionId = NormalizeOptional(input.SessionId),
            OriginAirportRecordId = NormalizeOptional(input.OriginAirportRecordId),
            DestinationAirportRecordId = NormalizeOptional(input.DestinationAirportRecordId),
            NavigationVersion = NormalizeOptional(input.NavigationVersion)
        };

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static bool IsDataError(Exception error) =>
        error is IOException or UnauthorizedAccessException or JsonException
            or InvalidDataException or NotSupportedException or ArgumentException
            or System.Security.SecurityException;
}
