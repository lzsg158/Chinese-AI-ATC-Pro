using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class PortedQuickReplyTests
{
    private static Dictionary<string, string?> Ctx(params (string Key, string Value)[] pairs) =>
        pairs.ToDictionary(p => p.Key, p => (string?)p.Value);

    [TestMethod]
    public void Render_Chinese_FillsCallsignAndLabel()
    {
        var engine = new QuickReplyEngine();

        var result = engine.Render("readback_correct", Ctx(("callsign", "国航1234")), "zh");

        Assert.IsNotNull(result);
        Assert.AreEqual("国航1234，复诵正确。", result.Text);
        Assert.AreEqual("复诵正确", result.Label);
        Assert.AreEqual("zh", result.Language);
        Assert.AreEqual(0, result.MissingVariables.Count);
    }

    [TestMethod]
    public void Render_English_SpellsQnhAsRadioWords()
    {
        var engine = new QuickReplyEngine();

        var result = engine.Render("altimeter_set", Ctx(("callsign", "CCA1234"), ("qnh", "1013")), "en");

        Assert.IsNotNull(result);
        Assert.AreEqual("CCA1234, altimeter one zero one tree.", result.Text);
    }

    [TestMethod]
    public void Render_MissingVariable_KeepsBracketPlaceholderAndReportsIt()
    {
        var engine = new QuickReplyEngine();

        var result = engine.Render("freq_change", Ctx(("callsign", "CCA1234")), "en");

        Assert.IsNotNull(result);
        Assert.IsTrue(result.Text.Contains("[freq]", StringComparison.Ordinal), result.Text);
        CollectionAssert.Contains(result.MissingVariables.ToList(), "freq");
    }

    [TestMethod]
    public void AutoMatch_ChineseAcknowledgement_UsesChineseTemplate()
    {
        var engine = new QuickReplyEngine();

        var result = engine.AutoMatch(
            "国航1234 复诵", "ZBAA Tower", Ctx(("callsign", "国航1234")));

        Assert.IsNotNull(result);
        Assert.AreEqual("readback_correct", result.TemplateId);
        Assert.AreEqual("国航1234，复诵正确。", result.Text);
    }

    [TestMethod]
    public void AutoMatch_OnlyCoversAcknowledgementCategory()
    {
        var engine = new QuickReplyEngine();

        var result = engine.AutoMatch("塔台，可以起飞了吗", "Tower", Ctx(("callsign", "CCA1234")));

        Assert.IsNull(result);
    }

    [TestMethod]
    public void TemplatesForRole_FiltersByControllerRole()
    {
        var engine = new QuickReplyEngine();

        var tower = engine.TemplatesForRole("ZBAA Tower");
        var ground = engine.TemplatesForRole("ZBAA Ground");

        Assert.IsTrue(tower.Any(t => t.Id == "cleared_takeoff"));
        Assert.IsFalse(ground.Any(t => t.Id == "cleared_takeoff"));
        Assert.IsTrue(ground.Any(t => t.Id == "taxi_hold_short"));
        Assert.IsFalse(tower.Any(t => t.Id == "taxi_hold_short"));
    }

    [TestMethod]
    public void ExtractWind_ReadsMetarGroup()
    {
        Assert.AreEqual("310 at 08", QuickReplyEngine.ExtractWind("ZSPD 31008KT 9999 Q1024"));
        Assert.IsNull(QuickReplyEngine.ExtractWind("ZSPD 9999 Q1024"));
        Assert.IsNull(QuickReplyEngine.ExtractWind(null));
    }

    [TestMethod]
    public void AutoMatch_RoleMismatch_ReturnsNull()
    {
        const string json = """
        {
          "templates": [
            { "id": "ack", "label": "Ack", "category": "acknowledgement",
              "roles": ["Tower"], "triggers_zh": ["复诵"],
              "template_zh": "{callsign}，复诵正确。", "template_en": "{callsign}, readback correct." }
          ],
          "categories": {}
        }
        """;
        var engine = new QuickReplyEngine(json);

        Assert.IsNull(engine.AutoMatch("复诵", "Ground", Ctx(("callsign", "CCA1234"))));
        Assert.IsNotNull(engine.AutoMatch("复诵", "Tower", Ctx(("callsign", "CCA1234"))));
    }

    [TestMethod]
    public void NormalizeLanguage_And_QnhWords_CoverEdgeCases()
    {
        Assert.AreEqual("zh", QuickReplyEngine.NormalizeLanguage("zh-CN"));
        Assert.AreEqual("ja", QuickReplyEngine.NormalizeLanguage("ja-JP"));
        Assert.AreEqual("en", QuickReplyEngine.NormalizeLanguage(null));
        Assert.AreEqual("one zero one eight", QuickReplyEngine.FormatQnhRadioWords("1018"));
        Assert.AreEqual("", QuickReplyEngine.FormatQnhRadioWords(""));
    }
}
