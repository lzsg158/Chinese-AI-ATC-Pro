using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostRadioTuneRequestBuilderTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 26, 4, 0, 0, TimeSpan.Zero);

    private static BridgeRadioTelemetry Telemetry(
        decimal activeMhz = 118.000m, TimeSpan? age = null, bool available = true) =>
        new()
        {
            ObservedAt = Now - (age ?? TimeSpan.FromMilliseconds(500)),
            Com1 = new RadioState
            {
                RadioUnit = RadioUnit.COM1,
                IsAvailable = available,
                ActiveFrequencyMHz = activeMhz,
                ObservedAt = Now - (age ?? TimeSpan.FromMilliseconds(500))
            },
            Com2 = new RadioState
            {
                RadioUnit = RadioUnit.COM2,
                IsAvailable = true,
                ActiveFrequencyMHz = 121.500m,
                ObservedAt = Now - (age ?? TimeSpan.FromMilliseconds(500))
            }
        };

    [TestMethod]
    public void TryBuild_ValidFreshTelemetry_BuildsRequest()
    {
        Assert.IsTrue(HostRadioTuneRequestBuilder.TryBuild(
            Telemetry(), RadioUnit.COM1, "118.025", Now, out var request, out var message));
        Assert.IsNotNull(request);
        Assert.AreEqual(RadioUnit.COM1, request!.Unit);
        Assert.AreEqual(118000, request.ExpectedKhz);
        Assert.AreEqual(118025, request.TargetKhz);
        StringAssert.Contains(message, "118.025");
    }

    [TestMethod]
    public void TryBuild_StaleOrUnavailableTelemetry_IsRejected()
    {
        Assert.IsFalse(HostRadioTuneRequestBuilder.TryBuild(
            Telemetry(age: TimeSpan.FromSeconds(3)), RadioUnit.COM1, "118.025", Now,
            out var request, out var staleMessage));
        Assert.IsNull(request);
        StringAssert.Contains(staleMessage, "过期");

        Assert.IsFalse(HostRadioTuneRequestBuilder.TryBuild(
            Telemetry(available: false), RadioUnit.COM1, "118.025", Now,
            out request, out var unavailableMessage));
        Assert.IsNull(request);
        StringAssert.Contains(unavailableMessage, "不可用");
    }

    [TestMethod]
    public void TryBuild_InvalidTargetOrChannelSpacing_IsRejected()
    {
        foreach (var target in new[] { "137.000", "118.010", "abc", "", "118.000" })
        {
            Assert.IsFalse(HostRadioTuneRequestBuilder.TryBuild(
                Telemetry(), RadioUnit.COM1, target, Now, out var request, out _),
                target);
            Assert.IsNull(request, target);
        }

        Assert.IsFalse(HostRadioTuneRequestBuilder.TryBuild(
            Telemetry(activeMhz: 118.012m), RadioUnit.COM1, "118.025", Now,
            out var nonStandard, out _));
        Assert.IsNull(nonStandard);
    }
}
