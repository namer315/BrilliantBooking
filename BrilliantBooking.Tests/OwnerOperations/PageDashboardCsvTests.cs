using BrilliantBooking.Components.Pages.Owner;
using Data.VO.Booking;
using Data.VO.Customer;
using Data.VO.Operations;
using Xunit;

namespace BrilliantBooking.Tests.OwnerOperations;

public sealed class PageDashboardCsvTests
{
    [Fact]
    public void BuildBookingCsv_EscapesFieldsAndIncludesOwnerOperationsColumns()
    {
        var booking = new BookingVO
        {
            Reference = "BB,\"1\"",
            Status = BookingVO.BookingStatus.Active,
            GuestCount = 3,
            Occasion = "Dinner",
            BookingTable = new TableVO { Name = "Window, 4" },
            Customer = new CustomerVO
            {
                Name = "Guest, Jr.",
                Phone = "555-0101",
                Email = "guest@example.test"
            },
            TimeZoneInfo = TimeZoneInfo.Utc,
            FromDateTimeUTC = new DateTime(2026, 12, 14, 18, 30, 0, DateTimeKind.Utc),
            ToDateTimeUTC = new DateTime(2026, 12, 14, 20, 30, 0, DateTimeKind.Utc),
            Note = "Quiet\r\narea"
        };

        var csv = PageDashboard.BuildBookingCsv(new List<BookingVO> { booking });

        Assert.StartsWith(
            "Reference,Guest,Phone,Email,Date,From,To,Party,Table,Occasion,Status,Notes",
            csv);
        Assert.Contains("\"BB,\"\"1\"\"\"", csv);
        Assert.Contains("\"Guest, Jr.\"", csv);
        Assert.Contains("\"Window, 4\"", csv);
        Assert.Contains("\"Quiet\r\narea\"", csv);
    }
}
