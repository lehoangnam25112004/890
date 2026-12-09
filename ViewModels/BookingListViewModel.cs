namespace _890.ViewModels;

public class BookingListViewModel
{
    public string SearchTerm { get; set; } = string.Empty;

    public int? RoomTypeId { get; set; }

    public int CurrentPage { get; set; }

    public int TotalPages { get; set; }

    public int TotalItems { get; set; }

    public IReadOnlyList<RoomTypeOptionViewModel> RoomTypes { get; set; } = [];

    public IReadOnlyList<BookingRowViewModel> Items { get; set; } = [];
}

public class BookingRowViewModel
{
    public int Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string CustomerName { get; init; } = string.Empty;

    public DateOnly CheckInDate { get; init; }

    public DateOnly CheckOutDate { get; init; }

    public decimal TotalPrice { get; init; }

    public string RoomTypeName { get; init; } = string.Empty;
}

public class RoomTypeOptionViewModel
{
    public int Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public bool IsActive { get; init; }
}
