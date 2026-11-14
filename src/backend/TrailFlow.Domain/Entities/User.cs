using TrailFlow.Domain.Common;

namespace TrailFlow.Domain.Entities;

public class User : BaseEntity
{
    public string PhoneNumber { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string PasswordHash { get; set; } = string.Empty;
    public string? QuickPinHash { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<ShopUser> ShopUsers { get; set; } = new List<ShopUser>();
}

