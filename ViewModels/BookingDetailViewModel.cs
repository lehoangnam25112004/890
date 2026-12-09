namespace _890.ViewModels;

public class BookingDetailViewModel
{
    public int Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string CustomerName { get; init; } = string.Empty;

    public DateOnly CheckInDate { get; init; }

    public DateOnly CheckOutDate { get; init; }

    public decimal TotalPrice { get; init; }

    public string RoomTypeName { get; init; } = string.Empty;
}

public class BookingDeleteViewModel
{
    public int Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string CustomerName { get; init; } = string.Empty;

    public string RoomTypeName { get; init; } = string.Empty;
}
