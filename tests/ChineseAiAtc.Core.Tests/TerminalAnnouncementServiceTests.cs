using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class TerminalAnnouncementServiceTests
{
    private static TerminalAnnouncementRequest Request(
        TerminalAnnouncementScenario scenario = TerminalAnnouncementScenario.BoardingStarted) =>
        new()
        {
            AirportRecordId = "CN-APT-0001",
            AirportName = "测试国际机场",
            Scenario = scenario,
            AirlineName = "测试航空",
            FlightNumber = "TS1234",
            OtherCity = "上海",
            OtherAirportName = "虹桥国际机场",
            Gate = "A12"
        };

    [TestMethod]
    public void FullBoardingAndFinalCallUseOnlyProvidedFields()
    {
        var service = new TerminalAnnouncementService();
        var boarding = service.Build(Request());
        Assert.IsTrue(boarding.IsAccepted);
        Assert.IsFalse(boarding.IsGeneric);
        Assert.AreEqual(0, boarding.MissingFields.Count);
        Assert.AreEqual(
            "女士们、先生们，测试国际机场候机楼广播：乘坐测试航空TS1234次航班前往上海虹桥国际机场的旅客，" +
            "现在开始登机。请携带好随身物品和登机牌，前往A12登机。",
            boarding.Text);

        var finalCall = service.Build(Request(TerminalAnnouncementScenario.FinalCall));
        Assert.IsTrue(finalCall.IsAccepted);
        Assert.IsFalse(finalCall.IsGeneric);
        Assert.IsTrue(finalCall.Text.Contains("TS1234"));
        Assert.IsTrue(finalCall.Text.Contains("A12"));
        Assert.IsTrue(finalCall.Text.Contains("即将起飞"));
        Assert.IsFalse(finalCall.Text.Contains("CA9999"));
    }

    [TestMethod]
    public void MissingFieldsFallBackToGenericWithoutInventingData()
    {
        var service = new TerminalAnnouncementService();
        foreach (var scenario in Enum.GetValues<TerminalAnnouncementScenario>())
        {
            var result = service.Build(new TerminalAnnouncementRequest
            {
                AirportRecordId = "CN-APT-0001",
                AirportName = "测试国际机场",
                Scenario = scenario
            });
            Assert.IsTrue(result.IsAccepted);
            Assert.IsTrue(result.IsGeneric);
            Assert.IsTrue(result.MissingFields.Contains("AirlineName"));
            Assert.IsTrue(result.MissingFields.Contains("FlightNumber"));
            Assert.IsTrue(result.MissingFields.Contains("OtherCity"));
            Assert.IsTrue(result.MissingFields.Contains("OtherAirportName"));
            Assert.AreEqual(
                scenario != TerminalAnnouncementScenario.Arrival,
                result.MissingFields.Contains("Gate"));
            Assert.IsTrue(result.Text.StartsWith(
                "女士们、先生们，测试国际机场候机楼广播：", StringComparison.Ordinal));
            Assert.IsFalse(result.Text.Contains("TS1234"), result.Text);
            Assert.IsFalse(result.Text.Contains("A12"), result.Text);
            Assert.IsFalse(result.Text.Contains("测试航空"), result.Text);
        }
    }

    [TestMethod]
    public void ArrivalIgnoresGateAndRequiresOriginFields()
    {
        var service = new TerminalAnnouncementService();
        var full = service.Build(Request(TerminalAnnouncementScenario.Arrival) with { Gate = null });
        Assert.IsTrue(full.IsAccepted);
        Assert.IsFalse(full.IsGeneric);
        Assert.AreEqual(0, full.MissingFields.Count);
        Assert.IsTrue(full.Text.Contains("从上海虹桥国际机场飞来的测试航空TS1234次航班已经到达"));
        Assert.IsFalse(full.Text.Contains("A12"));

        var partial = service.Build(new TerminalAnnouncementRequest
        {
            AirportRecordId = "CN-APT-0001",
            AirportName = "测试国际机场",
            Scenario = TerminalAnnouncementScenario.Arrival,
            FlightNumber = "TS1234",
            OtherCity = "上海",
            OtherAirportName = "虹桥国际机场"
        });
        Assert.IsTrue(partial.IsGeneric);
        Assert.IsFalse(partial.MissingFields.Contains("Gate"));
        Assert.IsFalse(partial.Text.Contains("TS1234"));
    }

    [TestMethod]
    public void InvalidRequestsAndOverlongFieldsAreRejected()
    {
        var service = new TerminalAnnouncementService();
        Assert.IsFalse(service.Build(null).IsAccepted);
        Assert.AreEqual("TERMINAL_SCENARIO_INVALID",
            service.Build(Request() with { Scenario = (TerminalAnnouncementScenario)99 }).Issues[0]);
        Assert.AreEqual("TERMINAL_AIRPORT_RECORD_INVALID",
            service.Build(Request() with { AirportRecordId = " " }).Issues[0]);
        Assert.AreEqual("TERMINAL_AIRPORT_NAME_INVALID",
            service.Build(Request() with { AirportName = "" }).Issues[0]);
        var tooLongGate = service.Build(Request() with { Gate = new string('A', 13) });
        Assert.IsFalse(tooLongGate.IsAccepted);
        Assert.AreEqual("TERMINAL_GATE_TOO_LONG", tooLongGate.Issues[0]);
        var tooLongFlight = service.Build(Request() with { FlightNumber = new string('9', 13) });
        Assert.IsFalse(tooLongFlight.IsAccepted);
        Assert.AreEqual("TERMINAL_FLIGHTNUMBER_TOO_LONG", tooLongFlight.Issues[0]);
    }
}
