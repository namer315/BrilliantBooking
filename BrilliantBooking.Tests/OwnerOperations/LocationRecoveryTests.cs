namespace BrilliantBooking.Tests.OwnerOperations;

public sealed class LocationRecoveryTests
{
    [Fact]
    public void PageInitializationAndSiteService_NoAutomaticGeolocation_UsesExplicitButtonOnly()
    {
        string exploreSource = File.ReadAllText(
            Path.Combine(FindRepositoryRoot(),
                "BrilliantBooking", "Components", "Pages", "PageExploreList.razor.cs"));
        string serviceSource = File.ReadAllText(
            Path.Combine(FindRepositoryRoot(),
                "BrilliantBooking", "Services", "SiteService.cs"));

        Assert.DoesNotContain("LocateMeAsync(true)", exploreSource);
        Assert.DoesNotContain("SiteHelper.GetCity(_js", serviceSource);
    }

    [Fact]
    public void LocateMeAsync_FailureSetsUnavailableStatusAndRetryUsesManualLocator()
    {
        string source = File.ReadAllText(
            Path.Combine(FindRepositoryRoot(),
                "BrilliantBooking", "Components", "Pages", "PageExploreList.razor.cs"));

        Assert.Contains("catch (JSException ex)", source);
        Assert.Contains("LocationStatus = \"Unable to detect your location.\";", source);
        Assert.Contains("finally", source);
        Assert.Contains("IsLocating = false;", source);
        Assert.Contains("@onclick=\"() => LocateMeAsync(false)\"", File.ReadAllText(
            Path.Combine(FindRepositoryRoot(),
                "BrilliantBooking", "Components", "Pages", "PageExploreList.razor")));
    }

    [Fact]
    public void LocateMeAsync_FallbackStatus_UsesIPLocationMessage()
    {
        string source = File.ReadAllText(
            Path.Combine(FindRepositoryRoot(),
                "BrilliantBooking", "Components", "Pages", "PageExploreList.razor.cs"));

        Assert.Contains("Approximate location via IP network.", source);
        Assert.Contains("GeoLocation.IsFallback", source);
        Assert.Contains("GeoLocation.Address = await JS.GetAddressAsync", source);
        Assert.Contains("Exact location located.", source);
    }

    [Fact]
    public void LocationPickerManualAction_UsesLocationHelperAndUpdatesSiteService()
    {
        string source = File.ReadAllText(
            Path.Combine(FindRepositoryRoot(),
                "BrilliantBooking", "Components", "Dialog", "LocationPickerDialog.razor.cs"));

        Assert.Contains("CityVO city = await SiteHelper.GetCity(JS);", source);
        Assert.Contains("SiteService.SetCity(city);", source);
        Assert.Contains("catch (Exception ex)", source);
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "BrilliantBooking.slnx")))
                return directory.FullName;
            directory = directory.Parent;
        }
        throw new DirectoryNotFoundException("Repository root containing BrilliantBooking.slnx was not found.");
    }
}
