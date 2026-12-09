using _890.Data;
using _890.Models;
using _890.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace _890.Controllers;

[Authorize]
public class BookingController(ApplicationDbContext dbContext) : Controller
{
    private const int PageSize = 10;

    [HttpGet]
    public async Task<IActionResult> Index(string? searchTerm, int? roomTypeId, int page = 1)
    {
        if (!await IsValidRoomTypeFilterAsync(roomTypeId))
        {
            return BadRequest("Hạng phòng lọc không hợp lệ.");
        }

        var model = await BuildListAsync(searchTerm, roomTypeId, page);
        model.RoomTypes = await GetRoomTypesAsync();
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Table(string? searchTerm, int? roomTypeId, int page = 1)
    {
        if (!await IsValidRoomTypeFilterAsync(roomTypeId))
        {
            return BadRequest("Hạng phòng lọc không hợp lệ.");
        }

        return PartialView("_BookingTable", await BuildListAsync(searchTerm, roomTypeId, page));
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var model = new BookingFormViewModel
        {
            RoomTypes = await GetRoomTypesAsync()
        };
        return PartialView("_CreateModal", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(BookingFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return ValidationFailure();
        }

        NormalizeAndValidate(model);
        if (!ModelState.IsValid)
        {
            return ValidationFailure();
        }

        if (!await dbContext.RoomTypes.AnyAsync(roomType => roomType.Id == model.RoomTypeId))
        {
            ModelState.AddModelError(nameof(model.RoomTypeId), "Hạng phòng đã chọn không tồn tại.");
            return ValidationFailure();
        }

        if (await dbContext.Bookings.AnyAsync(booking => booking.Code == model.Code))
        {
            ModelState.AddModelError(nameof(model.Code), "Mã đặt phòng đã tồn tại.");
            return ValidationFailure();
        }

        var booking = new Booking
        {
            Code = model.Code,
            CustomerName = model.CustomerName,
            CheckInDate = model.CheckInDate,
            CheckOutDate = model.CheckOutDate,
            TotalPrice = model.TotalPrice,
            RoomTypeId = model.RoomTypeId
        };

        dbContext.Bookings.Add(booking);
        await dbContext.SaveChangesAsync();
        return Ok(new { message = "Đã thêm đặt phòng." });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var booking = await dbContext.Bookings
            .AsNoTracking()
            .Where(item => item.Id == id)
            .Select(item => new BookingDetailViewModel
            {
                Id = item.Id,
                Code = item.Code,
                CustomerName = item.CustomerName,
                CheckInDate = item.CheckInDate,
                CheckOutDate = item.CheckOutDate,
                TotalPrice = item.TotalPrice,
                RoomTypeName = item.RoomType.Name
            })
            .SingleOrDefaultAsync();

        return booking is null ? NotFound() : PartialView("_DetailModal", booking);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var model = await dbContext.Bookings
            .AsNoTracking()
            .Where(item => item.Id == id)
            .Select(item => new BookingFormViewModel
            {
                Id = item.Id,
                Code = item.Code,
                CustomerName = item.CustomerName,
                CheckInDate = item.CheckInDate,
                CheckOutDate = item.CheckOutDate,
                TotalPrice = item.TotalPrice,
                RoomTypeId = item.RoomTypeId
            })
            .SingleOrDefaultAsync();

        if (model is null)
        {
            return NotFound();
        }

        model.RoomTypes = await GetRoomTypesAsync();
        return PartialView("_EditModal", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, BookingFormViewModel model)
    {
        if (id != model.Id)
        {
            ModelState.AddModelError(nameof(model.Id), "Thông tin đặt phòng không hợp lệ.");
            return ValidationFailure("Không thể cập nhật đặt phòng.");
        }

        if (!ModelState.IsValid)
        {
            return ValidationFailure();
        }

        NormalizeAndValidate(model);
        if (!ModelState.IsValid)
        {
            return ValidationFailure();
        }

        var booking = await dbContext.Bookings.FindAsync(id);
        if (booking is null)
        {
            return NotFound();
        }

        if (!await dbContext.RoomTypes.AnyAsync(roomType => roomType.Id == model.RoomTypeId))
        {
            ModelState.AddModelError(nameof(model.RoomTypeId), "Hạng phòng đã chọn không tồn tại.");
            return ValidationFailure();
        }

        if (await dbContext.Bookings.AnyAsync(item => item.Id != id && item.Code == model.Code))
        {
            ModelState.AddModelError(nameof(model.Code), "Mã đặt phòng đã tồn tại.");
            return ValidationFailure();
        }

        booking.Code = model.Code;
        booking.CustomerName = model.CustomerName;
        booking.CheckInDate = model.CheckInDate;
        booking.CheckOutDate = model.CheckOutDate;
        booking.TotalPrice = model.TotalPrice;
        booking.RoomTypeId = model.RoomTypeId;

        await dbContext.SaveChangesAsync();
        return Ok(new { message = "Đã cập nhật đặt phòng." });
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id)
    {
        var booking = await dbContext.Bookings
            .AsNoTracking()
            .Where(item => item.Id == id)
            .Select(item => new BookingDeleteViewModel
            {
                Id = item.Id,
                Code = item.Code,
                CustomerName = item.CustomerName,
                RoomTypeName = item.RoomType.Name
            })
            .SingleOrDefaultAsync();

        return booking is null ? NotFound() : PartialView("_DeleteModal", booking);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var booking = await dbContext.Bookings.FindAsync(id);
        if (booking is null)
        {
            return NotFound();
        }

        dbContext.Bookings.Remove(booking);
        await dbContext.SaveChangesAsync();
        return Ok(new { message = "Đã xóa đặt phòng." });
    }

    private async Task<BookingListViewModel> BuildListAsync(
        string? searchTerm,
        int? roomTypeId,
        int page)
    {
        var normalizedSearch = searchTerm?.Trim() ?? string.Empty;
        var query = dbContext.Bookings.AsNoTracking().AsQueryable();

        if (normalizedSearch.Length > 0)
        {
            query = query.Where(booking =>
                booking.Code.Contains(normalizedSearch) ||
                booking.CustomerName.Contains(normalizedSearch) ||
                booking.RoomType.Name.Contains(normalizedSearch));
        }

        if (roomTypeId.HasValue)
        {
            query = query.Where(booking => booking.RoomTypeId == roomTypeId.Value);
        }

        var totalItems = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalItems / (double)PageSize));
        var currentPage = Math.Clamp(page, 1, totalPages);
        var items = await query
            .OrderBy(booking => booking.CheckInDate)
            .ThenBy(booking => booking.Code)
            .Skip((currentPage - 1) * PageSize)
            .Take(PageSize)
            .Select(booking => new BookingRowViewModel
            {
                Id = booking.Id,
                Code = booking.Code,
                CustomerName = booking.CustomerName,
                CheckInDate = booking.CheckInDate,
                CheckOutDate = booking.CheckOutDate,
                TotalPrice = booking.TotalPrice,
                RoomTypeName = booking.RoomType.Name
            })
            .ToListAsync();

        return new BookingListViewModel
        {
            SearchTerm = normalizedSearch,
            RoomTypeId = roomTypeId,
            CurrentPage = currentPage,
            TotalPages = totalPages,
            TotalItems = totalItems,
            Items = items
        };
    }

    private Task<List<RoomTypeOptionViewModel>> GetRoomTypesAsync()
    {
        return dbContext.RoomTypes
            .AsNoTracking()
            .OrderBy(roomType => roomType.Name)
            .Select(roomType => new RoomTypeOptionViewModel
            {
                Id = roomType.Id,
                Name = roomType.Name,
                IsActive = roomType.IsActive
            })
            .ToListAsync();
    }

    private async Task<bool> IsValidRoomTypeFilterAsync(int? roomTypeId)
    {
        return !roomTypeId.HasValue ||
               await dbContext.RoomTypes.AnyAsync(roomType => roomType.Id == roomTypeId.Value);
    }

    private void NormalizeAndValidate(BookingFormViewModel model)
    {
        model.Code = model.Code.Trim().ToUpperInvariant();
        model.CustomerName = model.CustomerName.Trim();

        if (model.Code.Length == 0)
        {
            ModelState.AddModelError(nameof(model.Code), "Vui lòng nhập mã đặt phòng.");
        }

        if (model.CustomerName.Length == 0)
        {
            ModelState.AddModelError(nameof(model.CustomerName), "Vui lòng nhập tên khách hàng.");
        }
    }

    private BadRequestObjectResult ValidationFailure(string message = "Vui lòng kiểm tra dữ liệu.")
    {
        var errors = ModelState
            .Where(entry => entry.Value?.Errors.Count > 0)
            .ToDictionary(
                entry => entry.Key,
                entry => entry.Value!.Errors
                    .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage)
                        ? "Giá trị không hợp lệ."
                        : error.ErrorMessage)
                    .ToArray());

        return BadRequest(new { message, errors });
    }
}
