using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostHistoryTimeFilterTests
{
    [TestMethod]
    public void TryParseUtcRange_BlankMeansUnbounded()
    {
        Assert.IsTrue(HostHistoryTimeFilter.TryParseUtcRange(
            null, "  ", out var from, out var to, out var error));
        Assert.IsNull(from);
        Assert.IsNull(to);
        Assert.IsNull(error);
    }

    [TestMethod]
    public void TryParseUtcRange_AcceptsDateAndDateTimeFormatsAsUtc()
    {
        Assert.IsTrue(HostHistoryTimeFilter.TryParseUtcRange(
            "2026-12-23", "2026-12-24 12:30:05",
            out var from, out var to, out _));
        Assert.AreEqual(
            new DateTimeOffset(2026, 12, 23, 0, 0, 0, TimeSpan.Zero), from);
        Assert.AreEqual(
            new DateTimeOffset(2026, 12, 24, 12, 30, 5, TimeSpan.Zero), to);
        Assert.AreEqual(TimeSpan.Zero, from!.Value.Offset);

        Assert.IsTrue(HostHistoryTimeFilter.TryParseUtcRange(
            "2026-12-23T08:00Z", "2026-12-23T09:00:00Z",
            out var fromT, out var toT, out _));
        Assert.AreEqual(8, fromT!.Value.Hour);
        Assert.AreEqual(9, toT!.Value.Hour);
    }

    [TestMethod]
    public void TryParseUtcRange_DateOnlyEndCoversWholeUtcDay()
    {
        Assert.IsTrue(HostHistoryTimeFilter.TryParseUtcRange(
            "2026-12-23", "2026-12-23", out var from, out var to, out _));
        Assert.AreEqual(
            new DateTimeOffset(2026, 12, 23, 0, 0, 0, TimeSpan.Zero), from);
        Assert.IsTrue(to!.Value > new DateTimeOffset(
            2026, 12, 23, 23, 59, 59, TimeSpan.Zero));
        Assert.IsTrue(to.Value < new DateTimeOffset(
            2026, 12, 24, 0, 0, 0, TimeSpan.Zero));
    }

    [TestMethod]
    public void TryParseUtcRange_InvalidFormatOrOrder_ReturnsError()
    {
        Assert.IsFalse(HostHistoryTimeFilter.TryParseUtcRange(
            "23/12/2026", null, out _, out _, out var formatError));
        StringAssert.Contains(formatError, "开始时间 (UTC)");

        Assert.IsFalse(HostHistoryTimeFilter.TryParseUtcRange(
            null, "2026-13-01", out _, out _, out var monthError));
        StringAssert.Contains(monthError, "结束时间 (UTC)");

        Assert.IsFalse(HostHistoryTimeFilter.TryParseUtcRange(
            "2026-12-24", "2026-12-23", out _, out _, out var orderError));
        StringAssert.Contains(orderError, "不能晚于");

        // Local-offset input is not silently reinterpreted as UTC.
        Assert.IsFalse(HostHistoryTimeFilter.TryParseUtcRange(
            "2026-12-23 08:00+08:00", null, out _, out _, out _));
    }

    [TestMethod]
    public void TryBuildQuery_CombinesSessionCallsignTextStationAndTime()
    {
        Assert.IsTrue(HostHistoryTimeFilter.TryBuildQuery(
            " session-1 ", " CCA1234 ", " 申请滑行 ", AtcStation.Ground,
            "2026-12-23 00:00", "2026-12-23 23:59",
            out var query, out var error));
        Assert.IsNull(error);
        Assert.AreEqual("session-1", query!.SessionId);
        Assert.AreEqual("CCA1234", query.Callsign);
        Assert.AreEqual("申请滑行", query.Text);
        Assert.AreEqual(AtcStation.Ground, query.ControllerStation);
        Assert.AreEqual(
            new DateTimeOffset(2026, 12, 23, 0, 0, 0, TimeSpan.Zero),
            query.FromUtc);
        Assert.AreEqual(
            new DateTimeOffset(2026, 12, 23, 23, 59, 0, TimeSpan.Zero),
            query.ToUtc);

        Assert.IsFalse(HostHistoryTimeFilter.TryBuildQuery(
            null, null, null, null, "not-a-time", null,
            out var invalid, out var invalidError));
        Assert.IsNull(invalid);
        Assert.IsNotNull(invalidError);
    }

    [TestMethod]
    public void Search_WithBuiltTimeQuery_FiltersAndClearingRestores()
    {
        var directory = Directory.CreateTempSubdirectory("atc-history-time-").FullName;
        try
        {
            var history = new HostHistoryWorkspace(directory);
            var workspace = new HostSessionWorkspace(eventJournalSink: history.Store);
            workspace.AddAircraft("aircraft-a", "CCA1234", AtcStation.Ground);
            workspace.SendPilotMessageByAircraftKey(
                "aircraft-a", "CCA1234，地面，申请滑行。");
            var sessionId = workspace.Sessions.Single().SessionId;
            var filesBefore = Directory.GetFiles(directory)
                .ToDictionary(path => path, File.ReadAllText);

            var today = DateTimeOffset.UtcNow.ToString("yyyy-MM-dd");
            Assert.IsTrue(HostHistoryTimeFilter.TryBuildQuery(
                sessionId, "CCA1234", "申请滑行", AtcStation.Ground,
                today, today, out var query, out _));
            Assert.AreEqual(1, history.SearchCallHistory(query!).Count);

            Assert.IsTrue(HostHistoryTimeFilter.TryBuildQuery(
                sessionId, null, null, null,
                "2000-01-01", "2000-01-02", out var pastQuery, out _));
            Assert.AreEqual(0, history.SearchCallHistory(pastQuery!).Count);

            // Clearing the time conditions restores the unfiltered result.
            Assert.IsTrue(HostHistoryTimeFilter.TryBuildQuery(
                sessionId, null, null, null, "", "",
                out var clearedQuery, out _));
            Assert.AreEqual(1, history.SearchCallHistory(clearedQuery!).Count);

            foreach (var (path, content) in filesBefore)
                Assert.AreEqual(content, File.ReadAllText(path));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
