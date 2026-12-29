using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class DestinationNationalCoverageTests
{
    [TestMethod]
    public void NationalLibraryCoversEveryCatalogAirportWithoutInventedLandmarks()
    {
        var catalog = LoadCatalog();
        var library = DestinationIntroductionLibrary.CreateNational(catalog);
        Assert.AreEqual(catalog.AirportRecords.Count, library.Scripts.Count);
        Assert.IsTrue(library.Scripts.All(script =>
            script.AirportRecordId.Length > 0
            && script.DestinationIcao.Length == 0
            && script.AirportName.Length > 0
            && script.CityName.Length > 0
            && script.Landmarks.Count == 0
            && script.ChineseText.Contains(script.CityName, StringComparison.Ordinal)
            && script.EnglishText.StartsWith("Ladies and gentlemen", StringComparison.Ordinal)));
        foreach (var airport in catalog.AirportRecords)
        {
            Assert.IsTrue(library.TryGet(null, airport.Id, out var script), airport.Id);
            Assert.AreEqual(airport.Id, script.AirportRecordId);
            Assert.AreEqual(airport.AirportName, script.AirportName);
        }
    }

    [TestMethod]
    public void ServiceQueuesNationalScriptByAirportRecordWhenIcaoIsMissing()
    {
        var audio = new GlobalAudioManager();
        using var service = new DestinationIntroductionService(
            audio, DestinationIntroductionLibrary.CreateNational(LoadCatalog()));
        var queued = service.Sync(
            FlightPhase.Descent, null, AtcPhraseologyLanguage.Chinese, "CN-APT-0001");
        Assert.AreEqual(DestinationIntroductionStatus.Queued, queued.Status);
        Assert.AreEqual("CN-APT-0001", queued.AirportRecordId);
        var started = audio.TryStartNext();
        Assert.AreEqual(AudioPlaybackOperationStatus.Started, started.Status);
        StringAssert.Contains(started.Request!.Text, "阆中古城机场");
        Assert.AreEqual("CN-APT-0001", service.Snapshot().AirportRecordId);
        Assert.AreEqual("阆中古城机场", service.Snapshot().AirportName);
        Assert.AreEqual(0, service.Snapshot().Landmarks.Count);
    }

    [TestMethod]
    public void ChangingAirportRecordCancelsOldNationalCopy()
    {
        var audio = new GlobalAudioManager();
        using var service = new DestinationIntroductionService(
            audio, DestinationIntroductionLibrary.CreateNational(LoadCatalog()));
        Assert.AreEqual(DestinationIntroductionStatus.Queued,
            service.Sync(FlightPhase.Descent, null, AtcPhraseologyLanguage.Chinese, "CN-APT-0001").Status);
        var changed = service.Sync(
            FlightPhase.Descent, null, AtcPhraseologyLanguage.Chinese, "CN-APT-0002");
        Assert.AreEqual(DestinationIntroductionStatus.Queued, changed.Status);
        Assert.AreEqual(1, audio.PendingCount);
        var started = audio.TryStartNext();
        Assert.IsTrue(started.Request!.Text.Contains(
            LoadCatalog().AirportRecords.Single(a => a.Id == "CN-APT-0002").AirportName,
            StringComparison.Ordinal));
    }

    [TestMethod]
    public void MissingBothIcaoAndRecordIsDestinationUnknown()
    {
        var audio = new GlobalAudioManager();
        using var service = new DestinationIntroductionService(
            audio, DestinationIntroductionLibrary.CreateNational(LoadCatalog()));
        Assert.AreEqual(DestinationIntroductionStatus.DestinationUnknown,
            service.Sync(FlightPhase.Descent, null).Status);
        Assert.AreEqual(DestinationIntroductionStatus.CopyUnavailable,
            service.Sync(FlightPhase.Descent, null, AtcPhraseologyLanguage.Chinese, "CN-APT-9999").Status);
    }

    private static AirportCatalog LoadCatalog() =>
        AirportCatalogJson.Deserialize(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "data", "airport-catalog.json")));
}
