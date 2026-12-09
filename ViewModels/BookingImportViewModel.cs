namespace _890.ViewModels;

public enum DuplicateBookingBehavior
{
    Overwrite = 1,
    Skip = 2
}

public sealed class BookingImportViewModel
{
    public string? PreviewToken { get; set; }

    public DuplicateBookingBehavior? DuplicateBehavior { get; set; }

    public string? ErrorMessage { get; set; }

    public string? SuccessMessage { get; set; }

    public List<BookingImportRowViewModel> Rows { get; set; } = [];

    public int ValidRowCount => Rows.Count(row => row.IsValid);

    public int InvalidRowCount => Rows.Count(row => !row.IsValid);

    public int ExistingRowCount => Rows.Count(row => row.IsValid && row.ExistsInDatabase);
}

public sealed class BookingImportRowViewModel
{
    public int RowNumber { get; set; }

    public string Code { get; set; } = string.Empty;

    public string CustomerName { get; set; } = string.Empty;

    public DateOnly? CheckInDate { get; set; }

    public DateOnly? CheckOutDate { get; set; }

    public decimal? TotalPrice { get; set; }

    public string RoomTypeCode { get; set; } = string.Empty;

    public bool ExistsInDatabase { get; set; }

    public List<string> Errors { get; set; } = [];

    public bool IsValid => Errors.Count == 0;
}
