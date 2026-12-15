namespace ChineseAiAtc.Core.Models;

public enum AtcStation
{
    Unknown,
    Ground,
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
    GoAround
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
