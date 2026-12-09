using System.ComponentModel.DataAnnotations;

namespace _890.Models;

public class RoomType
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

    public ICollection<Booking> Bookings { get; set; } = new List<Booking>();
}
