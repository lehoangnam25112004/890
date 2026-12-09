using System.ComponentModel.DataAnnotations;

namespace _890.ViewModels;

public class RoleManagementListViewModel
{
    public string SearchTerm { get; set; } = string.Empty;

    public int CurrentPage { get; set; }

    public int TotalPages { get; set; }

    public int TotalItems { get; set; }

    public IReadOnlyList<RoleManagementRowViewModel> Items { get; set; } = [];
}

public class RoleManagementRowViewModel
{
    public string Id { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public int UserCount { get; init; }

    public bool IsSystemRole { get; init; }
}

public class RoleFormViewModel
{
    public string? Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên vai trò.")]
    [StringLength(256, ErrorMessage = "Tên vai trò không được vượt quá 256 ký tự.")]
    [Display(Name = "Tên vai trò")]
    public string Name { get; set; } = string.Empty;
}

public class RoleDetailViewModel
{
    public string Id { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public int UserCount { get; init; }

    public bool IsSystemRole { get; init; }
}

public class RoleDeleteViewModel
{
    public string Id { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public int UserCount { get; init; }

    public bool IsSystemRole { get; init; }
}

public class UserManagementListViewModel
{
    public string SearchTerm { get; set; } = string.Empty;

    public int CurrentPage { get; set; }

    public int TotalPages { get; set; }

    public int TotalItems { get; set; }

    public IReadOnlyList<UserManagementRowViewModel> Items { get; set; } = [];
}

public class UserManagementRowViewModel
{
    public string Id { get; init; } = string.Empty;

    public string Email { get; init; } = string.Empty;

    public string RoleNames { get; init; } = string.Empty;

    public bool EmailConfirmed { get; init; }

    public bool IsLocked { get; init; }

    public bool IsCurrentUser { get; init; }

    public bool IsAdmin { get; init; }
}

public class UserDetailViewModel
{
    public string Id { get; init; } = string.Empty;

    public string Email { get; init; } = string.Empty;

    public bool EmailConfirmed { get; init; }

    public bool IsLocked { get; init; }

    public IReadOnlyList<string> RoleNames { get; init; } = [];
}

public class UserRoleAssignmentViewModel
{
    public string UserId { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public List<string> SelectedRoles { get; set; } = [];

    public IReadOnlyList<UserRoleOptionViewModel> Roles { get; set; } = [];
}

public class UserRoleOptionViewModel
{
    public string Name { get; init; } = string.Empty;

    public bool IsSelected { get; init; }
}

public class UserLockoutViewModel
{
    public string UserId { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;
}
