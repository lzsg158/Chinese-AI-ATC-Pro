using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

// MOD-06 / R04.07: runway occupancy and ground-air conflict check.
// Fail-closed: default result rejects, unknown/incomplete/stale data
// never releases an operation, acceptance is not a clearance.
[TestClass]
public sealed class RunwayConflictEvaluatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 5, 0, 0, TimeSpan.Zero);

    private static RunwayOccupancyObservation Observation(
        RunwayOccupancyState state = RunwayOccupancyState.Clear) => new()
        {
            State = state,
            Source = RunwayEvidenceSources.TrustedSimulator,
            ObservedAtUtc = Now.AddSeconds(-5),
            AirportRecordId = "CN-APT-0001",
            RunwayDesignator = "18L",
            CoversFullRunway = true
        };

    private static RunwayOccupantRecord Occupant(
        string id = "sim:other",
        RunwayOccupancyKind kind = RunwayOccupancyKind.Crossing) => new()
        {
            AircraftId = id,
            Kind = kind,
            AirportRecordId = "CN-APT-0001",
            RunwayDesignator = "18L",
            Source = RunwayEvidenceSources.TrustedSimulator,
            ObservedAtUtc = Now.AddSeconds(-5),
            CoversFullRunway = true
        };

    private static RunwayApproachTrafficRecord Approach(
        string id = "sim:approach", double etaSeconds = 300) => new()
        {
            AircraftId = id,
            AirportRecordId = "CN-APT-0001",
            RunwayDesignator = "18L",
            EstimatedSecondsToTouchdown = etaSeconds,
            Source = RunwayEvidenceSources.TrustedSimulator,
            ObservedAtUtc = Now.AddSeconds(-5)
        };

    private static RunwayConflictRequest Request(
        RunwayOperation operation = RunwayOperation.Takeoff) => new()
        {
            SubjectAircraftId = "sim:user",
            SubjectCallsign = "国航1234",
            Operation = operation,
            AirportRecordId = "CN-APT-0001",
            RunwayDesignator = "18L",
            EvaluationTimeUtc = Now,
            RunwayObservation = Observation(),
            Occupants = [],
            OccupantSetComplete = true,
            Approaches = [],
            ApproachSetComplete = true
        };

    private static RunwayConflictResult Evaluate(RunwayConflictRequest request) =>
        new RunwayConflictEvaluator().Evaluate(request);

    private static void AssertRejectedWith(RunwayConflictResult result, string code)
    {
        Assert.AreEqual(RunwayConflictStatus.Rejected, result.Status);
        Assert.AreEqual(string.Empty, result.ChineseText);
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == code),
            $"expected {code}, got {string.Join(",", result.Issues.Select(i => i.Code))}");
    }

    [TestMethod]
    public void DefaultResult_RejectsWithNoText()
    {
        var result = new RunwayConflictResult();
        Assert.AreEqual(RunwayConflictStatus.Rejected, result.Status);
        Assert.AreEqual(RunwayOccupancyState.Unknown, result.TrustedRunwayState);
        Assert.AreEqual(string.Empty, result.ChineseText);
    }

    [TestMethod]
    public void ClearRunwayNoTraffic_TakeoffAcceptedButNotClearance()
    {
        var result = Evaluate(Request());
        Assert.IsTrue(result.IsAccepted);
        Assert.AreEqual(RunwayOccupancyState.Clear, result.TrustedRunwayState);
        StringAssert.Contains(result.ChineseText, "不是起飞或着陆许可");
    }

    [TestMethod]
    public void OtherOccupant_RejectsEveryOperationWithConflictId()
    {
        foreach (var operation in new[]
        {
            RunwayOperation.Takeoff, RunwayOperation.Crossing, RunwayOperation.LineUpAndWait
        })
        {
            var result = Evaluate(Request(operation) with
            {
                RunwayObservation = Observation(RunwayOccupancyState.Occupied),
                Occupants = [Occupant()]
            });
            AssertRejectedWith(result, "RUNWAY_OCCUPIED_BY_OTHER");
            CollectionAssert.Contains(result.ConflictingAircraftIds.ToArray(), "sim:other");
        }

        var landing = Evaluate(Request(RunwayOperation.Landing) with
        {
            SubjectEstimatedSecondsToTouchdown = 300,
            RunwayObservation = Observation(RunwayOccupancyState.Occupied),
            Occupants = [Occupant(kind: RunwayOccupancyKind.LandingRoll)]
        });
        AssertRejectedWith(landing, "RUNWAY_OCCUPIED_BY_OTHER");
    }

    [TestMethod]
    public void SubjectLinedUp_TakeoffAccepted_OtherOperationsRejected()
    {
        var linedUp = new[]
        {
            Occupant("sim:user", RunwayOccupancyKind.LineUpAndWait)
        };
        var takeoff = Evaluate(Request() with
        {
            RunwayObservation = Observation(RunwayOccupancyState.Occupied),
            Occupants = linedUp
        });
        Assert.IsTrue(takeoff.IsAccepted);

        var crossing = Evaluate(Request(RunwayOperation.Crossing) with
        {
            RunwayObservation = Observation(RunwayOccupancyState.Occupied),
            Occupants = linedUp
        });
        AssertRejectedWith(crossing, "SUBJECT_ALREADY_ON_RUNWAY");
    }

    [TestMethod]
    public void TwoApproaches_SeparationBelowDesignValue_RejectsLanding()
    {
        var result = Evaluate(Request(RunwayOperation.Landing) with
        {
            SubjectEstimatedSecondsToTouchdown = 300,
            Approaches = [Approach(etaSeconds: 340)]
        });
        AssertRejectedWith(result, "APPROACH_TOUCHDOWN_SEPARATION_INSUFFICIENT");
        CollectionAssert.Contains(result.ConflictingAircraftIds.ToArray(), "sim:approach");

        var separated = Evaluate(Request(RunwayOperation.Landing) with
        {
            SubjectEstimatedSecondsToTouchdown = 300,
            Approaches = [Approach(etaSeconds: 395)]
        });
        Assert.IsTrue(separated.IsAccepted);
    }

    [TestMethod]
    public void GroundOperation_ApproachImminent_Rejects()
    {
        foreach (var operation in new[]
        {
            RunwayOperation.Takeoff, RunwayOperation.Crossing, RunwayOperation.LineUpAndWait
        })
        {
            var result = Evaluate(Request(operation) with
            {
                Approaches = [Approach(etaSeconds: 120)]
            });
            AssertRejectedWith(result, "APPROACH_TRAFFIC_IMMINENT");
        }

        var distant = Evaluate(Request() with { Approaches = [Approach(etaSeconds: 126)] });
        Assert.IsTrue(distant.IsAccepted);
    }

    [TestMethod]
    public void ApproachEta_IsNormalizedToEvaluationTime()
    {
        // 400 s observed 20 s ago is 380 s remaining at evaluation time:
        // the 80 s gap to the subject is below 90 s, unlike the raw 100 s.
        var landingConflict = Evaluate(Request(RunwayOperation.Landing) with
        {
            SubjectEstimatedSecondsToTouchdown = 300,
            Approaches = [Approach(etaSeconds: 400) with { ObservedAtUtc = Now.AddSeconds(-20) }]
        });
        AssertRejectedWith(landingConflict, "APPROACH_TOUCHDOWN_SEPARATION_INSUFFICIENT");

        // 130 s observed 20 s ago is 110 s remaining, inside the 120 s guard.
        var groundConflict = Evaluate(Request() with
        {
            Approaches = [Approach(etaSeconds: 130) with { ObservedAtUtc = Now.AddSeconds(-20) }]
        });
        AssertRejectedWith(groundConflict, "APPROACH_TRAFFIC_IMMINENT");
    }

    [TestMethod]
    public void IncompleteOrMissingSets_Reject()
    {
        AssertRejectedWith(Evaluate(Request() with { OccupantSetComplete = null }),
            "OCCUPANT_SET_INCOMPLETE");
        AssertRejectedWith(Evaluate(Request() with { ApproachSetComplete = false }),
            "APPROACH_SET_INCOMPLETE");
        AssertRejectedWith(Evaluate(Request() with { Occupants = null }),
            "OCCUPANT_SET_MISSING");
        AssertRejectedWith(Evaluate(Request() with { Approaches = null }),
            "APPROACH_SET_MISSING");
        AssertRejectedWith(Evaluate(Request() with
        {
            Occupants = new RunwayOccupantRecord?[] { null }
        }), "OCCUPANT_RECORD_NULL");
        AssertRejectedWith(Evaluate(Request() with
        {
            Approaches = new RunwayApproachTrafficRecord?[] { null }
        }), "APPROACH_RECORD_NULL");
    }

    [TestMethod]
    public void EvidenceConflictingWithOccupants_RejectsAsUntrusted()
    {
        var clearButOccupied = Evaluate(Request() with { Occupants = [Occupant()] });
        AssertRejectedWith(clearButOccupied, "RUNWAY_EVIDENCE_CONFLICTS_WITH_OCCUPANTS");

        var occupiedNoRecord = Evaluate(Request() with
        {
            RunwayObservation = Observation(RunwayOccupancyState.Occupied)
        });
        AssertRejectedWith(occupiedNoRecord, "RUNWAY_OCCUPIED_WITHOUT_OCCUPANT_RECORD");

        AssertRejectedWith(Evaluate(Request() with { RunwayObservation = null }),
            "RUNWAY_EVIDENCE_MISSING");
    }

    [TestMethod]
    public void StaleFutureAndNonUtcEvidence_Reject()
    {
        AssertRejectedWith(Evaluate(Request() with
        {
            RunwayObservation = Observation() with { ObservedAtUtc = Now.AddSeconds(-31) }
        }), "RUNWAY_EXPIRED");
        AssertRejectedWith(Evaluate(Request() with
        {
            Occupants = [Occupant() with { ObservedAtUtc = Now.AddSeconds(1) }],
            RunwayObservation = Observation(RunwayOccupancyState.Occupied)
        }), "OCCUPANT_TIME_IN_FUTURE");
        AssertRejectedWith(Evaluate(Request() with
        {
            Approaches = [Approach() with
            {
                ObservedAtUtc = new DateTimeOffset(2026, 12, 24, 13, 0, 0, TimeSpan.FromHours(8))
            }]
        }), "APPROACH_TIME_NOT_UTC");
        AssertRejectedWith(Evaluate(Request() with { EvaluationTimeUtc = null }),
            "MISSING_EVALUATION_TIME");
    }

    [TestMethod]
    public void UndefinedEnums_Reject()
    {
        AssertRejectedWith(Evaluate(Request((RunwayOperation)999)), "UNDEFINED_OPERATION");
        AssertRejectedWith(Evaluate(Request((RunwayOperation)(-1))), "UNDEFINED_OPERATION");
        AssertRejectedWith(Evaluate(Request(RunwayOperation.Unknown)), "UNDEFINED_OPERATION");
        AssertRejectedWith(Evaluate(Request() with
        {
            RunwayObservation = Observation(RunwayOccupancyState.Occupied),
            Occupants = [Occupant(kind: (RunwayOccupancyKind)999)]
        }), "UNDEFINED_OCCUPANCY_KIND");
        AssertRejectedWith(Evaluate(Request() with
        {
            RunwayObservation = Observation((RunwayOccupancyState)(-1))
        }), "RUNWAY_STATE_UNKNOWN");
    }

    [TestMethod]
    public void InvalidEtaValues_Reject()
    {
        foreach (var eta in new[] { double.NaN, double.PositiveInfinity, -1, 3601, 90.5 })
        {
            AssertRejectedWith(Evaluate(Request(RunwayOperation.Landing) with
            {
                SubjectEstimatedSecondsToTouchdown = eta
            }), "SUBJECT_ETA_OUT_OF_RANGE");
            AssertRejectedWith(Evaluate(Request() with
            {
                Approaches = [Approach(etaSeconds: eta)]
            }), "APPROACH_ETA_OUT_OF_RANGE");
        }
        AssertRejectedWith(Evaluate(Request(RunwayOperation.Landing)),
            "SUBJECT_ETA_MISSING");
        AssertRejectedWith(Evaluate(Request() with
        {
            Approaches = [Approach() with { EstimatedSecondsToTouchdown = null }]
        }), "APPROACH_ETA_MISSING");
    }

    [TestMethod]
    public void BindingMismatchAndDuplicates_Reject()
    {
        AssertRejectedWith(Evaluate(Request() with { AirportRecordId = "CN-APT-9999" }),
            "INVALID_AIRPORT_RECORD_ID");
        AssertRejectedWith(Evaluate(Request() with { RunwayDesignator = "37" }),
            "INVALID_RUNWAY_DESIGNATOR");
        AssertRejectedWith(Evaluate(Request() with { AirportRecordId = null }),
            "INVALID_AIRPORT_RECORD_ID");
        AssertRejectedWith(Evaluate(Request() with
        {
            RunwayObservation = Observation(RunwayOccupancyState.Occupied),
            Occupants = [Occupant() with { RunwayDesignator = "18R" }]
        }), "OCCUPANT_RUNWAY_MISMATCH");
        AssertRejectedWith(Evaluate(Request() with
        {
            Approaches = [Approach() with { AirportRecordId = "CN-APT-0002" }]
        }), "APPROACH_AIRPORT_MISMATCH");
        AssertRejectedWith(Evaluate(Request() with
        {
            RunwayObservation = Observation(RunwayOccupancyState.Occupied),
            Occupants = [Occupant(), Occupant()]
        }), "DUPLICATE_OCCUPANT");
        AssertRejectedWith(Evaluate(Request() with
        {
            Approaches = [Approach(), Approach()]
        }), "DUPLICATE_APPROACH");
    }

    [TestMethod]
    public void SubjectInApproachSetOrAircraftInBothSets_Reject()
    {
        AssertRejectedWith(Evaluate(Request(RunwayOperation.Landing) with
        {
            SubjectEstimatedSecondsToTouchdown = 600,
            Approaches = [Approach("sim:user", 300)]
        }), "SUBJECT_IN_APPROACH_SET");

        AssertRejectedWith(Evaluate(Request() with
        {
            RunwayObservation = Observation(RunwayOccupancyState.Occupied),
            Occupants = [Occupant()],
            Approaches = [Approach("sim:other", 600)]
        }), "AIRCRAFT_IN_BOTH_SETS");
    }

    [TestMethod]
    public void MissingSourceOrCoverage_Reject()
    {
        AssertRejectedWith(Evaluate(Request() with
        {
            RunwayObservation = Observation() with { Source = " " }
        }), "RUNWAY_SOURCE_UNTRUSTED");
        AssertRejectedWith(Evaluate(Request() with
        {
            RunwayObservation = Observation() with { CoversFullRunway = null }
        }), "RUNWAY_COVERAGE_INCOMPLETE");
        AssertRejectedWith(Evaluate(Request() with
        {
            RunwayObservation = Observation(RunwayOccupancyState.Occupied),
            Occupants = [Occupant() with { CoversFullRunway = false }]
        }), "OCCUPANT_COVERAGE_INCOMPLETE");
    }

    [TestMethod]
    public void ArbitrarySourceString_IsNotTrusted()
    {
        // R04.06 only checks source non-empty; R04.07 must not copy that.
        AssertRejectedWith(Evaluate(Request() with
        {
            RunwayObservation = Observation() with { Source = "随便填的来源" }
        }), "RUNWAY_SOURCE_UNTRUSTED");
        AssertRejectedWith(Evaluate(Request() with
        {
            RunwayObservation = Observation(RunwayOccupancyState.Occupied),
            Occupants = [Occupant() with { Source = "unknown-feed" }]
        }), "OCCUPANT_SOURCE_UNTRUSTED");
        AssertRejectedWith(Evaluate(Request() with
        {
            Approaches = [Approach() with { Source = "unknown-feed" }]
        }), "APPROACH_SOURCE_UNTRUSTED");

        var operatorConfirmed = Evaluate(Request() with
        {
            RunwayObservation = Observation() with
            {
                Source = RunwayEvidenceSources.OperatorConfirmed
            }
        });
        Assert.IsTrue(operatorConfirmed.IsAccepted);
    }

    [TestMethod]
    public void InvalidOptions_Throw()
    {
        Assert.ThrowsException<ArgumentException>(() =>
            new RunwayConflictEvaluator(new RunwayConflictOptions
            {
                MinApproachTouchdownSeparationSeconds = double.NaN
            }));
        Assert.ThrowsException<ArgumentException>(() =>
            new RunwayConflictEvaluator(new RunwayConflictOptions
            {
                GroundOperationApproachGuardSeconds = -1
            }));
        Assert.ThrowsException<ArgumentException>(() =>
            new RunwayConflictEvaluator(new RunwayConflictOptions
            {
                EvidenceMaxAge = TimeSpan.Zero
            }));
    }
}
