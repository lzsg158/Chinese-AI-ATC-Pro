using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class SimulatorProcedureConstraintTests
{
    private static ProcedureLimit? Alt(int descriptor, double firstFeet=0, double secondFeet=0) =>
        ProcedureLimit.FromSdk(descriptor,firstFeet*0.3048,secondFeet*0.3048,true);
    private static ProcedureLimit? Speed(int descriptor,double knots=0) =>
        ProcedureLimit.FromSdk(descriptor,knots,null,false);
    private static SimulatorProcedureLeg Leg(string name,double lon,ProcedureLimit? altitude,ProcedureLimit? speed) =>
        new(name,"ZZ",'W',18,10,lon) { AltitudeLimit=altitude,SpeedLimit=speed };
    private static SimBriefNavlogFix Fix(string name,double lon,double? alt,double? speed)=>new()
    {
        Identifier=name,PointType="wpt", LatitudeDegrees=10,LongitudeDegrees=lon,
        ViaAirway="TEST1A", IsProcedure=true, PlannedAltitudeFeet=alt,PlannedIndicatedAirspeedKnots=speed
    };
    private static SimulatorTerminalProcedure Procedure(params SimulatorProcedureLeg[] legs) =>
        new("TEST2A",[new("09L",[])],[],legs);
    private static ProcedureConstraintReport Compare(SimulatorTerminalProcedure procedure,params SimBriefNavlogFix[] fixes) =>
        LocalTcProcedureCompatibility.Compare("TEST1A","09L",false,[procedure],fixes).Constraints;

    [TestMethod]
    public void SdkDescriptorsAreNormalizedToFeetAndKiasWithoutAssumingUnspecifiedValues()
    {
        Assert.AreEqual(ProcedureLimitKind.At,Alt(1,8000)!.Kind);
        Assert.AreEqual(8000,Alt(1,8000)!.Minimum!.Value,0.001);
        Assert.AreEqual(8000,Alt(1,8000)!.Maximum!.Value,0.001);
        Assert.IsNull(Alt(2,7000)!.Maximum);
        Assert.IsNull(Alt(3,7000)!.Minimum);
        // SDK IN_BETWEEN denotes both boundaries; compare the lower/upper values.
        var window=Alt(4,9000,6000)!;
        Assert.AreEqual(6000,window.Minimum!.Value,0.001);
        Assert.AreEqual(9000,window.Maximum!.Value,0.001);
        Assert.AreEqual(250d,Speed(3,250)!.Maximum!.Value);
        Assert.AreEqual(ProcedureLimitKind.None,Speed(0)!.Kind);
        Assert.IsNull(Speed(0,250)); // ambiguous legacy speed descriptor
        Assert.IsNull(Speed(1,0));
        Assert.IsNull(Speed(4,250));
        Assert.IsNull(Alt(99,8000));
        Assert.IsNull(ProcedureLimit.FromSdk(4,1000,null,true));
        Assert.IsNull(ProcedureLimit.FromSdk(2,double.NaN,null,true));
    }

    [TestMethod]
    public void ChangedOldNewProcedureComparesHeightAndSpeedSeparatelyAndPreservesOFP()
    {
        var proc=Procedure(Leg("FIRST",20,Alt(2,8000),Speed(3,250)),
              Leg("SECOND",21,Alt(3,6000),Speed(2,180)),Leg("THIRD",22,Alt(4,3000,5000),Speed(1,200)));
        var fixes=new[]{Fix("FIRST",20,7500,240),Fix("SECOND",21,6000,160),Fix("THIRD",22,4000,201)};
        var report=Compare(proc,fixes);
        Assert.IsTrue(report.UniquePath);
        Assert.IsFalse(report.AllCompared);
        CollectionAssert.AreEqual(new[]{ProcedureConstraintStatus.Conflict,ProcedureConstraintStatus.Within,
            ProcedureConstraintStatus.Within,ProcedureConstraintStatus.Conflict,
            ProcedureConstraintStatus.Within,ProcedureConstraintStatus.Conflict},
            report.Checks.Select(x=>x.Status).ToArray());
        StringAssert.Contains(report.Message,"FIRST");
        StringAssert.Contains(report.Message,"kt IAS");
        Assert.AreEqual(7500d,fixes[0].PlannedAltitudeFeet!.Value);
    }

    [TestMethod]
    public void FullyMatchedConstraintsAreDifferentFromUnknownOrMissingPlanValues()
    {
        var leg=Leg("FIRST",20,Alt(1,8000),Speed(3,250));
        var report=Compare(Procedure(leg),Fix("FIRST",20,8000,250));
        Assert.IsTrue(report.AllCompared);
        var missing=Compare(Procedure(leg),Fix("FIRST",20,null,null));
        Assert.AreEqual(2,missing.Checks.Count(x=>x.Status==ProcedureConstraintStatus.MissingPlanValue));
        var noEvidence=Compare(Procedure(leg with { AltitudeLimit=null,SpeedLimit=Speed(0) }),Fix("FIRST",20,8000,250));
        Assert.AreEqual(ProcedureConstraintStatus.Unverified,noEvidence.Checks[0].Status);
        Assert.AreEqual(ProcedureConstraintStatus.NotRestricted,noEvidence.Checks[1].Status);
        Assert.IsFalse(noEvidence.AllCompared);
    }

    [TestMethod]
    public void AmbiguousRepeatedFixOrPathCannotAssociateLimits()
    {
        var leg=Leg("FIRST",20,Alt(2,5000),Speed(3,250));
        var repeated=Compare(Procedure(leg,leg with { AltitudeLimit=Alt(2,8000) }),Fix("FIRST",20,6000,220));
        Assert.IsFalse(repeated.UniquePath);
        Assert.AreEqual(0,repeated.Checks.Count);
        var multiple=Procedure(leg) with { Enroute=[new("A",[]),new("B",[])] };
        Assert.IsFalse(Compare(multiple,Fix("FIRST",20,6000,220)).UniquePath);
        var wrongType=Fix("FIRST",20,6000,220) with { PointType="vor" };
        Assert.IsFalse(Compare(Procedure(leg),wrongType).UniquePath);
        Assert.IsFalse(Compare(Procedure(leg with { Latitude=double.NaN }),Fix("FIRST",20,6000,220)).UniquePath);
    }

    [TestMethod]
    public void UnmatchedAndAltitudeTerminatedLegsRemainUnverified()
    {
        var a=Leg("FIRST",20,Alt(2,5000),Speed(0));
        var b=Leg("EXTRA",21,Alt(2,3000),Speed(0));
        var report=Compare(Procedure(a,b),Fix("FIRST",20,6000,220));
        Assert.IsTrue(report.UniquePath);
        Assert.AreEqual(ProcedureConstraintStatus.Unverified,report.Checks[2].Status);
        Assert.IsFalse(report.AllCompared);
        var heading=Compare(Procedure(a with { LegType=19 }),Fix("FIRST",20,6000,220));
        Assert.AreEqual(ProcedureConstraintStatus.Unverified,heading.Checks[0].Status);
    }

    [TestMethod]
    public void ArrivalUsesEnrouteThenCommonThenRunwayOrder()
    {
        var proc=new SimulatorTerminalProcedure("TEST2A",
            [new("09L",[Leg("LAST",22,Alt(1,3000),Speed(3,200))])],
            [new("FIRST",[Leg("FIRST",20,Alt(2,10000),Speed(3,250))])],
            [Leg("MIDDLE",21,Alt(4,5000,7000),Speed(0))]);
        var result=LocalTcProcedureCompatibility.Compare("TEST1A","09L",true,[proc],
            [Fix("FIRST",20,10000,240),Fix("MIDDLE",21,6000,null),Fix("LAST",22,3000,190)]);
        Assert.IsTrue(result.Constraints.AllCompared);
        CollectionAssert.AreEqual(new[]{"FIRST","MIDDLE","LAST"},result.Constraints.Checks
            .Where(x=>x.IsAltitude).Select(x=>x.Fix).ToArray());
    }
}
