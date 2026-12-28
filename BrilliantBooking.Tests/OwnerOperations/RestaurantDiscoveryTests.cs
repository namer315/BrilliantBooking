using System.Collections;
using System.Reflection;
using Business;
using Data.DAO;
using Data.Search;
using Data.VO.Location;
using Data.VO.Restaurant;
using BrilliantBooking.Components.Pages;
using CommonData.Session;

namespace BrilliantBooking.Tests.OwnerOperations;

public sealed class RestaurantDiscoveryTests
{
    [Fact]
    public void SQLServerConnection_WithConfiguredCredentials_UsesSQLAuthentication()
    {
        var connection = new Connection
        {
            Server = "sql.example.com,1433",
            DataBaseName = "BrilliantBooking",
            User = "sa",
            Password = "test-password"
        };

        string connectionString = connection.BuildConnectionString();

        Assert.Contains("User Id=sa", connectionString);
        Assert.Contains("Password=test-password", connectionString);
        Assert.DoesNotContain("Integrated Security=True", connectionString);
    }

    [Fact]
    public void ExplorePages_ArePublicAndPrerendered()
    {
        string listPageSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "BrilliantBooking",
                "Components",
                "Pages",
                "PageExploreList.razor"));
        string listCodeSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "BrilliantBooking",
                "Components",
                "Pages",
                "PageExploreList.razor.cs"));
        string detailPageSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "BrilliantBooking",
                "Components",
                "Pages",
                "PageExplore.razor"));

        Assert.Contains(
            "@rendermode @(new InteractiveServerRenderMode(true))",
            listPageSource);
        Assert.Contains("[RouteAccess]", listCodeSource);
        Assert.DoesNotContain("[RouteAccess(", listCodeSource);
        Assert.Contains(
            "@rendermode @(new InteractiveServerRenderMode(true))",
            detailPageSource);

        Assert.Contains("RendererInfo.IsInteractive", listCodeSource);
        Assert.Contains(
            "GetAvailableStartTimesForRestaurants",
            listCodeSource);
        Assert.DoesNotContain("Task.WhenAll", listCodeSource);
        Assert.DoesNotContain(
            "LoadRestaurantAvailabilityAsync",
            listCodeSource);
        Assert.DoesNotContain(
            "GetAvailableStartTimesForRestaurant(",
            listCodeSource);
        Assert.Contains("Restaurant discovery is temporarily unavailable.", listCodeSource);

        string pageBaseSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "BrilliantBooking",
                "Components",
                "Pages",
                "PageBase.razor.cs"));
        Assert.Contains("!RendererInfo.IsInteractive", pageBaseSource);
    }

    [Fact]
    public void RestaurantSH_SearchFiltersPaginationAndChangeCallback_CaptureDiscoveryCriteria()
    {
        var city = new CityVO { Id = Guid.NewGuid(), Name = "Cape Town" };
        var cuisine = new CuisineVO { Id = Guid.NewGuid(), Name = "Seafood" };
        var owner = new RestaurantOwnerVO { Id = Guid.NewGuid(), Name = "Owner A" };
        var callbackCount = 0;
        var search = new RestaurantSH
        {
            Text = "waterfront",
            Price = "$$$",
            City = city,
            Cuisine = cuisine,
            Owner = owner,
            PageNumber = 3,
            PageSize = 12,
            OnChange = () => callbackCount++
        };

        Assert.Equal("waterfront", search.Text);
        Assert.Equal("$$$", search.Price);
        Assert.Same(city, search.City);
        Assert.Same(cuisine, search.Cuisine);
        Assert.Same(owner, search.Owner);
        Assert.Equal(3, search.PageNumber);
        Assert.Equal(12, search.PageSize);
        Assert.Equal(24, search.Offset);

        search.OnChange();
        Assert.Equal(1, callbackCount);
    }

    [Fact]
    public void RestaurantSH_DefaultPageAndSortingState_AreStable()
    {
        var search = new RestaurantSH();

        Assert.Equal(1, search.PageNumber);
        Assert.Equal(10, search.PageSize);
        Assert.Equal(0, search.Offset);
        Assert.Equal(0, search.TotalRecords);
        Assert.Equal(0, search.PageCount);
    }

    [Fact]
    public void PageExploreList_LoadMoreAndCancellationState_PreventStaleUpdates()
    {
        string source = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "BrilliantBooking",
                "Components",
                "Pages",
                "PageExploreList.razor.cs"));

        Assert.Contains("if (_isSearching || Search.PageNumber >= Search.PageCount)", source);
        Assert.Contains("Search.PageNumber++;", source);
        Assert.Contains("dgSearch(append: true)", source);
        Assert.Contains("if (!combined.Any(existing => existing.Id == restaurant.Id))", source);
        Assert.Contains("_searchCts?.Cancel();", source);
        Assert.Contains("_searchCts?.Dispose();", source);
        Assert.Contains("_availabilityCts?.Cancel();", source);
        Assert.Contains("searchVersion != _searchVersion", source);
        Assert.Contains("availabilityVersion != _availabilityVersion", source);
        Assert.Contains("ThrowIfCancellationRequested()", source);
    }

    [Fact]
    public void PageExploreList_RestaurantCard_ShowsAvailabilityBeforeLocation()
    {
        string source = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "BrilliantBooking",
                "Components",
                "Pages",
                "PageExploreList.razor"));

        int availabilityIndex = source.IndexOf(
            "<div class=\"tr-times\">",
            StringComparison.Ordinal);
        int locationIndex = source.IndexOf(
            "<div class=\"tr-facts\">",
            StringComparison.Ordinal);

        Assert.True(availabilityIndex >= 0);
        Assert.True(locationIndex > availabilityIndex);
    }

    [Fact]
    public async Task RestaurantBE_GetRestaurantLsitBy_MapsConcreteRawRowsAndOwner()
    {
        var restaurantId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var search = new RestaurantSH();
        var dao = new RecordingRestaurantDao
        {
            RawRows = new ArrayList
            {
                new object[]
                {
                    restaurantId, "Venue A", "Camps Bay", "88 Victoria Rd",
                    "Chef's Table", "Omakase", "Underground parking", (short)4,
                    ownerId, "Owner A"
                }
            }
        };
        var photoDao = new RecordingRestaurantPhotoDao();
        var sut = new RestaurantBE(dao, photoDao);

        IList<RestaurantVO> restaurants = await sut.GetRestaurantLsitBy(search);

        var restaurant = Assert.Single(restaurants);
        Assert.Equal(restaurantId, restaurant.Id);
        Assert.Equal("Venue A", restaurant.Name);
        Assert.Equal("Camps Bay", restaurant.Location);
        Assert.Equal("88 Victoria Rd", restaurant.Address);
        Assert.Equal("Chef's Table", restaurant.Badge);
        Assert.Equal("Omakase", restaurant.Description);
        Assert.Equal("Underground parking", restaurant.Parking);
        Assert.Equal((short)4, restaurant.PriceLevel);
        Assert.NotNull(restaurant.Owner);
        Assert.Equal(ownerId, restaurant.Owner.Id);
        Assert.Equal("Owner A", restaurant.Owner.Name);
        Assert.Same(search, dao.CapturedSearch);
        Assert.Equal(1, photoDao.CallCount);
    }

    [Fact]
    public async Task RestaurantBE_GetRestaurantLsitBy_RowWithNullOwner_IsStillARealListing()
    {
        var dao = new RecordingRestaurantDao
        {
            RawRows = new ArrayList
            {
                new object[]
                {
                    Guid.NewGuid(), "Venue A", "Camps Bay", "88 Victoria Rd",
                    "Badge", "Description", "Parking", (short)3,
                    null!, null!
                }
            }
        };
        var sut = new RestaurantBE(dao, new RecordingRestaurantPhotoDao());

        IList<RestaurantVO> restaurants = await sut.GetRestaurantLsitBy(new RestaurantSH());

        var restaurant = Assert.Single(restaurants);
        Assert.Null(restaurant.Owner);
    }

    [Fact]
    public async Task RestaurantBE_GetRestaurantLsitBy_ExistingEntityRowsRemainMappedWithoutReconstruction()
    {
        var restaurantId = Guid.NewGuid();
        var entity = new RestaurantVO
        {
            Id = restaurantId,
            Name = "Entity Venue",
            Location = "Sea Point",
            Address = "1 Beach Road"
        };
        var dao = new RecordingRestaurantDao
        {
            RawRows = new ArrayList { entity }
        };
        var photoDao = new RecordingRestaurantPhotoDao();
        var sut = new RestaurantBE(dao, photoDao);

        IList<RestaurantVO> restaurants =
            await sut.GetRestaurantLsitBy(new RestaurantSH());

        var returned = Assert.Single(restaurants);
        Assert.Same(entity, returned);
        Assert.Equal("Entity Venue", returned.Name);
        Assert.Equal(1, photoDao.BulkCallCount);
        Assert.Equal(0, photoDao.PerRestaurantCallCount);
    }

    [Fact]
    public void RestaurantDAOQueryContract_TextCityCuisineOwnerFiltersRemainParameterized()
    {
        string source = File.ReadAllText(
            Path.Combine(FindRepositoryRoot(), "Data", "DAO", "RestaurantDAO.cs"));

        Assert.Contains("SELECT restaurant", source);
        Assert.Contains("search.Owner != null", source);
        Assert.Contains("owner.Id = :ownerId", source);
        Assert.Contains("search.City  is not null", source);
        Assert.Contains("city.Id = :cityId", source);
        Assert.Contains("!string.IsNullOrEmpty(search.Text)", source);
        Assert.Contains("restaurant.Name like :text", source);
        Assert.Contains("$\"%{search.Text}%\"", source);
        Assert.Contains("search.Cuisine is not null", source);
        Assert.Contains("cuisine.Id = :cuisineId", source);
        Assert.Contains("ORDER BY restaurant.Name", source);
        Assert.Contains(
            "ORDER BY restaurant.Rating DESC, restaurant.Name, restaurant.Id",
            source);
        Assert.Contains(
            "ORDER BY restaurant.PriceLevel, restaurant.Name, restaurant.Id",
            source);
        Assert.Contains("search.Sort switch", source);
    }

    [Fact]
    public void FdmContracts_ExposeBatchAvailabilityAndCancellationSearchApis()
    {
        string restaurantFdmSource = File.ReadAllText(
            Path.Combine(FindRepositoryRoot(), "FDM", "RestaurantFDM.cs"));
        string bookingFdmSource = File.ReadAllText(
            Path.Combine(FindRepositoryRoot(), "FDM", "BookingFDM.cs"));

        Assert.Contains(
            "GetRestaurantLsitBy(",
            restaurantFdmSource);
        Assert.Contains("CancellationToken cancellationToken", restaurantFdmSource);
        Assert.Contains(
            "GetAvailableStartTimesForRestaurants",
            bookingFdmSource);
        Assert.Contains(
            "GetAvailableStartTimesForRestaurant",
            bookingFdmSource);
    }

    [Fact]
    public void RestaurantLoadingProfiles_LoadOnlyTheCollectionsRequiredByEachPage()
    {
        string restaurantDaoSource = File.ReadAllText(
            Path.Combine(FindRepositoryRoot(), "Data", "DAO", "RestaurantDAO.cs"));
        string detailPageSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "BrilliantBooking",
                "Components",
                "Pages",
                "PageExplore.razor.cs"));
        string listPageCodeSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "BrilliantBooking",
                "Components",
                "Pages",
                "PageExploreList.razor.cs"));
        string availabilitySource = File.ReadAllText(
            Path.Combine(FindRepositoryRoot(), "Business", "BookingBE.cs"));

        Assert.DoesNotContain(
            "await InitializeForBookingAsync(restaurant);",
            restaurantDaoSource.Substring(
                restaurantDaoSource.IndexOf("public virtual async Task<IList> GetRestaurantListBy", StringComparison.Ordinal)));
        Assert.Contains("GetRestaurantForDisplayBy(id.Value)", detailPageSource);
        Assert.Contains("NHibernateUtil.InitializeAsync(restaurant.CuisineList)", restaurantDaoSource);
        Assert.Contains("NHibernateUtil.InitializeAsync(restaurant.PhotoList)", restaurantDaoSource);
        Assert.Contains("NHibernateUtil.InitializeAsync(restaurant.ReviewList)", restaurantDaoSource);
        Assert.Contains("GetAvailableStartTimesForRestaurants", availabilitySource);
        Assert.Contains("GetRestaurantsForAvailabilityBy", availabilitySource);
        Assert.Contains("GetBookingAvailabilityBy", availabilitySource);
        Assert.DoesNotContain("GetRestaurantForAvailabilityBy(restaurantId)", availabilitySource);
        Assert.Contains("NHibernateUtil.InitializeAsync(restaurant.OpeningHourList)", restaurantDaoSource);
        Assert.Contains("NHibernateUtil.InitializeAsync(floor.TableList)", restaurantDaoSource);
        Assert.Contains("/api/restaurants/photos/", detailPageSource);
        Assert.Contains("/api/restaurants/photos/", listPageCodeSource);
    }

    [Fact]
    public async Task PageExploreList_SetCuisine_AllPlaceholderClearsCuisineAndSearches()
    {
        var sut = new PageExploreList();
        typeof(PageExploreList)
            .GetField("CuisineList", BindingFlags.Instance | BindingFlags.Public)!
            .SetValue(sut, new List<CuisineVO>
            {
                new CuisineVO { Id = Guid.Empty, Name = "All" }
            });
        typeof(PageExploreList)
            .GetField("Search", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(sut, new RestaurantSH());

        var setCuisine = typeof(PageExploreList)
            .GetMethod("SetCuisine", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var task = Assert.IsAssignableFrom<Task>(setCuisine.Invoke(sut,
            new object[] { new CuisineVO { Id = Guid.Empty, Name = "All" } })!);
        await task;

        var search = Assert.IsType<RestaurantSH>(typeof(PageExploreList)
            .GetField("Search", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(sut));
        Assert.Null(search.Cuisine);
    }

    [Fact]
    public void PageExploreList_Reset_ClearsTextAndAllowsAllVenueSearch()
    {
        string source = File.ReadAllText(
            Path.Combine(FindRepositoryRoot(),
                "BrilliantBooking", "Components", "Pages", "PageExploreList.razor.cs"));

        Assert.Contains("Search.Text = string.Empty;", source);
        Assert.Contains("await dgSearch();", source);
        Assert.Contains("Search.LocationText = string.Empty;", source);
        Assert.Contains("Search.City = null;", source);
        Assert.Contains("WaitAsync(TimeSpan.FromSeconds(5))", source);

        string pickerSource = File.ReadAllText(
            Path.Combine(FindRepositoryRoot(),
                "BrilliantBooking", "Components", "Dialog", "LocationPickerDialog.razor"));
        Assert.Contains("All locations", pickerSource);
        Assert.Contains("@onclick=\"ClearRegion\"", pickerSource);
    }

    [Fact]
    public void PageExploreList_SlideshowHelpers_NoPhotosAndMultiplePhotos_HaveSafeOutputs()
    {
        var getPhotos = typeof(PageExploreList)
            .GetMethod("GetPhotos", BindingFlags.Static | BindingFlags.NonPublic)!;
        var getCss = typeof(PageExploreList)
            .GetMethod("GetSlideshowCss", BindingFlags.Static | BindingFlags.NonPublic)!;
        var getStyle = typeof(PageExploreList)
            .GetMethod("GetSlideStyle", BindingFlags.Static | BindingFlags.NonPublic)!;
        var restaurant = new RestaurantVO();
        restaurant.PhotoList.Add(new RestaurantPhotoVO { Photo = Array.Empty<byte>() });

        var photos = Assert.IsType<List<string>>(getPhotos.Invoke(null, new object[] { restaurant }));
        Assert.Empty(photos);
        Assert.Equal(string.Empty, Assert.IsType<string>(getCss.Invoke(null,
            new object[] { 2, 1 })!));
        Assert.Contains("@keyframes sf-3-0", Assert.IsType<string>(getCss.Invoke(null,
            new object[] { 3, 2 })!));
        Assert.Contains("animation-delay: 510ms", Assert.IsType<string>(getStyle.Invoke(null,
            new object[] { 3, 1, 2 })!));
    }

    private sealed class RecordingRestaurantDao : RestaurantDAO
    {
        public IList RawRows { get; set; } = new ArrayList();
        public RestaurantSH? CapturedSearch { get; private set; }

        public override Task<IList> GetRestaurantListBy(RestaurantSH search)
        {
            CapturedSearch = search;
            return Task.FromResult(RawRows);
        }
    }

    private sealed class RecordingRestaurantPhotoDao : RestaurantPhotoDAO
    {
        public int CallCount => PerRestaurantCallCount + BulkCallCount;
        public int PerRestaurantCallCount { get; private set; }
        public int BulkCallCount { get; private set; }

        public override Task<IList> GetRestaurantPhotos(RestaurantVO restaurant)
        {
            PerRestaurantCallCount++;
            return Task.FromResult<IList>(new ArrayList());
        }

        public override Task<IList> GetRestaurantPhotos(IList<RestaurantVO> restaurants)
        {
            BulkCallCount++;
            return Task.FromResult<IList>(new ArrayList());
        }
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
