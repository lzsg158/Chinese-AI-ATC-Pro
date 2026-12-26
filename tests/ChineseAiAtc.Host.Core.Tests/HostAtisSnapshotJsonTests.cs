using System.Text;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostAtisSnapshotJsonTests
{
    private string _root = string.Empty;

    [TestInitialize]
    public void SetUp() =>
        _root = Directory.CreateTempSubdirectory("atc-atis-json-").FullName;

    [TestCleanup]
    public void TearDown() => Directory.Delete(_root, recursive: true);

    private string Write(string name, string content)
    {
        var path = Path.Combine(_root, name);
        File.WriteAllText(path, content, Encoding.UTF8);
        return path;
    }

    [TestMethod]
    public void TryReadFile_ValidSnapshot_ParsesFields()
    {
        var path = Write("snapshot.json", """
            {
              "airportId": "ZBAA",
              "airportNameZh": "北京首都",
              "airportNameEn": "Beijing Capital",
              "observedAt": "2026-12-26T04:00:00Z",
              "validFrom": "2026-12-26T04:00:00Z",
              "validUntil": "2026-12-26T04:30:00Z",
              "weather": { "windDirectionDegrees": 180, "windSpeedKnots": 10 },
              "runways": { "arrivalRunway": "36L", "knownRunways": ["36L", "36R"] },
              "operationalNotesZh": "测试快照"
            }
            """);
        Assert.IsTrue(HostAtisSnapshotJson.TryReadFile(path, out var snapshot, out var message),
            message);
        Assert.IsNotNull(snapshot);
        Assert.AreEqual("ZBAA", snapshot!.AirportId);
        Assert.AreEqual(180, snapshot.Weather!.WindDirectionDegrees);
        CollectionAssert.AreEqual(new[] { "36L", "36R" }, snapshot.Runways!.KnownRunways!.ToArray());
        StringAssert.Contains(message, "已读取");
    }

    [TestMethod]
    public void TryReadFile_UnknownMemberOrBrokenJson_IsRejected()
    {
        var unknown = Write("unknown.json", """
            { "airportId": "ZBAA", "unexpected": true }
            """);
        Assert.IsFalse(HostAtisSnapshotJson.TryReadFile(unknown, out var snapshot, out var message));
        Assert.IsNull(snapshot);
        StringAssert.Contains(message, "无法解析");

        var broken = Write("broken.json", "{ not json");
        Assert.IsFalse(HostAtisSnapshotJson.TryReadFile(broken, out snapshot, out message));
        Assert.IsNull(snapshot);
    }

    [TestMethod]
    public void TryReadFile_MissingEmptyOrOversize_IsRejected()
    {
        Assert.IsFalse(HostAtisSnapshotJson.TryReadFile(
            Path.Combine(_root, "missing.json"), out var snapshot, out var message));
        Assert.IsNull(snapshot);
        StringAssert.Contains(message, "不存在");

        Assert.IsFalse(HostAtisSnapshotJson.TryReadFile("", out snapshot, out message));
        Assert.IsNull(snapshot);

        var empty = Write("empty.json", "null");
        Assert.IsFalse(HostAtisSnapshotJson.TryReadFile(empty, out snapshot, out message));
        Assert.IsNull(snapshot);

        var huge = Write("huge.json", new string(' ', HostAtisSnapshotJson.MaximumInputBytes + 1));
        Assert.IsFalse(HostAtisSnapshotJson.TryReadFile(huge, out snapshot, out message));
        Assert.IsNull(snapshot);
        StringAssert.Contains(message, "上限");
    }
}
