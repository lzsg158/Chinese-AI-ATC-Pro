using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostRecognizedFieldsTests
{
    [TestMethod]
    public void Workspace_LastRecognizedSummary_ShowsFieldsReadOnly()
    {
        var workspace = new HostSessionWorkspace();
        workspace.AddAircraft("aircraft-a", "CCA1234", AtcStation.Tower);
        Assert.AreEqual("已识别：暂无最近请求。", workspace.LastRecognizedSummary);

        workspace.SendPilotMessageByAircraftKey(
            "aircraft-a",
            "国航1234，航向090，高度9000米，速度450节，跑道27左，请求起飞");

        var request = workspace.LastRecognizedRequest;
        Assert.IsNotNull(request);
        Assert.AreEqual("国航1234", request.Callsign);
        Assert.AreEqual("中国国际航空", request.ReportedAirline);
        Assert.AreEqual(AtcIntent.RequestTakeoff, request.Intent);
        Assert.AreEqual(90, request.ReportedHeadingDegrees);
        StringAssert.Contains(workspace.LastRecognizedSummary, "呼号 国航1234");
        StringAssert.Contains(workspace.LastRecognizedSummary, "航司 中国国际航空");
        StringAssert.Contains(workspace.LastRecognizedSummary, "跑道 27L");
        StringAssert.Contains(workspace.LastRecognizedSummary, "不可信字段：无");
    }

    [TestMethod]
    public void Workspace_LastRecognizedSummary_MarksUntrustedAndMissing()
    {
        var workspace = new HostSessionWorkspace();
        workspace.AddAircraft("aircraft-a", "CCA1234", AtcStation.Tower);

        workspace.SendPilotMessageByCallsign("国航1234，航向090，航向180");

        StringAssert.Contains(workspace.LastRecognizedSummary, "航向 未识别");
        StringAssert.Contains(workspace.LastRecognizedSummary, "Heading");
        StringAssert.Contains(workspace.LastRecognizedSummary, "航路 未识别");
    }
}
