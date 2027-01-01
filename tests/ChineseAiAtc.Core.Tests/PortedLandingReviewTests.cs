using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class PortedLandingReviewTests
{
    [DataTestMethod]
    [DataRow(1.0, "S")]
    [DataRow(1.19, "S")]
    [DataRow(1.2, "A")]
    [DataRow(1.5, "B")]
    [DataRow(1.8, "C")]
    [DataRow(2.2, "D")]
    [DataRow(2.8, "F")]
    public void Rate_UsesGForceThresholds(double gForce, string expectedGrade)
    {
        Assert.AreEqual(expectedGrade, LandingReviewService.Rate(gForce).Grade);
    }

    [TestMethod]
    public void DetectIssues_ReportsAllProblems()
    {
        var landing = new LandingCapture
        {
            GForce = 2.1, Bounces = 2, TouchdownSpeedKnots = 160,
            HeadingStabilityDegrees = 6, Flaps = 0.3
        };

        IReadOnlyList<string> issues = LandingReviewService.DetectIssues(landing);

        Assert.AreEqual(5, issues.Count);
        Assert.IsTrue(issues.Any(i => i.Contains("过载")), string.Join(";", issues));
        Assert.IsTrue(issues.Any(i => i.Contains("弹跳 2 次")), string.Join(";", issues));
        Assert.IsTrue(issues.Any(i => i.Contains("160")), string.Join(";", issues));
        Assert.IsTrue(issues.Any(i => i.Contains("航向")), string.Join(";", issues));
        Assert.IsTrue(issues.Any(i => i.Contains("襟翼")), string.Join(";", issues));
    }

    [TestMethod]
    public void DetectIssues_CleanLanding_ReturnsSuspiciouslySmooth()
    {
        var landing = new LandingCapture
        {
            GForce = 1.1, Bounces = 0, TouchdownSpeedKnots = 120,
            HeadingStabilityDegrees = 1.5, Flaps = 1.0
        };

        IReadOnlyList<string> issues = LandingReviewService.DetectIssues(landing);

        Assert.AreEqual(1, issues.Count);
        Assert.IsTrue(issues[0].Contains("未发现重大问题"), issues[0]);
    }

    [TestMethod]
    public void QuickReview_UsesGradeAndMentionsBounces()
    {
        var service = new LandingReviewService(new Random(1));
        var landing = new LandingCapture
        {
            GForce = 1.1, Bounces = 2, TouchdownSpeedKnots = 120,
            HeadingStabilityDegrees = 1.5, Flaps = 1.0
        };

        LandingReview review = service.GenerateQuickReview(landing);

        Assert.AreEqual("S", review.Score);
        Assert.AreEqual("黄油着陆", review.GradeDescription);
        Assert.IsTrue(review.Comment.Contains("弹跳"), review.Comment);
        Assert.AreEqual(2, review.Bounces);
        Assert.AreEqual(1.1, review.GForce);
        Assert.AreEqual(1, review.Issues.Count);
    }

    [TestMethod]
    public void QuickReview_GradeFFallsBackToCrashComments()
    {
        var service = new LandingReviewService(new Random(2));
        LandingReview review = service.GenerateQuickReview(new LandingCapture
        {
            GForce = 3.0, Bounces = 1, TouchdownSpeedKnots = 170,
            HeadingStabilityDegrees = 8, Flaps = 0.2
        });

        Assert.AreEqual("F", review.Score);
        Assert.AreEqual("砸机", review.GradeDescription);
        Assert.IsFalse(string.IsNullOrWhiteSpace(review.Comment));
        Assert.AreEqual(5, review.Issues.Count);
    }
}
