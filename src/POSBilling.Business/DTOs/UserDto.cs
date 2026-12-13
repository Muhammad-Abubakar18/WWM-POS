using POSBilling.Common.Enums;

namespace POSBilling.Business.DTOs;

public record UserDto(
    int Id,
    string Username,
    string FullName,
    string? Email,
    string? Phone,
    UserRole Role,
    bool IsActive,
    DateTime? LastLoginAt,
    string? AllowedTabs = null
);

public record CreateUserDto(
    string Username,
    string FullName,
    UserRole Role,
    string Password,
    bool IsActive,
    string? AllowedTabs = null
);

public record UpdateUserDto(
    string Username,
    string FullName,
    UserRole Role,
    bool IsActive,
    string? AllowedTabs = null
);
