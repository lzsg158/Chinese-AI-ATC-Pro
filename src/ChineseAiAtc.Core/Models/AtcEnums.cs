namespace ChineseAiAtc.Core.Models;

public enum AtcPhraseologyLanguage
{
    Chinese,
    English
}

public enum AtcStation
{
    Unknown,
    ClearanceDelivery,
    Ground,
    Apron,
    Tower,
    Departure,
    Approach,
    Center
}

public enum AtcIntent
{
    Unknown,
    CheckIn,
    RequestPushback,
    RequestTaxi,
    ReadyForDeparture,
    RequestTakeoff,
    ReportAltitude,
    ReportSpeed,
    RequestLanding,
    GoAround,
    // Appended last so existing numeric values do not shift.
    ReportHeading,
    RequestDepartureClearance,
    // Controller-origin only; never recognized from pilot text or AI.
    ControllerDescent
}

public enum AtcParsedField
{
    Callsign,
    Runway,
    Altitude,
    Heading,
    Speed,
    Route,
    Intent
}

public enum FlightPhase
{
    Unknown,
    Parked,
    Pushback,
    Taxi,
    Takeoff,
    Climb,
    Cruise,
    Descent,
    Approach,
    Landing,
    GoAround
}

public enum ReadbackStatus
{
    NoPendingInstruction,
    Correct,
    Incorrect,
    Incomplete
}

public enum ReadbackField
{
    Callsign,
    Runway,
    Altitude,
    Heading,
    Speed,
    ClearanceType,
    TaxiRoute,
    HoldShortPoint,
    NextController,
    NextFrequency,
    Destination,
    DepartureRoute,
    Squawk
}

public enum FlightPhaseTransitionStatus
{
    Accepted,
    StaleState,
    InvalidTransition,
    NoChange,
    UnknownTarget,
    AircraftNotFound
}

public enum ControllerHandoffStatus
{
    PendingRadioVerification,
    Completed,
    ReadbackPending,
    AlreadyPending,
    NoExpectedHandoff,
    WrongTarget,
    NoPendingHandoff,
    StaleTarget,
    RadioNotVerified,
    AlreadyActive,
    CancelledByPhaseChange,
    FrequencyNotConfigured,
    RadioUnavailable,
    RadioUnitMismatch,
    FrequencyMismatch,
    StaleRadioState,
    RadioTuneFailed,
    CancelledByOperator,
    AwaitingManualTransferAuthorization,
    // Appended last so persisted enum values remain stable.
    CancelledByIdentityChange
}

public enum RadioUnit
{
    COM1,
    COM2,
    COM3
}

public enum RadioOperationStatus
{
    Succeeded,
    Unavailable,
    Unsupported,
    InvalidRequest,
    Failed
}
