using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostLoginGateTests
{
    [TestMethod]
    public void NoLocalSession_NeverEntersMainWindow()
    {
        var authorized = new HostCloudAuthorizationResult(
            HostCloudAuthorizationStatus.Authorized, "ok");
        Assert.IsFalse(HostLoginGate.MayEnterMainWindow(false, authorized));
    }

    [TestMethod]
    public void DeniedOrUnavailableAuthorization_BlocksEntry()
    {
        foreach (var status in new[]
                 {
                     HostCloudAuthorizationStatus.Denied,
                     HostCloudAuthorizationStatus.Unavailable
                 })
        {
            Assert.IsFalse(HostLoginGate.MayEnterMainWindow(
                true, new HostCloudAuthorizationResult(status, "no")));
        }
    }

    [TestMethod]
    public async Task OfflineAuthorization_IsHonestlyNotConfigured()
    {
        var service = new HostOfflineCloudAuthorizationService();
        Assert.IsFalse(service.IsConfigured);
        var result = await service.CheckAsync("pilot01");
        Assert.AreEqual(HostCloudAuthorizationStatus.NotConfigured, result.Status);
        StringAssert.Contains(result.Message, "未接通");
        // Local login remains the gate until a server is wired.
        Assert.IsTrue(HostLoginGate.MayEnterMainWindow(true, result));
    }

    [TestMethod]
    public void RememberLogin_OnlyInHomePolicy()
    {
        Assert.IsTrue(HostLoginGate.MayRememberLogin(HostSessionPolicy.Home));
        Assert.IsFalse(HostLoginGate.MayRememberLogin(HostSessionPolicy.InternetCafe));
        Assert.IsFalse(HostLoginGate.MayRememberLogin(HostSessionPolicy.Invalid));
        Assert.IsFalse(HostLoginGate.MayRememberLogin((HostSessionPolicy)999));
    }
}
