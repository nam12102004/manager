namespace DebtManager.Application.DTOs.Owners;

public class OwnerDto
{
    public int Id { get; set; }
    public string Info { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class UpdateOwnerDto
{
    public string Info { get; set; } = string.Empty;
}

public class WarehouseConfigDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string ShortName { get; set; } = string.Empty;
    public string Color { get; set; } = "primary";
    public string Address { get; set; } = string.Empty;
    public string Note { get; set; } = string.Empty;
}

public class StoreSettingsDto
{
    public string StoreName { get; set; } = string.Empty;
    public string StorePhone { get; set; } = string.Empty;
    public string StoreAddress { get; set; } = string.Empty;
    public string BankName { get; set; } = string.Empty;
    public string BankAccount { get; set; } = string.Empty;
    public string AccountHolder { get; set; } = string.Empty;
    public List<WarehouseConfigDto> Warehouses { get; set; } = new();
    public string RawInfo { get; set; } = string.Empty;
}

public class UpdateStoreSettingsDto
{
    public string StoreName { get; set; } = string.Empty;
    public string? StorePhone { get; set; }
    public string? StoreAddress { get; set; }
    public string? BankName { get; set; }
    public string? BankAccount { get; set; }
    public string? AccountHolder { get; set; }
    public List<WarehouseConfigDto>? Warehouses { get; set; }
}

public class CreateWarehouseDto
{
    public string Name { get; set; } = string.Empty;
    public string? ShortName { get; set; }
    public string? Color { get; set; }
    public string? Address { get; set; }
    public string? Note { get; set; }
}

public class UpdateWarehouseDto
{
    public string Name { get; set; } = string.Empty;
    public string? ShortName { get; set; }
    public string? Color { get; set; }
    public string? Address { get; set; }
    public string? Note { get; set; }
}
