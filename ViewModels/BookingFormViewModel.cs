using System.ComponentModel.DataAnnotations;

namespace _890.ViewModels;

public class BookingFormViewModel : IValidatableObject
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập mã đặt phòng.")]
    [StringLength(20, ErrorMessage = "Mã đặt phòng không được vượt quá 20 ký tự.")]
    [Display(Name = "Mã đặt phòng")]
    public string Code { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập tên khách hàng.")]
    [StringLength(150, ErrorMessage = "Tên khách hàng không được vượt quá 150 ký tự.")]
    [Display(Name = "Tên khách hàng")]
    public string CustomerName { get; set; } = string.Empty;

    [DataType(DataType.Date)]
    [Display(Name = "Ngày nhận phòng")]
    public DateOnly CheckInDate { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Ngày trả phòng")]
    public DateOnly CheckOutDate { get; set; }

    [Range(
        typeof(decimal),
        "0.01",
        "9999999999999999.99",
        ErrorMessage = "Tổng tiền phải lớn hơn 0.",
        ParseLimitsInInvariantCulture = true,
        ConvertValueInInvariantCulture = true)]
    [Display(Name = "Tổng tiền")]
    public decimal TotalPrice { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn hạng phòng.")]
    [Display(Name = "Hạng phòng")]
    public int RoomTypeId { get; set; }

    public IReadOnlyList<RoomTypeOptionViewModel> RoomTypes { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (CheckInDate == default)
        {
            yield return new ValidationResult(
                "Vui lòng nhập ngày nhận phòng.",
                [nameof(CheckInDate)]);
        }

        if (CheckOutDate == default)
        {
            yield return new ValidationResult(
                "Vui lòng nhập ngày trả phòng.",
                [nameof(CheckOutDate)]);
        }

        if (CheckOutDate <= CheckInDate)
        {
            yield return new ValidationResult(
                "Ngày trả phòng phải sau ngày nhận phòng.",
                [nameof(CheckOutDate)]);
        }
    }
}
