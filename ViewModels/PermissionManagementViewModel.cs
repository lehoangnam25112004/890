using System.ComponentModel.DataAnnotations;

namespace _890.ViewModels;

public class PermissionManagementViewModel
{
    public string SelectedRoleId { get; set; } = string.Empty;

    public string SelectedRoleName { get; set; } = string.Empty;

    public bool IsAdminRole { get; set; }

    public IReadOnlyList<RoleOptionViewModel> Roles { get; set; } = [];

    public IReadOnlyList<RolePermissionGroupViewModel> Groups { get; set; } = [];
}

public class RoleOptionViewModel
{
    public string Id { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;
}

public class RolePermissionGroupViewModel
{
    public string ControllerName { get; set; } = string.Empty;

    public IReadOnlyList<RolePermissionActionViewModel> Actions { get; set; } = [];
}

public class RolePermissionActionViewModel
{
    public string Key { get; set; } = string.Empty;

    public string ActionName { get; set; } = string.Empty;

    public bool IsAllowed { get; set; }
}

public class UpdateRolePermissionsViewModel
{
    [Required]
    public string RoleId { get; set; } = string.Empty;

    public List<string> SelectedActions { get; set; } = [];
}
