using _890.Data;
using _890.Models;
using _890.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace _890.Controllers;

[Authorize(Roles = "Admin")]
public class RoomTypesController(ApplicationDbContext dbContext) : Controller
{
    private const int PageSize = 10;

    [HttpGet]
    public async Task<IActionResult> Index(string? searchTerm, bool? isActive, int page = 1)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest("Bộ lọc hạng phòng không hợp lệ.");
        }

        return View(await BuildListAsync(searchTerm, isActive, page));
    }

    [HttpGet]
    public async Task<IActionResult> Table(string? searchTerm, bool? isActive, int page = 1)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest("Bộ lọc hạng phòng không hợp lệ.");
        }

        return PartialView("_RoomTypeTable", await BuildListAsync(searchTerm, isActive, page));
    }

    [HttpGet]
    public IActionResult Create()
    {
        return PartialView("_CreateModal", new RoomTypeFormViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(RoomTypeFormViewModel model)
    {
        Normalize(model);
        if (!ModelState.IsValid)
        {
            return ValidationFailure();
        }

        if (await dbContext.RoomTypes.AnyAsync(roomType => roomType.Code == model.Code))
        {
            ModelState.AddModelError(nameof(model.Code), "Mã hạng phòng đã tồn tại.");
            return ValidationFailure();
        }

        var roomType = new RoomType
        {
            Code = model.Code,
            Name = model.Name,
            Capacity = model.Capacity,
            PricePerNight = model.PricePerNight,
            IsActive = model.IsActive
        };
        dbContext.RoomTypes.Add(roomType);

        try
        {
            await dbContext.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            if (!await dbContext.RoomTypes.AnyAsync(item => item.Code == model.Code))
            {
                throw;
            }

            ModelState.AddModelError(nameof(model.Code), "Mã hạng phòng đã tồn tại.");
            return ValidationFailure();
        }

        return Ok(new { message = $"Đã thêm hạng phòng {roomType.Name}." });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var model = await dbContext.RoomTypes
            .AsNoTracking()
            .Where(roomType => roomType.Id == id)
            .Select(roomType => new RoomTypeDetailViewModel
            {
                Id = roomType.Id,
                Code = roomType.Code,
                Name = roomType.Name,
                Capacity = roomType.Capacity,
                PricePerNight = roomType.PricePerNight,
                IsActive = roomType.IsActive,
                BookingCount = roomType.Bookings.Count
            })
            .SingleOrDefaultAsync();

        return model is null ? NotFound() : PartialView("_DetailModal", model);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var model = await dbContext.RoomTypes
            .AsNoTracking()
            .Where(roomType => roomType.Id == id)
            .Select(roomType => new RoomTypeFormViewModel
            {
                Id = roomType.Id,
                Code = roomType.Code,
                Name = roomType.Name,
                Capacity = roomType.Capacity,
                PricePerNight = roomType.PricePerNight,
                IsActive = roomType.IsActive
            })
            .SingleOrDefaultAsync();

        return model is null ? NotFound() : PartialView("_EditModal", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, RoomTypeFormViewModel model)
    {
        if (id != model.Id)
        {
            ModelState.AddModelError(string.Empty, "Thông tin hạng phòng không hợp lệ.");
            return ValidationFailure("Không thể cập nhật hạng phòng.");
        }

        Normalize(model);
        if (!ModelState.IsValid)
        {
            return ValidationFailure();
        }

        var roomType = await dbContext.RoomTypes.FindAsync(id);
        if (roomType is null)
        {
            return NotFound();
        }

        if (await dbContext.RoomTypes.AnyAsync(item => item.Id != id && item.Code == model.Code))
        {
            ModelState.AddModelError(nameof(model.Code), "Mã hạng phòng đã tồn tại.");
            return ValidationFailure();
        }

        roomType.Code = model.Code;
        roomType.Name = model.Name;
        roomType.Capacity = model.Capacity;
        roomType.PricePerNight = model.PricePerNight;
        roomType.IsActive = model.IsActive;

        try
        {
            await dbContext.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            if (!await dbContext.RoomTypes.AnyAsync(item => item.Id != id && item.Code == model.Code))
            {
                throw;
            }

            ModelState.AddModelError(nameof(model.Code), "Mã hạng phòng đã tồn tại.");
            return ValidationFailure();
        }

        return Ok(new { message = $"Đã cập nhật hạng phòng {roomType.Name}." });
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id)
    {
        var model = await dbContext.RoomTypes
            .AsNoTracking()
            .Where(roomType => roomType.Id == id)
            .Select(roomType => new RoomTypeDeleteViewModel
            {
                Id = roomType.Id,
                Code = roomType.Code,
                Name = roomType.Name,
                BookingCount = roomType.Bookings.Count
            })
            .SingleOrDefaultAsync();

        return model is null ? NotFound() : PartialView("_DeleteModal", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var roomType = await dbContext.RoomTypes.FindAsync(id);
        if (roomType is null)
        {
            return NotFound();
        }
        if (await dbContext.Bookings.AnyAsync(booking => booking.RoomTypeId == id))
        {
            return BadRequest(new
            {
                message = "Không thể xóa hạng phòng đang có đặt phòng. Hãy xử lý các đặt phòng trước."
            });
        }

        dbContext.RoomTypes.Remove(roomType);
        try
        {
            await dbContext.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            dbContext.Entry(roomType).State = EntityState.Detached;
            if (!await dbContext.Bookings.AnyAsync(booking => booking.RoomTypeId == id))
            {
                throw;
            }

            return BadRequest(new
            {
                message = "Hạng phòng vừa được sử dụng trong một đặt phòng và không thể xóa."
            });
        }

        return Ok(new { message = $"Đã xóa hạng phòng {roomType.Name}." });
    }

    private async Task<RoomTypeManagementListViewModel> BuildListAsync(
        string? searchTerm,
        bool? isActive,
        int page)
    {
        var normalizedSearch = searchTerm?.Trim() ?? string.Empty;
        var query = dbContext.RoomTypes.AsNoTracking().AsQueryable();

        if (normalizedSearch.Length > 0)
        {
            query = query.Where(roomType =>
                roomType.Code.Contains(normalizedSearch) ||
                roomType.Name.Contains(normalizedSearch));
        }
        if (isActive.HasValue)
        {
            query = query.Where(roomType => roomType.IsActive == isActive.Value);
        }

        var totalItems = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalItems / (double)PageSize));
        var currentPage = Math.Clamp(page, 1, totalPages);
        var items = await query
            .OrderBy(roomType => roomType.Name)
            .ThenBy(roomType => roomType.Code)
            .Skip((currentPage - 1) * PageSize)
            .Take(PageSize)
            .Select(roomType => new RoomTypeManagementRowViewModel
            {
                Id = roomType.Id,
                Code = roomType.Code,
                Name = roomType.Name,
                Capacity = roomType.Capacity,
                PricePerNight = roomType.PricePerNight,
                IsActive = roomType.IsActive,
                BookingCount = roomType.Bookings.Count
            })
            .ToListAsync();

        return new RoomTypeManagementListViewModel
        {
            SearchTerm = normalizedSearch,
            IsActive = isActive,
            CurrentPage = currentPage,
            TotalPages = totalPages,
            TotalItems = totalItems,
            Items = items
        };
    }

    private void Normalize(RoomTypeFormViewModel model)
    {
        model.Code = model.Code?.Trim().ToUpperInvariant() ?? string.Empty;
        model.Name = model.Name?.Trim() ?? string.Empty;
        if (model.Code.Length == 0)
        {
            ModelState.AddModelError(nameof(model.Code), "Vui lòng nhập mã hạng phòng.");
        }
        if (model.Name.Length == 0)
        {
            ModelState.AddModelError(nameof(model.Name), "Vui lòng nhập tên hạng phòng.");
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
