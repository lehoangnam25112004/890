using _890.Data;
using _890.Services;
using _890.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace _890.Controllers;

[Authorize(Roles = "Admin")]
public class PermissionController(
    ApplicationDbContext dbContext,
    RoleManager<IdentityRole> roleManager,
    ControllerActionCatalog actionCatalog,
    RolePermissionService permissionService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? roleId)
    {
        var roles = await roleManager.Roles
            .AsNoTracking()
            .OrderBy(role => role.Name)
            .Select(role => new RoleOptionViewModel
            {
                Id = role.Id,
                Name = role.Name!
            })
            .ToListAsync();

        var selectedRole = roles.FirstOrDefault(role => role.Id == roleId)
            ?? roles.FirstOrDefault(role =>
                string.Equals(role.Name, "User", StringComparison.OrdinalIgnoreCase))
            ?? roles.FirstOrDefault();

        if (selectedRole is null)
        {
            return View(new PermissionManagementViewModel { Roles = roles });
        }

        var role = await roleManager.FindByIdAsync(selectedRole.Id);
        if (role is null)
        {
            return NotFound();
        }

        await permissionService.EnsureRolePermissionsAsync(role);
        var allowedKeys = await dbContext.RolePermissions
            .AsNoTracking()
            .Where(permission => permission.RoleId == role.Id && permission.IsAllowed)
            .Select(permission => permission.ControllerName + ":" + permission.ActionName)
            .ToHashSetAsync();
        var groups = actionCatalog.GetActions()
            .GroupBy(action => action.ControllerName)
            .Select(group => new RolePermissionGroupViewModel
            {
                ControllerName = group.Key,
                Actions = group.Select(action => new RolePermissionActionViewModel
                {
                    Key = action.Key,
                    ActionName = action.ActionName,
                    IsAllowed = allowedKeys.Contains(action.Key)
                }).ToList()
            })
            .ToList();

        return View(new PermissionManagementViewModel
        {
            SelectedRoleId = role.Id,
            SelectedRoleName = role.Name!,
            IsAdminRole = string.Equals(role.Name, "Admin", StringComparison.OrdinalIgnoreCase),
            Roles = roles,
            Groups = groups
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(UpdateRolePermissionsViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(new { message = "Thông tin vai trò không hợp lệ." });
        }

        var role = await roleManager.FindByIdAsync(model.RoleId);
        if (role is null)
        {
            return NotFound();
        }

        if (string.Equals(role.Name, "Admin", StringComparison.OrdinalIgnoreCase))
        {
            TempData["ErrorMessage"] = "Vai trò Admin luôn có toàn quyền và không thể thay đổi.";
            return RedirectToAction(nameof(Index), new { roleId = role.Id });
        }

        var knownActions = actionCatalog.GetActions()
            .ToDictionary(action => action.Key, StringComparer.Ordinal);
        var selectedKeys = model.SelectedActions
            .Distinct(StringComparer.Ordinal)
            .ToHashSet(StringComparer.Ordinal);
        if (selectedKeys.Any(key => !knownActions.ContainsKey(key)))
        {
            return BadRequest(new { message = "Danh sách chức năng chứa hành động không hợp lệ." });
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync();
        await permissionService.EnsureRolePermissionsAsync(role);
        var permissions = await dbContext.RolePermissions
            .Where(permission => permission.RoleId == role.Id)
            .ToListAsync();
        foreach (var permission in permissions)
        {
            permission.IsAllowed = selectedKeys.Contains(
                $"{permission.ControllerName}:{permission.ActionName}");
        }

        await dbContext.SaveChangesAsync();
        await transaction.CommitAsync();
        TempData["StatusMessage"] = $"Đã cập nhật quyền cho vai trò {role.Name}.";
        return RedirectToAction(nameof(Index), new { roleId = role.Id });
    }
}
