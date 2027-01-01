using System.Text.Json;
using ChineseAiAtc.Core.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostLiveDescentTerrainReaderTests
{
    private static SimBriefNavlogFix Fix(string id, double lat, double lon) =>
        new() { Identifier = id, LatitudeDegrees = lat, LongitudeDegrees = lon };
    private static ActiveFlightPlan Plan(params SimBriefNavlogFix[] fixes) => new()
    {
        PreviewVersion = 1, RouteSyntaxValid = true,
        Plan = new() { Status = SimBriefPlanStatus.Parsed, Navlog = fixes }
    };
    private static ActiveFlightPlan Example() => Plan(Fix("TSTA", 0, 0), Fix("TOD", 0, 1), Fix("TSTB", 1, 1));
    private static IReadOnlyList<string> Response(IReadOnlyList<string> args, double value = 123.45,
        string unit = "metersAMSL", string? id = null, int? count = null) =>
        ["{\"type\":\"connection\",\"status\":\"connected\"}", JsonSerializer.Serialize(new
        {
            type = "terrainSamples", source = "MSFS2024_COHERENT_PROFILE_CUT",
            requestId = id ?? args[1], unit,
            elevations = Enumerable.Repeat(value, count ?? args.Count - 2).ToArray()
        })];

    [TestMethod]
    public async Task EarlyProbeRequiresARealBoundSinglePointResponse()
    {
        var calls = 0;
        var reader = new HostLiveDescentTerrainReader((_, args, _) =>
        {
            calls++;
            Assert.AreEqual(3, args.Count);
            Assert.AreEqual("--terrain-samples", args[0]);
            Assert.AreEqual("12.5000000,-34.2500000", args[2]);
            return Task.FromResult(calls switch
            {
                1 => Response(args, value: 0), // legitimate sea level
                2 => Response(args, id: "wrong"),
                3 => Response(args, count: 2),
                4 => Response(args, unit: "feet"),
                _ => (IReadOnlyList<string>)[]
            });
        });
        var point = new HostTerrainPoint(12.5, -34.25);
        Assert.IsTrue(await reader.ProbeAsync("bridge", point, CancellationToken.None));
        for (var i = 0; i < 4; i++)
            Assert.IsFalse(await reader.ProbeAsync("bridge", point, CancellationToken.None));
        Assert.IsFalse(await reader.ProbeAsync("bridge", new(double.NaN, 0), CancellationToken.None));
        Assert.AreEqual(5, calls);
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        await Assert.ThrowsExceptionAsync<OperationCanceledException>(() =>
            reader.ProbeAsync("bridge", point, cancel.Token));
        Assert.AreEqual(5, calls);
    }

    [TestMethod]
    public void SamplesFollowTurnAndWrapAntimeridianWithoutExtrapolation()
    {
        var points = HostLiveDescentTerrainReader.PlanPoints(Example());
        Assert.AreEqual(21, points.Count);
        Assert.AreEqual(1, points[3].Longitude, 0.000001);
        Assert.AreEqual(0, points[3].Latitude, 0.000001);
        Assert.IsTrue(points[6].Latitude > 0);
        Assert.AreEqual(1, points[6].Longitude, 0.000001);
        Assert.IsTrue(points[7].Longitude < points[6].Longitude);
        var wrap = HostLiveDescentTerrainReader.PlanPoints(Plan(
            Fix("TSTA", 0, 178), Fix("TOD", 0, 179.9), Fix("TSTB", 0, -179)));
        Assert.AreEqual(21, wrap.Count);
        Assert.IsTrue(wrap.Any(p => p.Longitude < -179));
        Assert.AreEqual(0, HostLiveDescentTerrainReader.PlanPoints(Plan(
            Fix("A", 0, 0.99), Fix("TOD", 0, 1), Fix("B", 0, 1.01))).Count);
        Assert.AreEqual(0, HostLiveDescentTerrainReader.PlanPoints(Plan(
            Fix("A", 0, 0), Fix("TOD", 0, 1), Fix("TOD", 0, 2), Fix("B", 0, 3))).Count);
    }

    [TestMethod]
    public async Task CompleteBatchesAreBoundAndConvertedButNeverClearance()
    {
        var calls = new List<IReadOnlyList<string>>();
        var reader = new HostLiveDescentTerrainReader((_, args, _) =>
        {
            calls.Add(args.ToArray());
            return Task.FromResult(Response(args, calls.Count == 1 ? -4 : 304.8));
        });
        var plan = Example();
        var result = await reader.ReadAsync("bridge", plan, CancellationToken.None);
        Assert.IsTrue(result.Available);
        Assert.AreEqual(21, result.Samples.Count);
        Assert.AreEqual(1000, result.MaximumObservedFeetAmsl!.Value, 0.00001);
        Assert.AreEqual(HostReviewedDescentCorridorSource.ComputePlanSha256(plan), result.PlanSha256);
        Assert.AreEqual(22, calls[0].Count);
        Assert.AreEqual(3, calls[1].Count);
        Assert.AreNotEqual(calls[0][1], calls[1][1]);
        CollectionAssert.AreEqual(new[] { "--terrain-samples", "--terrain-samples" },
            calls.Select(c => c[0]).ToArray());
        StringAssert.Contains(result.Message, "不构成下降许可");
    }

    [TestMethod]
    public async Task PartialMismatchedOrMalformedResultsRejectWholeObservation()
    {
        foreach (var bad in new Func<IReadOnlyList<string>, IReadOnlyList<string>>[]
        {
            args => Response(args, unit: "feet"),
            args => Response(args, id: "wrong"),
            args => Response(args, count: 0),
            args => Response(args, value: 12001),
            args => [Response(args)[0], Response(args)[1], Response(args)[1]],
            args => ["{\"type\":\"connection\",\"status\":\"connected\"}",
                Response(args)[1].Replace("\"unit\":", "\"unit\":\"feet\",\"unit\":")],
            _ => []
        })
        {
            var calls = 0;
            var reader = new HostLiveDescentTerrainReader((_, args, _) =>
                Task.FromResult(++calls == 1 ? Response(args) : bad(args)));
            var result = await reader.ReadAsync("bridge", Example(), CancellationToken.None);
            Assert.IsFalse(result.Available);
            Assert.AreEqual(0, result.Samples.Count);
            Assert.IsNull(result.MaximumObservedFeetAmsl);
        }
    }

    [TestMethod]
    public async Task MissingProviderAndInvalidPlanNeverSupplySamples()
    {
        var calls = 0;
        var reader = new HostLiveDescentTerrainReader((_, _, _) =>
        {
            calls++;
            throw new InvalidOperationException("unavailable");
        });
        Assert.IsFalse((await reader.ReadAsync("bridge", Example(), CancellationToken.None)).Available);
        Assert.AreEqual(1, calls);
        Assert.IsFalse((await reader.ReadAsync("bridge", Plan(Fix("TOD", 0, 0)), CancellationToken.None)).Available);
        Assert.AreEqual(1, calls);
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        await Assert.ThrowsExceptionAsync<OperationCanceledException>(() =>
            reader.ReadAsync("bridge", Example(), cancel.Token));
    }
}
