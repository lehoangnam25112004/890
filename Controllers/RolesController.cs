using _890.Data;
using _890.Services;
using _890.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace _890.Controllers;

[Authorize(Roles = "Admin")]
public class RolesController(
    ApplicationDbContext dbContext,
    RoleManager<IdentityRole> roleManager,
    UserManager<IdentityUser> userManager,
    RolePermissionService permissionService) : Controller
{
    private const int PageSize = 10;

    [HttpGet]
    public async Task<IActionResult> Index(string? searchTerm, int page = 1)
    {
        return View(await BuildListAsync(searchTerm, page));
    }

    [HttpGet]
    public async Task<IActionResult> Table(string? searchTerm, int page = 1)
    {
        return PartialView("_RoleTable", await BuildListAsync(searchTerm, page));
    }

    [HttpGet]
    public IActionResult Create()
    {
        return PartialView("_CreateModal", new RoleFormViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(RoleFormViewModel model)
    {
        model.Name = model.Name?.Trim() ?? string.Empty;
        if (model.Name.Length == 0)
        {
            ModelState.AddModelError(nameof(model.Name), "Vui lòng nhập tên vai trò.");
        }

        if (!ModelState.IsValid)
        {
            return ValidationFailure();
        }

        if (await roleManager.FindByNameAsync(model.Name) is not null)
        {
            ModelState.AddModelError(nameof(model.Name), "Tên vai trò đã tồn tại.");
            return ValidationFailure();
        }

        var role = new IdentityRole(model.Name);
        var result = await roleManager.CreateAsync(role);
        if (!result.Succeeded)
        {
            AddIdentityErrors(result);
            return ValidationFailure("Không thể tạo vai trò.");
        }

        await permissionService.EnsureRolePermissionsAsync(role);
        return Ok(new { message = $"Đã tạo vai trò {role.Name}." });
    }

    [HttpGet]
    public async Task<IActionResult> Details(string id)
    {
        var role = await roleManager.FindByIdAsync(id);
        if (role is null)
        {
            return NotFound();
        }

        var model = new RoleDetailViewModel
        {
            Id = role.Id,
            Name = role.Name!,
            UserCount = await dbContext.UserRoles.CountAsync(userRole => userRole.RoleId == role.Id),
            IsSystemRole = IsSystemRole(role.Name)
        };
        return PartialView("_DetailModal", model);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(string id)
    {
        var role = await roleManager.FindByIdAsync(id);
        if (role is null)
        {
            return NotFound();
        }
        if (IsSystemRole(role.Name))
        {
            return BadRequest(new { message = "Không thể sửa vai trò hệ thống." });
        }

        return PartialView("_EditModal", new RoleFormViewModel
        {
            Id = role.Id,
            Name = role.Name!
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(string id, RoleFormViewModel model)
    {
        if (!string.Equals(id, model.Id, StringComparison.Ordinal))
        {
            ModelState.AddModelError(string.Empty, "Thông tin vai trò không hợp lệ.");
            return ValidationFailure("Không thể cập nhật vai trò.");
        }

        var role = await roleManager.FindByIdAsync(id);
        if (role is null)
        {
            return NotFound();
        }
        if (IsSystemRole(role.Name))
        {
            return BadRequest(new { message = "Không thể sửa vai trò hệ thống." });
        }

        model.Name = model.Name?.Trim() ?? string.Empty;
        if (model.Name.Length == 0)
        {
            ModelState.AddModelError(nameof(model.Name), "Vui lòng nhập tên vai trò.");
        }
        if (!ModelState.IsValid)
        {
            return ValidationFailure();
        }

        var existingRole = await roleManager.FindByNameAsync(model.Name);
        if (existingRole is not null && existingRole.Id != role.Id)
        {
            ModelState.AddModelError(nameof(model.Name), "Tên vai trò đã tồn tại.");
            return ValidationFailure();
        }

        var affectedUsers = await userManager.GetUsersInRoleAsync(role.Name!);
        await using var transaction = await dbContext.Database.BeginTransactionAsync();
        role.Name = model.Name;
        var result = await roleManager.UpdateAsync(role);
        if (!result.Succeeded)
        {
            await transaction.RollbackAsync();
            AddIdentityErrors(result);
            return ValidationFailure("Không thể cập nhật vai trò.");
        }

        foreach (var user in affectedUsers)
        {
            result = await userManager.UpdateSecurityStampAsync(user);
            if (!result.Succeeded)
            {
                await transaction.RollbackAsync();
                AddIdentityErrors(result);
                return ValidationFailure("Không thể cập nhật phiên của người dùng.");
            }
        }

        await transaction.CommitAsync();
        return Ok(new { message = $"Đã cập nhật vai trò thành {role.Name}." });
    }

    [HttpGet]
    public async Task<IActionResult> Delete(string id)
    {
        var role = await roleManager.FindByIdAsync(id);
        if (role is null)
        {
            return NotFound();
        }

        return PartialView("_DeleteModal", new RoleDeleteViewModel
        {
            Id = role.Id,
            Name = role.Name!,
            UserCount = await dbContext.UserRoles.CountAsync(userRole => userRole.RoleId == role.Id),
            IsSystemRole = IsSystemRole(role.Name)
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(string id)
    {
        var role = await roleManager.FindByIdAsync(id);
        if (role is null)
        {
            return NotFound();
        }
        if (IsSystemRole(role.Name))
        {
            return BadRequest(new { message = "Không thể xóa vai trò hệ thống." });
        }
        if (await dbContext.UserRoles.AnyAsync(userRole => userRole.RoleId == role.Id))
        {
            return BadRequest(new
            {
                message = "Không thể xóa vai trò đang được gán cho người dùng. Hãy gỡ vai trò trước."
            });
        }

        var roleName = role.Name!;
        var result = await roleManager.DeleteAsync(role);
        if (!result.Succeeded)
        {
            AddIdentityErrors(result);
            return ValidationFailure("Không thể xóa vai trò.");
        }

        return Ok(new { message = $"Đã xóa vai trò {roleName}." });
    }

    private async Task<RoleManagementListViewModel> BuildListAsync(string? searchTerm, int page)
    {
        var normalizedSearch = searchTerm?.Trim() ?? string.Empty;
        var query = roleManager.Roles.AsNoTracking();
        if (normalizedSearch.Length > 0)
        {
            query = query.Where(role => role.Name!.Contains(normalizedSearch));
        }

        var totalItems = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalItems / (double)PageSize));
        var currentPage = Math.Clamp(page, 1, totalPages);
        var roles = await query
            .OrderBy(role => role.Name)
            .Skip((currentPage - 1) * PageSize)
            .Take(PageSize)
            .Select(role => new
            {
                role.Id,
                role.Name,
                UserCount = dbContext.UserRoles.Count(userRole => userRole.RoleId == role.Id)
            })
            .ToListAsync();

        return new RoleManagementListViewModel
        {
            SearchTerm = normalizedSearch,
            CurrentPage = currentPage,
            TotalPages = totalPages,
            TotalItems = totalItems,
            Items = roles.Select(role => new RoleManagementRowViewModel
            {
                Id = role.Id,
                Name = role.Name!,
                UserCount = role.UserCount,
                IsSystemRole = IsSystemRole(role.Name)
            }).ToList()
        };
    }

    private static bool IsSystemRole(string? roleName)
    {
        return string.Equals(roleName, "Admin", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(roleName, "User", StringComparison.OrdinalIgnoreCase);
    }

    private void AddIdentityErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(nameof(RoleFormViewModel.Name), error.Description);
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
