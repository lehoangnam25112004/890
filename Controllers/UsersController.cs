using _890.Data;
using _890.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace _890.Controllers;

[Authorize(Roles = "Admin")]
public class UsersController(
    ApplicationDbContext dbContext,
    UserManager<IdentityUser> userManager,
    RoleManager<IdentityRole> roleManager) : Controller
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
        return PartialView("_UserTable", await BuildListAsync(searchTerm, page));
    }

    [HttpGet]
    public async Task<IActionResult> Details(string id)
    {
        var user = await userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        var roles = await userManager.GetRolesAsync(user);
        return PartialView("_DetailModal", new UserDetailViewModel
        {
            Id = user.Id,
            Email = user.Email ?? user.UserName ?? string.Empty,
            EmailConfirmed = user.EmailConfirmed,
            IsLocked = IsLocked(user),
            RoleNames = roles.OrderBy(role => role, StringComparer.OrdinalIgnoreCase).ToArray()
        });
    }

    [HttpGet]
    public async Task<IActionResult> EditRoles(string id)
    {
        var user = await userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        return PartialView("_RolesModal", await BuildRoleAssignmentAsync(user));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditRoles(string id, UserRoleAssignmentViewModel model)
    {
        if (!string.Equals(id, model.UserId, StringComparison.Ordinal))
        {
            ModelState.AddModelError(string.Empty, "Thông tin người dùng không hợp lệ.");
            return ValidationFailure("Không thể cập nhật vai trò.");
        }

        var user = await userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }
        if (!ModelState.IsValid)
        {
            model = await BuildRoleAssignmentAsync(user, model.SelectedRoles);
            return ValidationFailure();
        }

        var allRoleNames = await roleManager.Roles
            .AsNoTracking()
            .Where(role => role.Name != null)
            .Select(role => role.Name!)
            .ToListAsync();
        var availableRoleNames = allRoleNames
            .ToDictionary(name => name, name => name, StringComparer.OrdinalIgnoreCase);
        var requestedNames = (model.SelectedRoles ?? [])
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (requestedNames.Any(name => !availableRoleNames.ContainsKey(name)))
        {
            ModelState.AddModelError(nameof(model.SelectedRoles), "Danh sách vai trò không hợp lệ.");
            model = await BuildRoleAssignmentAsync(user, requestedNames);
            return ValidationFailure();
        }

        var selectedRoles = requestedNames.Select(name => availableRoleNames[name]).ToArray();
        var currentRoles = await userManager.GetRolesAsync(user);
        var currentIsAdmin = currentRoles.Contains("Admin", StringComparer.OrdinalIgnoreCase);
        var selectedIsAdmin = selectedRoles.Contains("Admin", StringComparer.OrdinalIgnoreCase);
        var currentUserId = userManager.GetUserId(User);

        if (currentIsAdmin && !selectedIsAdmin)
        {
            if (string.Equals(currentUserId, user.Id, StringComparison.Ordinal))
            {
                ModelState.AddModelError(
                    nameof(model.SelectedRoles),
                    "Không thể gỡ vai trò Admin khỏi tài khoản đang đăng nhập.");
                return ValidationFailure();
            }

            var admins = await userManager.GetUsersInRoleAsync("Admin");
            if (admins.Count <= 1)
            {
                ModelState.AddModelError(
                    nameof(model.SelectedRoles),
                    "Hệ thống phải luôn có ít nhất một tài khoản Admin.");
                return ValidationFailure();
            }
        }

        var rolesToRemove = currentRoles
            .Except(selectedRoles, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var rolesToAdd = selectedRoles
            .Except(currentRoles, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (rolesToRemove.Length == 0 && rolesToAdd.Length == 0)
        {
            return Ok(new { message = "Vai trò người dùng không thay đổi." });
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync();
        if (rolesToRemove.Length > 0)
        {
            var result = await userManager.RemoveFromRolesAsync(user, rolesToRemove);
            if (!result.Succeeded)
            {
                await transaction.RollbackAsync();
                AddIdentityErrors(result);
                return ValidationFailure("Không thể gỡ vai trò.");
            }
        }

        if (rolesToAdd.Length > 0)
        {
            var result = await userManager.AddToRolesAsync(user, rolesToAdd);
            if (!result.Succeeded)
            {
                await transaction.RollbackAsync();
                AddIdentityErrors(result);
                return ValidationFailure("Không thể gán vai trò.");
            }
        }

        var stampResult = await userManager.UpdateSecurityStampAsync(user);
        if (!stampResult.Succeeded)
        {
            await transaction.RollbackAsync();
            AddIdentityErrors(stampResult);
            return ValidationFailure("Không thể làm mới phiên người dùng.");
        }

        await transaction.CommitAsync();
        return Ok(new { message = $"Đã cập nhật vai trò cho {user.Email ?? user.UserName}." });
    }

    [HttpGet]
    public async Task<IActionResult> Lock(string id)
    {
        var user = await userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }
        if (string.Equals(userManager.GetUserId(User), user.Id, StringComparison.Ordinal))
        {
            return BadRequest(new { message = "Không thể khóa tài khoản đang đăng nhập." });
        }
        if ((await userManager.GetRolesAsync(user))
            .Contains("Admin", StringComparer.OrdinalIgnoreCase))
        {
            return BadRequest(new { message = "Không thể khóa tài khoản quản trị hệ thống." });
        }
        if (IsLocked(user))
        {
            return BadRequest(new { message = "Tài khoản này hiện đã bị khóa." });
        }

        return PartialView("_LockModal", CreateLockoutViewModel(user));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Lock(string id, UserLockoutViewModel model)
    {
        if (!string.Equals(id, model.UserId, StringComparison.Ordinal))
        {
            ModelState.AddModelError(string.Empty, "Thông tin người dùng không hợp lệ.");
            return ValidationFailure("Không thể khóa tài khoản.");
        }

        var user = await userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }
        if (string.Equals(userManager.GetUserId(User), user.Id, StringComparison.Ordinal))
        {
            return BadRequest(new { message = "Không thể khóa tài khoản đang đăng nhập." });
        }
        if ((await userManager.GetRolesAsync(user))
            .Contains("Admin", StringComparer.OrdinalIgnoreCase))
        {
            return BadRequest(new { message = "Không thể khóa tài khoản quản trị hệ thống." });
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync();
        var result = await userManager.SetLockoutEnabledAsync(user, true);
        if (result.Succeeded)
        {
            result = await userManager.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddYears(100));
        }
        if (result.Succeeded)
        {
            result = await userManager.UpdateSecurityStampAsync(user);
        }
        if (!result.Succeeded)
        {
            await transaction.RollbackAsync();
            AddIdentityErrors(result);
            return ValidationFailure("Không thể khóa tài khoản.");
        }

        await transaction.CommitAsync();
        return Ok(new { message = $"Đã khóa tài khoản {user.Email ?? user.UserName}." });
    }

    [HttpGet]
    public async Task<IActionResult> Unlock(string id)
    {
        var user = await userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }
        if (!IsLocked(user))
        {
            return BadRequest(new { message = "Tài khoản này hiện không bị khóa." });
        }

        return PartialView("_UnlockModal", CreateLockoutViewModel(user));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Unlock(string id, UserLockoutViewModel model)
    {
        if (!string.Equals(id, model.UserId, StringComparison.Ordinal))
        {
            ModelState.AddModelError(string.Empty, "Thông tin người dùng không hợp lệ.");
            return ValidationFailure("Không thể mở khóa tài khoản.");
        }

        var user = await userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync();
        var result = await userManager.SetLockoutEndDateAsync(user, null);
        if (result.Succeeded)
        {
            result = await userManager.ResetAccessFailedCountAsync(user);
        }
        if (result.Succeeded)
        {
            result = await userManager.UpdateSecurityStampAsync(user);
        }
        if (!result.Succeeded)
        {
            await transaction.RollbackAsync();
            AddIdentityErrors(result);
            return ValidationFailure("Không thể mở khóa tài khoản.");
        }

        await transaction.CommitAsync();
        return Ok(new { message = $"Đã mở khóa tài khoản {user.Email ?? user.UserName}." });
    }

    private async Task<UserManagementListViewModel> BuildListAsync(string? searchTerm, int page)
    {
        var normalizedSearch = searchTerm?.Trim() ?? string.Empty;
        var query = userManager.Users.AsNoTracking();
        if (normalizedSearch.Length > 0)
        {
            query = query.Where(user =>
                (user.Email != null && user.Email.Contains(normalizedSearch)) ||
                (user.UserName != null && user.UserName.Contains(normalizedSearch)) ||
                (from userRole in dbContext.UserRoles
                 join role in dbContext.Roles on userRole.RoleId equals role.Id
                 where userRole.UserId == user.Id
                 select role.Name).Any(roleName =>
                    roleName != null && roleName.Contains(normalizedSearch)));
        }

        var totalItems = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalItems / (double)PageSize));
        var currentPage = Math.Clamp(page, 1, totalPages);
        var users = await query
            .OrderBy(user => user.Email)
            .ThenBy(user => user.Id)
            .Skip((currentPage - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();
        var currentUserId = userManager.GetUserId(User);
        var rows = new List<UserManagementRowViewModel>(users.Count);

        foreach (var user in users)
        {
            var roles = await userManager.GetRolesAsync(user);
            rows.Add(new UserManagementRowViewModel
            {
                Id = user.Id,
                Email = user.Email ?? user.UserName ?? string.Empty,
                RoleNames = string.Join(", ", roles.OrderBy(role => role, StringComparer.OrdinalIgnoreCase)),
                EmailConfirmed = user.EmailConfirmed,
                IsLocked = IsLocked(user),
                IsCurrentUser = string.Equals(currentUserId, user.Id, StringComparison.Ordinal),
                IsAdmin = roles.Contains("Admin", StringComparer.OrdinalIgnoreCase)
            });
        }

        return new UserManagementListViewModel
        {
            SearchTerm = normalizedSearch,
            CurrentPage = currentPage,
            TotalPages = totalPages,
            TotalItems = totalItems,
            Items = rows
        };
    }

    private async Task<UserRoleAssignmentViewModel> BuildRoleAssignmentAsync(
        IdentityUser user,
        IEnumerable<string>? selectedRoles = null)
    {
        var selectedRoleNames = selectedRoles?.ToHashSet(StringComparer.OrdinalIgnoreCase)
            ?? (await userManager.GetRolesAsync(user)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var roles = await roleManager.Roles
            .AsNoTracking()
            .Where(role => role.Name != null)
            .OrderBy(role => role.Name)
            .Select(role => role.Name!)
            .ToListAsync();

        return new UserRoleAssignmentViewModel
        {
            UserId = user.Id,
            Email = user.Email ?? user.UserName ?? string.Empty,
            SelectedRoles = roles.Where(selectedRoleNames.Contains).ToList(),
            Roles = roles.Select(role => new UserRoleOptionViewModel
            {
                Name = role,
                IsSelected = selectedRoleNames.Contains(role)
            }).ToArray()
        };
    }

    private static UserLockoutViewModel CreateLockoutViewModel(IdentityUser user)
    {
        return new UserLockoutViewModel
        {
            UserId = user.Id,
            Email = user.Email ?? user.UserName ?? string.Empty
        };
    }

    private static bool IsLocked(IdentityUser user)
    {
        return user.LockoutEnabled &&
               user.LockoutEnd.HasValue &&
               user.LockoutEnd.Value > DateTimeOffset.UtcNow;
    }

    private void AddIdentityErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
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
