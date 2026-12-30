using System.Diagnostics;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostAtisWeatherLinkageTests
{
    private static readonly DateTimeOffset Now = new(2026,12,30,12,0,0,TimeSpan.Zero);
    private static BridgeMetarObservation Metar(int qnh=1015) {
        var m=new MetarObservation($"METAR ZBAA 301145Z 27010KT 8000 FEW030 20/12 Q{qnh}",
            "METAR","ZBAA",30,11,45,false,false,false,
            new MetarWindObservation(270,10,null,null,null,"27010KT"),
            new MetarVisibilityObservation(8000,MetarVisibilityComparison.Exact,"8000"),
            [],[],[new MetarCloudLayer("FEW",3000,null,false)],[],null,false,20,12,qnh,null,[]);
        return new BridgeMetarObservation(Guid.NewGuid(),Guid.NewGuid(),"ZBAA",m.RawReport,m,Stopwatch.GetTimestamp());
    }
    [TestMethod] public void UsableMetar_PublishesThenUnchangedThenRevision()
    {
        var atis=new AtisInformationManager(()=>Now); var link=new HostAtisWeatherLinkage(atis);
        StringAssert.Contains(link.Refresh(null,Metar(),Now),"新版次");
        StringAssert.Contains(link.Refresh(null,Metar(),Now),"未变化");
        StringAssert.Contains(link.Refresh(null,Metar(1016),Now),"新版次");
        Assert.AreEqual(2,atis.History.Count);
    }
    [TestMethod] public void MissingMetar_PublishesNothing()
    {
        var atis=new AtisInformationManager(()=>Now); var link=new HostAtisWeatherLinkage(atis);
        StringAssert.Contains(link.Refresh(null,null,Now),"未发布");
        Assert.IsNull(atis.Current);
    }
}
