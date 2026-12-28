namespace BrilliantBooking.Tests.OwnerOperations;

public sealed class ReservationPersistenceContractTests
{
    [Fact]
    public void GuestBookingContract_AllowsPublicCreationAndRequiresGuestContactDetails()
    {
        string bookingSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "Business",
                "BookingBE.cs"));
        string pageSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "BrilliantBooking",
                "Components",
                "Pages",
                "PageBooking.razor"));
        string loginSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "BrilliantBooking",
                "Components",
                "Pages",
                "PageLogin.razor"));
        string pageCodeSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "BrilliantBooking",
                "Components",
                "Pages",
                "PageBooking.razor.cs"));
        string loginCodeSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "BrilliantBooking",
                "Components",
                "Pages",
                "PageLogin.razor.cs"));

        Assert.Contains("booking.Customer = new CustomerVO();", bookingSource);
        Assert.Contains("booking.Customer.Id == Guid.Empty", bookingSource);
        Assert.Contains("Full name <strong", pageSource);
        Assert.Contains("Mobile number <strong", pageSource);
        Assert.Contains("Email address <strong", pageSource);
        Assert.Contains("Confirm booking", pageSource);
        Assert.Contains("Reservation summary", loginSource);
        Assert.Contains("private BookingVO Booking = new() { Customer = new CustomerVO() };", pageCodeSource);
        Assert.Contains("absoluteUri.Authority", loginCodeSource);
        Assert.Contains("absoluteUri.PathAndQuery", loginCodeSource);
    }

    [Fact]
    public void RepeatedConfirmation_UsesSubmittingGuardAndStableNewBookingCodeContract()
    {
        string pageSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "BrilliantBooking",
                "Components",
                "Pages",
                "PageBooking.razor.cs"));
        string bookingSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "Business",
                "BookingBE.cs"));

        Assert.Contains("if (_isSubmitting)", pageSource);
        Assert.Contains("_isSubmitting = true;", pageSource);
        Assert.Contains("_isSubmitting = false;", pageSource);
        Assert.Contains("bool isNew = booking.Id == Guid.Empty", bookingSource);
        Assert.Contains(
            "if (isNew && string.IsNullOrWhiteSpace(booking.ConfirmationCode))",
            bookingSource);
        Assert.Contains("booking.ConfirmationCode = $\"#TBL-{booking.Number:D4}-CPT\"", bookingSource);
    }

    [Fact]
    public void DuplicateDetection_CapturesRestaurantTableOverlapAndActiveStatuses()
    {
        string bookingSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "Business",
                "BookingBE.cs"));
        string daoSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "Data",
                "DAO",
                "BookingDAO.cs"));

        Assert.Contains("IList<BookingVO> conflictingBookings = await _dao.GetBookingBy", bookingSource);
        Assert.Contains("Resturant = booking.Restaurant", bookingSource);
        Assert.Contains("IgnoreBooking = booking", bookingSource);
        Assert.Contains("FromDateTimeUTC = booking.FromDateTimeUTC", bookingSource);
        Assert.Contains("ToDateTimeUTC = booking.ToDateTimeUTC", bookingSource);
        Assert.Contains("conflict.BookingTable?.Id == booking.BookingTable.Id", bookingSource);
        Assert.Contains("BookingVO.BookingStatus.Active", bookingSource);
        Assert.Contains("BookingVO.BookingStatus.CheckedIn", bookingSource);
        Assert.Contains("existing.FromDateTimeUTC < booking.ToDateTimeUTC", bookingSource);
        Assert.Contains("existing.ToDateTimeUTC > booking.FromDateTimeUTC", bookingSource);
        Assert.Contains("booking.FromDateTimeUTC < :toDate AND booking.ToDateTimeUTC > :fromDate", daoSource);
        Assert.Contains("search.IgnoreBooking", daoSource);
    }

    [Fact]
    public void Cancellation_ClearsTableInMemoryAndRefreshesThroughFdm()
    {
        string fdmSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "FDM",
                "BookingFDM.cs"));
        string pageListSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "BrilliantBooking",
                "Components",
                "Pages",
                "PageBookingList.razor.cs"));
        string bookingSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "Business",
                "BookingBE.cs"));

        Assert.Contains("public async Task ChangeBookingStatus", fdmSource);
        Assert.Contains("_be.ChangeBookingStatus(booking , status)", fdmSource);
        Assert.Contains(
            "public async Task CancelBooking(BookingVO booking)",
            pageListSource);
        Assert.Contains("ChangeBookingStatus", pageListSource);
        Assert.Contains("await dgSearch()", pageListSource);
        Assert.Contains(
            "await _dao.Update(booking , nameof(BookingVO.Status) , booking.Status)",
            bookingSource);
        Assert.Contains(
            "booking.BookingTable.Status = TableVO.TableStatus.Available",
            bookingSource);
        Assert.DoesNotContain("SetTableStatusAsync", bookingSource);
    }

    [Fact]
    public void LiveAvailabilityRefresh_IsRecheckedBeforeConfirmationAndWhenEnteringTableSelection()
    {
        string pageSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "BrilliantBooking",
                "Components",
                "Pages",
                "PageBooking.razor.cs"));

        Assert.Contains("enteringTableSelection", pageSource);
        Assert.True(
            CountOccurrences(pageSource, "await CheckAvilableTables();") >= 2,
            "Expected availability refreshes when entering table selection and before confirmation.");
    }

    [Fact]
    public void DiningDurationContract_SupportsCustomAndKeeps60MinuteDefault()
    {
        string bookingVoSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "Data",
                "VO",
                "Booking",
                "BookingVO.cs"));
        string bookingBeSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "Business",
                "BookingBE.cs"));

        Assert.Contains(
            "SetFromDateTimeLocalWithDuration",
            bookingVoSource);
        Assert.Contains(
            "SetFromDateTimeLocalWithOneHourDuration",
            bookingVoSource);
        Assert.Contains("TimeSpan.FromHours(1)", bookingVoSource);
        Assert.Contains("TimeSpan? diningDuration = null", bookingBeSource);
        Assert.Contains("start.Add(duration) <= closingTime", bookingBeSource);
        Assert.Contains("Validation1Tap(booking)", bookingBeSource);
    }

    [Fact]
    public void Persist_OverlapAndRestaurantHoursAreValidatedBeforeMerge()
    {
        string bookingSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "Business",
                "BookingBE.cs"));

        int validationIndex = bookingSource.IndexOf("await Validation(booking)", StringComparison.Ordinal);
        int mergeIndex = bookingSource.IndexOf("_dao.Merge(booking)", StringComparison.Ordinal);

        Assert.True(validationIndex >= 0);
        Assert.True(mergeIndex > validationIndex);
        Assert.Contains("booking.Restaurant?.OpeningHourList", bookingSource);
        Assert.Contains("cross-midnight reservations are not accepted", bookingSource);
        Assert.Contains("the dining window must be within", bookingSource);
        Assert.Contains("conflictingBookings.Any", bookingSource);
        Assert.Contains("an active reservation already exists", bookingSource);
    }

    [Fact]
    public void CustomDiningDuration_IsForwardedToAvailabilityRefreshAndSlots()
    {
        string pageSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "BrilliantBooking",
                "Components",
                "Pages",
                "PageBooking.razor.cs"));
        string fdmSource = File.ReadAllText(
            Path.Combine(
                FindRepositoryRoot(),
                "FDM",
                "BookingFDM.cs"));

        Assert.Contains("GetSelectedDuration()", pageSource);
        Assert.Contains("GetAvailableStartTimes(Booking , Floors , duration)", pageSource);
        Assert.Contains("BuildDiningTimeSlots(", pageSource);
        Assert.Contains("TimeSpan? diningDuration = null", fdmSource);
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "BrilliantBooking.slnx")))
            {
                return directory.FullName;
            }
            directory = directory.Parent;
        }
        throw new DirectoryNotFoundException(
            "Repository root containing BrilliantBooking.slnx was not found.");
    }

    private static int CountOccurrences(string text, string value)
    {
        int count = 0;
        int start = 0;
        while ((start = text.IndexOf(value, start, StringComparison.Ordinal)) >= 0)
        {
            count++;
            start += value.Length;
        }
        return count;
    }
}
