using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class WilcoFinalApproachTests
{
    [TestMethod]
    public void OnlyInboundAlignedAirborneOwnshipEntersCone()
    {
        var runway=new SimulatorFinalRunway("TEST","09",0,0,0,0.01);
        var own=new AircraftSnapshot { Latitude=0,Longitude=-0.05,HeadingDegrees=90,
            GroundSpeedKnots=120,VerticalSpeedFpm=-500 };
        Assert.IsTrue(WilcoFinalApproach.IsOnFinal(runway,own));
        Assert.IsFalse(WilcoFinalApproach.IsOnFinal(runway,own with { Longitude=0.05 }));
        Assert.IsFalse(WilcoFinalApproach.IsOnFinal(runway,own with { HeadingDegrees=270 }));
        Assert.IsFalse(WilcoFinalApproach.IsOnFinal(runway,own with { Latitude=0.09 }));
        Assert.IsFalse(WilcoFinalApproach.IsOnFinal(runway,own with { IsOnGround=true }));
        Assert.IsFalse(WilcoFinalApproach.IsOnFinal(runway,own with { VerticalSpeedFpm=1000 }));
        Assert.IsFalse(WilcoFinalApproach.IsOnFinal(runway,own with { Longitude=double.NaN }));
    }
}
