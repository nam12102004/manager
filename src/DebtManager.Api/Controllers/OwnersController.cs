using DebtManager.Api.Common;
using DebtManager.Application.Common;
using DebtManager.Application.DTOs.Owners;
using DebtManager.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace DebtManager.Api.Controllers;

public class OwnersController : BaseApiController
{
    private readonly IOwnerService _ownerService;

    public OwnersController(IOwnerService ownerService)
    {
        _ownerService = ownerService;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<OwnerDto>>> GetOwner(CancellationToken ct)
        => Success(await _ownerService.GetOwnerInfoAsync(ct));

    [HttpPut]
    public async Task<ActionResult<ApiResponse<OwnerDto>>> UpdateOwner(
        [FromBody] UpdateOwnerDto dto,
        CancellationToken ct)
        => Success(await _ownerService.UpdateOwnerInfoAsync(dto, ct), "Cập nhật thông tin chủ tài khoản thành công");

    [HttpGet("settings")]
    public async Task<ActionResult<ApiResponse<StoreSettingsDto>>> GetSettings(CancellationToken ct)
        => Success(await _ownerService.GetStoreSettingsAsync(ct));

    [HttpPut("settings")]
    public async Task<ActionResult<ApiResponse<StoreSettingsDto>>> UpdateSettings(
        [FromBody] UpdateStoreSettingsDto dto,
        CancellationToken ct)
        => Success(await _ownerService.UpdateStoreSettingsAsync(dto, ct), "Cập nhật thông tin cửa hàng thành công");

    [HttpGet("warehouses")]
    public async Task<ActionResult<ApiResponse<List<WarehouseConfigDto>>>> GetWarehouses(CancellationToken ct)
        => Success(await _ownerService.GetWarehousesAsync(ct));

    [HttpPost("warehouses")]
    public async Task<ActionResult<ApiResponse<List<WarehouseConfigDto>>>> AddWarehouse(
        [FromBody] CreateWarehouseDto dto,
        CancellationToken ct)
        => Success(await _ownerService.AddWarehouseAsync(dto, ct), "Thêm mới kho hàng thành công");

    [HttpPut("warehouses/{id}")]
    public async Task<ActionResult<ApiResponse<List<WarehouseConfigDto>>>> UpdateWarehouse(
        string id,
        [FromBody] UpdateWarehouseDto dto,
        CancellationToken ct)
        => Success(await _ownerService.UpdateWarehouseAsync(id, dto, ct), "Cập nhật kho hàng thành công");

    [HttpDelete("warehouses/{id}")]
    public async Task<ActionResult<ApiResponse<List<WarehouseConfigDto>>>> DeleteWarehouse(
        string id,
        CancellationToken ct)
        => Success(await _ownerService.DeleteWarehouseAsync(id, ct), "Xóa kho hàng thành công");
}
