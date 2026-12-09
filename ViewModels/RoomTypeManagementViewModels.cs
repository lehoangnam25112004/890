using System.ComponentModel.DataAnnotations;

namespace _890.ViewModels;

public class RoomTypeManagementListViewModel
{
    public string SearchTerm { get; set; } = string.Empty;

    public bool? IsActive { get; set; }

    public int CurrentPage { get; set; }

    public int TotalPages { get; set; }

    public int TotalItems { get; set; }

    public IReadOnlyList<RoomTypeManagementRowViewModel> Items { get; set; } = [];
}

public class RoomTypeManagementRowViewModel
{
    public int Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public int Capacity { get; init; }

    public decimal PricePerNight { get; init; }

    public bool IsActive { get; init; }

    public int BookingCount { get; init; }
}

public class RoomTypeFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập mã hạng phòng.")]
    [StringLength(20, ErrorMessage = "Mã hạng phòng không được vượt quá 20 ký tự.")]
    [Display(Name = "Mã hạng phòng")]
    public string Code { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập tên hạng phòng.")]
    [StringLength(100, ErrorMessage = "Tên hạng phòng không được vượt quá 100 ký tự.")]
    [Display(Name = "Tên hạng phòng")]
    public string Name { get; set; } = string.Empty;

    [Range(1, int.MaxValue, ErrorMessage = "Sức chứa phải lớn hơn 0.")]
    [Display(Name = "Sức chứa")]
    public int Capacity { get; set; }

    [Range(
        typeof(decimal),
        "0.01",
        "9999999999999999.99",
        ErrorMessage = "Giá theo đêm phải lớn hơn 0.",
        ParseLimitsInInvariantCulture = true,
        ConvertValueInInvariantCulture = true)]
    [Display(Name = "Giá theo đêm")]
    public decimal PricePerNight { get; set; }

    [Display(Name = "Đang kinh doanh")]
    public bool IsActive { get; set; } = true;
}

public class RoomTypeDetailViewModel
{
    public int Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public int Capacity { get; init; }

    public decimal PricePerNight { get; init; }

    public bool IsActive { get; init; }

    public int BookingCount { get; init; }
}

public class RoomTypeDeleteViewModel
{
    public int Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public int BookingCount { get; init; }
}
