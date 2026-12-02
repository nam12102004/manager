using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using AutoMapper;
using DebtManager.Application.Common;
using DebtManager.Application.Common.Exceptions;
using DebtManager.Application.DTOs.Owners;
using DebtManager.Application.Interfaces;
using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Domain.Entities;

namespace DebtManager.Application.Services;

public class OwnerService : IOwnerService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static readonly string[] WarehousePalette =
        ["primary", "info", "purple", "warning", "success", "danger", "teal"];

    private const string DefaultStoreName = "KHO HÀNG & PHÂN PHỐI TỔNG HỢP";
    private const string DefaultStorePhone = "0988.123.456";
    private const string DefaultStoreAddress = "123 Đường Số 7, KCN Vĩnh Lộc, Bình Chánh, TP.HCM";
    private const string DefaultBankName = "MB";
    private const string DefaultBankAccount = "0988123456";
    private const string DefaultAccountHolder = "NGUYEN VAN ADMIN";

    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;
    private readonly IAuditService _auditService;
    private readonly ICurrentUserService _currentUser;

    public OwnerService(
        IUnitOfWork uow,
        IMapper mapper,
        IAuditService auditService,
        ICurrentUserService currentUser)
    {
        _uow = uow;
        _mapper = mapper;
        _auditService = auditService;
        _currentUser = currentUser;
    }

    public async Task<OwnerDto> GetOwnerInfoAsync(CancellationToken ct = default)
    {
        var owner = await EnsureOwnerEntityAsync(ct);
        return _mapper.Map<OwnerDto>(owner);
    }

    public async Task<OwnerDto> UpdateOwnerInfoAsync(UpdateOwnerDto dto, CancellationToken ct = default)
    {
        var owner = await _uow.Owners.GetFirstAsync(ct);
        if (owner == null)
        {
            owner = new Owner
            {
                Info = dto.Info.Trim(),
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            await _uow.Owners.AddAsync(owner, ct);
        }
        else
        {
            owner.Info = dto.Info.Trim();
            owner.UpdatedAt = DateTime.UtcNow;
            _uow.Owners.Update(owner);
        }

        await _uow.SaveChangesAsync(ct);

        return _mapper.Map<OwnerDto>(owner);
    }

    public async Task<StoreSettingsDto> GetStoreSettingsAsync(CancellationToken ct = default)
    {
        var owner = await EnsureOwnerEntityAsync(ct);
        return ParseStoreSettings(owner.Info);
    }

    public async Task<StoreSettingsDto> UpdateStoreSettingsAsync(UpdateStoreSettingsDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.StoreName))
        {
            throw new ValidationException("Tên cửa hàng không được để trống");
        }

        var owner = await EnsureOwnerEntityAsync(ct);
        var current = ParseStoreSettings(owner.Info);
        var warehouses = dto.Warehouses != null && dto.Warehouses.Count > 0
            ? SanitizeWarehouses(dto.Warehouses)
            : current.Warehouses;

        var infoJson = SerializeMergedOwnerInfo(
            owner.Info,
            new StoreSettingsDto
            {
                StoreName = dto.StoreName.Trim(),
                StorePhone = dto.StorePhone?.Trim() ?? string.Empty,
                StoreAddress = dto.StoreAddress?.Trim() ?? string.Empty,
                BankName = dto.BankName?.Trim() ?? string.Empty,
                BankAccount = dto.BankAccount?.Trim() ?? string.Empty,
                AccountHolder = dto.AccountHolder?.Trim() ?? string.Empty,
                Warehouses = warehouses
            });

        owner.Info = infoJson;
        owner.UpdatedAt = DateTime.UtcNow;
        _uow.Owners.Update(owner);
        await _uow.SaveChangesAsync(ct);

        await _auditService.SafeLogAsync(
            _currentUser,
            "UPDATE_SETTINGS",
            "Owner",
            "STORE-CONFIG",
            "Cài đặt Cửa hàng & VietQR",
            $"Cập nhật thông tin cửa hàng: {dto.StoreName.Trim()}, TK ngân hàng: {dto.BankName?.Trim()} - {dto.BankAccount?.Trim()} ({dto.AccountHolder?.Trim()})",
            ct);

        return ParseStoreSettings(owner.Info);
    }

    public async Task<List<WarehouseConfigDto>> GetWarehousesAsync(CancellationToken ct = default)
    {
        var settings = await GetStoreSettingsAsync(ct);
        return settings.Warehouses;
    }

    public async Task<List<WarehouseConfigDto>> AddWarehouseAsync(CreateWarehouseDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.Name))
        {
            throw new ValidationException("Tên kho không được để trống");
        }

        var owner = await EnsureOwnerEntityAsync(ct);
        var settings = ParseStoreSettings(owner.Info);
        var currentWarehouses = settings.Warehouses;
        var trimmedName = dto.Name.Trim();

        if (currentWarehouses.Any(w => w.Name.Equals(trimmedName, StringComparison.OrdinalIgnoreCase)))
        {
            throw new BusinessRuleException($"Đã có kho mang tên \"{trimmedName}\" trong hệ thống");
        }

        var maxNum = 3;
        foreach (var w in currentWarehouses)
        {
            var match = Regex.Match(w.Id, @"^warehouse(\d+)$", RegexOptions.IgnoreCase);
            if (match.Success && int.TryParse(match.Groups[1].Value, out var num) && num > maxNum)
            {
                maxNum = num;
            }
        }

        var nextNum = maxNum + 1;
        var finalId = $"warehouse{nextNum}";
        var suffix = 1;
        while (currentWarehouses.Any(w => w.Id.Equals(finalId, StringComparison.OrdinalIgnoreCase)))
        {
            finalId = $"warehouse{nextNum}_{suffix++}";
        }

        var assignedColor = !string.IsNullOrWhiteSpace(dto.Color)
            ? dto.Color.Trim()
            : WarehousePalette[currentWarehouses.Count % WarehousePalette.Length];

        var newWarehouse = new WarehouseConfigDto
        {
            Id = finalId,
            Name = trimmedName,
            ShortName = string.IsNullOrWhiteSpace(dto.ShortName) ? trimmedName : dto.ShortName.Trim(),
            Color = assignedColor,
            Address = dto.Address?.Trim() ?? string.Empty,
            Note = dto.Note?.Trim() ?? string.Empty
        };

        var updated = new List<WarehouseConfigDto>(currentWarehouses) { newWarehouse };
        settings.Warehouses = updated;

        owner.Info = SerializeMergedOwnerInfo(owner.Info, settings);
        owner.UpdatedAt = DateTime.UtcNow;
        _uow.Owners.Update(owner);
        await _uow.SaveChangesAsync(ct);

        await _auditService.SafeLogAsync(
            _currentUser,
            "CREATE_WAREHOUSE",
            "Warehouse",
            finalId,
            newWarehouse.Name,
            $"Thêm mới kho hàng: {newWarehouse.Name} (Mã: {finalId})",
            ct);

        return updated;
    }

    public async Task<List<WarehouseConfigDto>> UpdateWarehouseAsync(string id, UpdateWarehouseDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.Name))
        {
            throw new ValidationException("Tên kho không được để trống");
        }

        var owner = await EnsureOwnerEntityAsync(ct);
        var settings = ParseStoreSettings(owner.Info);
        var currentWarehouses = settings.Warehouses;
        var target = currentWarehouses.FirstOrDefault(w => w.Id.Equals(id, StringComparison.OrdinalIgnoreCase))
            ?? throw new NotFoundException($"Không tìm thấy kho với mã {id}");

        var oldName = target.Name;
        var trimmedName = dto.Name.Trim();

        if (currentWarehouses.Any(w => !w.Id.Equals(target.Id, StringComparison.OrdinalIgnoreCase) && w.Name.Equals(trimmedName, StringComparison.OrdinalIgnoreCase)))
        {
            throw new BusinessRuleException($"Tên kho \"{trimmedName}\" đã được sử dụng cho một kho khác");
        }

        target.Name = trimmedName;
        target.ShortName = string.IsNullOrWhiteSpace(dto.ShortName) ? trimmedName : dto.ShortName.Trim();
        if (!string.IsNullOrWhiteSpace(dto.Color)) target.Color = dto.Color.Trim();
        if (dto.Address != null) target.Address = dto.Address.Trim();
        if (dto.Note != null) target.Note = dto.Note.Trim();

        owner.Info = SerializeMergedOwnerInfo(owner.Info, settings);
        owner.UpdatedAt = DateTime.UtcNow;
        _uow.Owners.Update(owner);
        await _uow.SaveChangesAsync(ct);

        await _auditService.SafeLogAsync(
            _currentUser,
            "UPDATE_WAREHOUSE",
            "Warehouse",
            target.Id,
            trimmedName,
            $"Cập nhật thông tin kho: Đổi tên từ \"{oldName}\" thành \"{trimmedName}\"",
            ct);

        return currentWarehouses;
    }

    public async Task<List<WarehouseConfigDto>> DeleteWarehouseAsync(string id, CancellationToken ct = default)
    {
        if (id.Equals("warehouse1", StringComparison.OrdinalIgnoreCase))
        {
            throw new BusinessRuleException("Không thể xóa kho chính mặc định của hệ thống");
        }

        var owner = await EnsureOwnerEntityAsync(ct);
        var settings = ParseStoreSettings(owner.Info);
        var currentWarehouses = settings.Warehouses;
        var target = currentWarehouses.FirstOrDefault(w => w.Id.Equals(id, StringComparison.OrdinalIgnoreCase))
            ?? throw new NotFoundException($"Không tìm thấy kho với mã {id}");

        if (currentWarehouses.Count <= 1)
        {
            throw new BusinessRuleException("Hệ thống phải có ít nhất một kho hoạt động");
        }

        var updated = currentWarehouses.Where(w => !w.Id.Equals(target.Id, StringComparison.OrdinalIgnoreCase)).ToList();
        settings.Warehouses = updated;

        owner.Info = SerializeMergedOwnerInfo(owner.Info, settings);
        owner.UpdatedAt = DateTime.UtcNow;
        _uow.Owners.Update(owner);
        await _uow.SaveChangesAsync(ct);

        await _auditService.SafeLogAsync(
            _currentUser,
            "DELETE_WAREHOUSE",
            "Warehouse",
            target.Id,
            target.Name,
            $"Xóa kho hàng: {target.Name} (Mã: {target.Id})",
            ct);

        return updated;
    }

    private async Task<Owner> EnsureOwnerEntityAsync(CancellationToken ct)
    {
        var owner = await _uow.Owners.GetFirstAsync(ct);
        if (owner == null)
        {
            owner = new Owner
            {
                Info = "CỬA HÀNG - VUI LÒNG CẬP NHẬT THÔNG TIN TÀI KHOẢN",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            await _uow.Owners.AddAsync(owner, ct);
            await _uow.SaveChangesAsync(ct);
        }
        return owner;
    }

    private static List<WarehouseConfigDto> GetDefaultWarehouses() =>
    [
        new() { Id = "warehouse1", Name = "Kho 1 (Mặc định)", ShortName = "Kho 1", Color = "primary" },
        new() { Id = "warehouse2", Name = "Kho 2", ShortName = "Kho 2", Color = "info" },
        new() { Id = "warehouse3", Name = "Kho 3", ShortName = "Kho 3", Color = "purple" }
    ];

    private static List<WarehouseConfigDto> SanitizeWarehouses(IEnumerable<WarehouseConfigDto>? items)
    {
        var valid = (items ?? Enumerable.Empty<WarehouseConfigDto>())
            .Where(w => w != null && !string.IsNullOrWhiteSpace(w.Id) && !string.IsNullOrWhiteSpace(w.Name))
            .Select(w => new WarehouseConfigDto
            {
                Id = w.Id.Trim(),
                Name = w.Name.Trim(),
                ShortName = string.IsNullOrWhiteSpace(w.ShortName) ? w.Name.Trim() : w.ShortName.Trim(),
                Color = string.IsNullOrWhiteSpace(w.Color) ? "primary" : w.Color.Trim(),
                Address = w.Address?.Trim() ?? string.Empty,
                Note = w.Note?.Trim() ?? string.Empty
            })
            .ToList();

        return valid.Count > 0 ? valid : GetDefaultWarehouses();
    }

    private static StoreSettingsDto ParseStoreSettings(string? rawInfo)
    {
        if (string.IsNullOrWhiteSpace(rawInfo))
        {
            return CreateDefaultStoreSettings(string.Empty);
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<StoreSettingsPayload>(rawInfo, JsonOptions);
            if (parsed == null)
            {
                return CreateDefaultStoreSettings(rawInfo);
            }

            return new StoreSettingsDto
            {
                StoreName = !string.IsNullOrWhiteSpace(parsed.StoreName) ? parsed.StoreName : DefaultStoreName,
                StorePhone = !string.IsNullOrWhiteSpace(parsed.StorePhone) ? parsed.StorePhone : DefaultStorePhone,
                StoreAddress = !string.IsNullOrWhiteSpace(parsed.StoreAddress) ? parsed.StoreAddress : DefaultStoreAddress,
                BankName = !string.IsNullOrWhiteSpace(parsed.BankName) ? parsed.BankName : DefaultBankName,
                BankAccount = !string.IsNullOrWhiteSpace(parsed.BankAccount) ? parsed.BankAccount : DefaultBankAccount,
                AccountHolder = !string.IsNullOrWhiteSpace(parsed.AccountHolder) ? parsed.AccountHolder : DefaultAccountHolder,
                Warehouses = SanitizeWarehouses(parsed.Warehouses),
                RawInfo = rawInfo
            };
        }
        catch
        {
            var fallback = CreateDefaultStoreSettings(rawInfo);
            fallback.StoreName = rawInfo;
            return fallback;
        }
    }

    private static StoreSettingsDto CreateDefaultStoreSettings(string rawInfo) => new()
    {
        StoreName = DefaultStoreName,
        StorePhone = DefaultStorePhone,
        StoreAddress = DefaultStoreAddress,
        BankName = DefaultBankName,
        BankAccount = DefaultBankAccount,
        AccountHolder = DefaultAccountHolder,
        Warehouses = GetDefaultWarehouses(),
        RawInfo = rawInfo
    };

    private static string SerializeMergedOwnerInfo(string? existingRawInfo, StoreSettingsDto settings)
    {
        JsonObject obj;
        try
        {
            obj = !string.IsNullOrWhiteSpace(existingRawInfo) && JsonNode.Parse(existingRawInfo) is JsonObject parsed
                ? parsed
                : new JsonObject();
        }
        catch
        {
            obj = new JsonObject();
        }

        obj["storeName"] = settings.StoreName;
        obj["storePhone"] = settings.StorePhone;
        obj["storeAddress"] = settings.StoreAddress;
        obj["bankName"] = settings.BankName;
        obj["bankAccount"] = settings.BankAccount;
        obj["accountHolder"] = settings.AccountHolder;
        obj["warehouses"] = JsonSerializer.SerializeToNode(settings.Warehouses, JsonOptions);

        return obj.ToJsonString(JsonOptions);
    }

    private sealed class StoreSettingsPayload
    {
        public string? StoreName { get; set; }
        public string? StorePhone { get; set; }
        public string? StoreAddress { get; set; }
        public string? BankName { get; set; }
        public string? BankAccount { get; set; }
        public string? AccountHolder { get; set; }
        public List<WarehouseConfigDto>? Warehouses { get; set; }
    }
}
