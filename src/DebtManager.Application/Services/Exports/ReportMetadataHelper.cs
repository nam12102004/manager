using System.Globalization;
using DebtManager.Application.DTOs.Exports;
using DebtManager.Application.Interfaces.Repositories;

namespace DebtManager.Application.Services.Exports;

internal static class ReportMetadataHelper
{
    internal static List<string> GetDefaultDetailColumns(string rType)
    {
        return rType.ToLowerInvariant() switch
        {
            "inout" => new List<string>
            {
                "STT", "Ngày chứng từ", "Loại nghiệp vụ", "Số chứng từ", "Kho hàng", "Mã SKU", "Tên sản phẩm", "ĐVT",
                "Loại đối tác", "Đối tác", "SL Nhập", "Đơn giá nhập", "Thành tiền nhập", "SL Xuất", "Đơn giá xuất", "Doanh số xuất"
            },
            "cashflow" => new List<string>
            {
                "STT", "Ngày ghi nhận", "Loại chứng từ", "Số phiếu", "Loại đối tác", "Mã đối tác", "Tên đối tác",
                "Phương thức", "Tiền thu (VNĐ)", "Tiền chi (VNĐ)", "Ghi chú / Diễn giải"
            },
            "debt" => new List<string>
            {
                "STT", "Thời gian", "Loại đối tác", "Mã đối tác", "Tên đối tác", "Loại chứng từ", "Số chứng từ",
                "Diễn giải", "Nợ tăng (VNĐ)", "Nợ giảm (VNĐ)", "Dư nợ sau GD (VNĐ)"
            },
            "inventory" => new List<string>
            {
                "STT", "Kho hàng", "Mã SKU", "Tên sản phẩm", "Danh mục", "ĐVT", "Số lượng tồn", "Định mức tối thiểu",
                "Đơn giá vốn", "Giá trị tồn", "Trạng thái"
            },
            "purchases" => new List<string>
            {
                "Ngày chứng từ", "Số phiếu", "Mã NCC", "Nhà cung cấp", "Kho nhập", "Mã SKU", "Tên sản phẩm", "ĐVT",
                "Số lượng", "Đơn giá nhập", "Thành tiền", "Ghi chú"
            },
            _ => new List<string>
            {
                "Ngày chứng từ", "Số phiếu", "Nhân viên", "Mã KH", "Khách hàng", "Kho xuất", "Mã SKU", "Tên sản phẩm", "ĐVT",
                "Số lượng", "Đơn giá", "Thành tiền", "Ghi chú"
            }
        };
    }

    internal static string FormatWarehouseLabel(string wh)
    {
        if (string.IsNullOrWhiteSpace(wh)) return "Kho";
        var lower = wh.ToLowerInvariant().Trim();
        if (lower == "warehouse1" || lower == "kho_1" || lower == "kho1") return "Kho 1";
        if (lower == "warehouse2" || lower == "kho_2" || lower == "kho2") return "Kho 2";
        if (lower == "warehouse3" || lower == "kho_3" || lower == "kho3") return "Kho 3";
        return wh;
    }

    internal static void SetupPreviewColumnMetadata(
        ExcelPreviewResultDto result,
        ExportReportRequestDto req,
        string rType,
        List<string>? activeWarehouses = null)
    {
        var gb = (req.GroupBy ?? "product").ToLowerInvariant();
        var isSupplier = rType == "purchases" || req.PartnerScope == "supplier";
        var partnerHeader = isSupplier ? "Nhà cung cấp" : "Khách hàng";
        var valueHeader = isSupplier ? "Tiền nhập" : "Doanh số";

        var isWhBreakdown = req.BreakdownByWarehouse;
        List<string> whs = new();
        if (isWhBreakdown)
        {
            if (req.Warehouses != null && req.Warehouses.Count > 1)
            {
                whs = req.Warehouses.Distinct().OrderBy(w => w).ToList();
            }
            else if (activeWarehouses != null && activeWarehouses.Count > 1)
            {
                whs = activeWarehouses.Distinct().OrderBy(w => w).ToList();
            }
            if (whs.Count <= 1)
            {
                isWhBreakdown = false;
            }
        }

        result.BreakdownByWarehouse = isWhBreakdown;
        result.Warehouses = whs.Select(FormatWarehouseLabel).ToList();

        if (rType == "sales" || rType == "purchases" || rType == "employee_sales")
        {
            if (gb == "employee")
            {
                result.FixedColumns = new List<string> { "STT", "Nhân viên phụ trách" };
            }
            else if (gb == "employee_product")
            {
                result.FixedColumns = new List<string> { "STT", "Nhân viên phụ trách", "Mã SKU", "Tên sản phẩm", "ĐVT" };
            }
            else if (gb == "employee_partner")
            {
                result.FixedColumns = new List<string> { "STT", "Nhân viên phụ trách", "Mã đối tác", partnerHeader };
            }
            else if (gb == "partner")
            {
                result.FixedColumns = new List<string> { "STT", "Mã đối tác", partnerHeader };
            }
            else if (gb == "partner_product")
            {
                result.FixedColumns = new List<string> { "STT", "Mã đối tác", partnerHeader, "Mã SKU", "Tên sản phẩm", "ĐVT" };
            }
            else if (gb == "product_partner")
            {
                result.FixedColumns = new List<string> { "STT", "Mã SKU", "Tên sản phẩm", "ĐVT", partnerHeader };
            }
            else if (gb == "warehouse_product")
            {
                result.FixedColumns = new List<string> { "STT", "Kho", "Mã SKU", "Tên sản phẩm", "ĐVT" };
            }
            else
            {
                result.FixedColumns = new List<string> { "STT", "Mã SKU", "Tên sản phẩm", "ĐVT" };
            }

            bool hasQty = req.IncludeQuantity;
            bool hasAmt = req.IncludeAmount || req.IncludeRevenue;
            bool hasPrice = req.IncludeAvgPrice || req.IncludePrice;

            if (isWhBreakdown)
            {
                if (hasQty)
                {
                    foreach (var w in whs)
                    {
                        var label = FormatWarehouseLabel(w);
                        result.BucketMetrics.Add(new BucketMetricDto { Key = $"qty_{w}", Label = $"SL ({label})", Suffix = $" SL ({label})" });
                    }
                    result.BucketMetrics.Add(new BucketMetricDto { Key = "qty_tot", Label = "Tổng SL", Suffix = " (Tổng SL)" });
                }
                if (hasAmt)
                {
                    foreach (var w in whs)
                    {
                        var label = FormatWarehouseLabel(w);
                        result.BucketMetrics.Add(new BucketMetricDto { Key = $"amt_{w}", Label = label, Suffix = $" ({label})" });
                    }
                    result.BucketMetrics.Add(new BucketMetricDto { Key = "amt_tot", Label = $"Tổng {valueHeader}", Suffix = $" (Tổng {valueHeader})" });
                }
                if (hasPrice)
                {
                    foreach (var w in whs)
                    {
                        var label = FormatWarehouseLabel(w);
                        result.BucketMetrics.Add(new BucketMetricDto { Key = $"prc_{w}", Label = $"Giá ({label})", Suffix = $" Giá ({label})" });
                    }
                    result.BucketMetrics.Add(new BucketMetricDto { Key = "prc_avg", Label = "Đơn giá TB", Suffix = " (Đơn giá TB)" });
                }

                if (hasQty)
                {
                    foreach (var w in whs)
                    {
                        var label = FormatWarehouseLabel(w);
                        result.TotalColumns.Add($"Tổng SL ({label})");
                    }
                    result.TotalColumns.Add("Tổng Số Lượng");
                }
                if (hasAmt)
                {
                    foreach (var w in whs)
                    {
                        var label = FormatWarehouseLabel(w);
                        result.TotalColumns.Add($"Tổng {valueHeader} ({label})");
                    }
                    result.TotalColumns.Add($"Tổng {valueHeader}");
                }
                if (hasPrice)
                {
                    foreach (var w in whs)
                    {
                        var label = FormatWarehouseLabel(w);
                        result.TotalColumns.Add($"Đơn giá TB ({label})");
                    }
                    result.TotalColumns.Add("Đơn Giá TB Toàn Kỳ");
                }
            }
            else
            {
                if (hasQty)
                {
                    result.BucketMetrics.Add(new BucketMetricDto { Key = "qty", Label = "SL", Suffix = " (SL)" });
                }
                if (hasAmt)
                {
                    result.BucketMetrics.Add(new BucketMetricDto { Key = "amt", Label = valueHeader, Suffix = $" ({valueHeader})" });
                }
                if (hasPrice)
                {
                    result.BucketMetrics.Add(new BucketMetricDto { Key = "prc", Label = "Đơn giá TB", Suffix = " (Đơn giá TB)" });
                }

                if (hasQty) result.TotalColumns.Add("Tổng Số Lượng");
                if (hasAmt) result.TotalColumns.Add($"Tổng {valueHeader}");
                if (hasPrice) result.TotalColumns.Add("Đơn Giá TB Toàn Kỳ");
            }
        }
        else if (rType == "inout")
        {
            if (gb == "warehouse_product")
            {
                result.FixedColumns = new List<string> { "STT", "Mã SKU", "Tên sản phẩm", "ĐVT", "Kho" };
            }
            else
            {
                result.FixedColumns = new List<string> { "STT", "Mã SKU", "Tên sản phẩm", "ĐVT" };
            }

            result.BucketMetrics.Add(new BucketMetricDto { Key = "in_qty", Label = "SL Nhập", Suffix = " Nhập (SL)" });
            if (req.IncludeAmount)
                result.BucketMetrics.Add(new BucketMetricDto { Key = "in_amt", Label = "Tiền nhập", Suffix = " Tiền nhập" });
            result.BucketMetrics.Add(new BucketMetricDto { Key = "out_qty", Label = "SL Xuất", Suffix = " Xuất (SL)" });
            if (req.IncludeAmount)
                result.BucketMetrics.Add(new BucketMetricDto { Key = "out_amt", Label = "Doanh số", Suffix = " Doanh số" });
            result.BucketMetrics.Add(new BucketMetricDto { Key = "diff_qty", Label = "Chênh lệch SL", Suffix = " Chênh lệch SL" });

            result.TotalColumns.Add("Tổng Nhập (SL)");
            if (req.IncludeAmount) result.TotalColumns.Add("Tổng Tiền Nhập");
            result.TotalColumns.Add("Tổng Xuất (SL)");
            if (req.IncludeAmount) result.TotalColumns.Add("Tổng Doanh Số");
            result.TotalColumns.Add("Chênh Lệch SL");
        }
        else if (rType == "cashflow")
        {
            result.FixedColumns = new List<string> { "STT", "Loại đối tác", "Mã đối tác", "Tên đối tác" };
            result.BucketMetrics.Add(new BucketMetricDto { Key = "rec", Label = "Thu", Suffix = " (Thu)" });
            result.BucketMetrics.Add(new BucketMetricDto { Key = "pay", Label = "Chi", Suffix = " (Chi)" });
            result.BucketMetrics.Add(new BucketMetricDto { Key = "net", Label = "Ròng", Suffix = " (Ròng)" });

            result.TotalColumns.Add("Tổng Thu");
            result.TotalColumns.Add("Tổng Chi");
            result.TotalColumns.Add("Ròng Toàn Kỳ");
        }
        else if (rType == "debt")
        {
            if (isWhBreakdown)
            {
                result.FixedColumns = new List<string> { "STT", "Loại", "Mã", "Tên đối tác" };
                if (result.Buckets.Count <= 1)
                {
                    foreach (var w in whs)
                    {
                        var label = FormatWarehouseLabel(w);
                        result.BucketMetrics.Add(new BucketMetricDto { Key = $"dk_{w}", Label = $"{label} (ĐK)", Suffix = $" ({label} ĐK)" });
                        result.BucketMetrics.Add(new BucketMetricDto { Key = $"ck_{w}", Label = $"{label} (CK)", Suffix = $" ({label} CK)" });
                    }
                    result.TotalColumns.Add("Tổng ĐK");
                    result.TotalColumns.Add("Tổng CK");
                }
                else
                {
                    foreach (var w in whs)
                    {
                        var label = FormatWarehouseLabel(w);
                        result.BucketMetrics.Add(new BucketMetricDto { Key = $"dk_{w}", Label = $"{label} (ĐK)", Suffix = $" - {label} (ĐK)" });
                        result.BucketMetrics.Add(new BucketMetricDto { Key = $"ck_{w}", Label = $"{label} (CK)", Suffix = $" - {label} (CK)" });
                    }
                    result.BucketMetrics.Add(new BucketMetricDto { Key = "dk_tot", Label = "Tổng ĐK", Suffix = " (Tổng ĐK)" });
                    result.BucketMetrics.Add(new BucketMetricDto { Key = "ck_tot", Label = "Tổng CK", Suffix = " (Tổng CK)" });

                    foreach (var w in whs)
                    {
                        var label = FormatWarehouseLabel(w);
                        result.TotalColumns.Add($"Tổng {label} (ĐK)");
                        result.TotalColumns.Add($"Tổng {label} (CK)");
                    }
                    result.TotalColumns.Add("Tổng ĐK Toàn Kỳ");
                    result.TotalColumns.Add("Tổng CK Toàn Kỳ");
                }
            }
            else
            {
                result.FixedColumns = new List<string> { "STT", "Loại", "Mã", "Tên đối tác", "Kho" };
                result.BucketMetrics.Add(new BucketMetricDto { Key = "dk", Label = "ĐK", Suffix = " (ĐK)" });
                result.BucketMetrics.Add(new BucketMetricDto { Key = "ck", Label = "CK", Suffix = " (CK)" });

                result.TotalColumns.Add("Tổng ĐK");
                result.TotalColumns.Add("Tổng CK");
            }
        }
        else if (rType == "inventory")
        {
            var isWhRowGroup = gb == "warehouse_product";
            result.FixedColumns = isWhRowGroup
                ? new List<string> { "STT", "Kho", "Mã SKU", "Tên sản phẩm", "Danh mục", "ĐVT" }
                : new List<string> { "STT", "Mã SKU", "Tên sản phẩm", "Danh mục", "ĐVT" };
            result.Buckets = new List<string> { "Tồn kho hiện tại" };
            result.TotalColumns = new List<string>();

            bool hasQty = req.IncludeQuantity;
            bool hasPrice = req.IncludePrice || req.IncludeAvgPrice;
            bool hasAmt = req.IncludeAmount || req.IncludeRevenue;
            if (!hasQty && !hasPrice && !hasAmt) hasQty = true;

            if (isWhBreakdown && !isWhRowGroup)
            {
                if (hasQty)
                {
                    foreach (var w in whs)
                    {
                        var label = FormatWarehouseLabel(w);
                        result.BucketMetrics.Add(new BucketMetricDto { Key = $"stock_{w}", Label = $"Tồn ({label})", Suffix = $" ({label})" });
                    }
                    result.BucketMetrics.Add(new BucketMetricDto { Key = "stock_tot", Label = "Tổng tồn", Suffix = " (Tổng tồn)" });
                }
                if (hasPrice)
                {
                    result.BucketMetrics.Add(new BucketMetricDto { Key = "cost_price", Label = "Đơn giá vốn", Suffix = " (Đơn giá vốn)" });
                }
                if (hasAmt)
                {
                    foreach (var w in whs)
                    {
                        var label = FormatWarehouseLabel(w);
                        result.BucketMetrics.Add(new BucketMetricDto { Key = $"val_{w}", Label = $"Giá trị ({label})", Suffix = $" Giá trị ({label})" });
                    }
                    result.BucketMetrics.Add(new BucketMetricDto { Key = "stock_val", Label = "Tổng giá trị tồn", Suffix = " (Giá trị tồn)" });
                }
            }
            else
            {
                if (hasQty)
                {
                    result.BucketMetrics.Add(new BucketMetricDto { Key = "stock_tot", Label = "Số lượng tồn", Suffix = " (Tồn kho)" });
                }
                if (hasPrice)
                {
                    result.BucketMetrics.Add(new BucketMetricDto { Key = "cost_price", Label = "Đơn giá vốn", Suffix = " (Đơn giá vốn)" });
                }
                if (hasAmt)
                {
                    result.BucketMetrics.Add(new BucketMetricDto { Key = "stock_val", Label = "Giá trị tồn", Suffix = " (Giá trị tồn)" });
                }
            }

            result.BucketMetrics.Add(new BucketMetricDto { Key = "status", Label = "Trạng thái", Suffix = " (Trạng thái)" });
        }
    }


    internal static string GetReportTitle(ExportReportRequestDto req)
    {
        return req.ReportType.ToLowerInvariant() switch
        {
            "purchases" => "báo cáo nhập hàng",
            "inventory" => "báo cáo tồn kho hiện tại",
            "inout" => "báo cáo nhập xuất sản phẩm",
            "cashflow" => "báo cáo thu chi",
            "debt" => string.Equals(req.DebtMode, "in_period", StringComparison.OrdinalIgnoreCase)
                ? "báo cáo công nợ phát sinh trong kỳ"
                : "báo cáo công nợ từ đầu (lũy kế)",
            "employee_sales" => "báo cáo doanh số nhân viên",
            _ => (req.GroupBy?.ToLowerInvariant().StartsWith("employee") == true
                ? "báo cáo doanh số nhân viên"
                : "báo cáo xuất bán hàng")
        };
    }

    internal static string GetFileNamePrefix(string reportType, string? debtMode = null)
    {
        return reportType.ToLowerInvariant() switch
        {
            "purchases" => "BaoCao_NhapHang",
            "inventory" => "BaoCao_TonKho_HienTai",
            "inout" => "BaoCao_NhapXuat_SP",
            "cashflow" => "BaoCao_ThuChi",
            "debt" => string.Equals(debtMode, "in_period", StringComparison.OrdinalIgnoreCase)
                ? "BaoCao_CongNo_PhatSinh"
                : "BaoCao_CongNo_TuDau",
            "employee_sales" => "BaoCao_DoanhSo_NhanVien",
            _ => "BaoCao_XuatHang"
        };
    }

    // ==========================================
    // 1. SALES REPORT (Xuất Bán Hàng)
    // ==========================================

    internal static (string MainUnit, decimal ConversionRate, decimal DisplayCost) GetProductPrimaryUnitInfo(Domain.Entities.Product p)
    {
        var mainUnit = !string.IsNullOrWhiteSpace(p.Uom) ? p.Uom.Trim() : "Cái";
        decimal rate = 1m;
        if (p.Units != null && p.Units.Count > 0)
        {
            var matched = p.Units.FirstOrDefault(u => u.UnitName.Trim().Equals(mainUnit, StringComparison.OrdinalIgnoreCase));
            if (matched != null && matched.ConversionRate > 0)
            {
                rate = matched.ConversionRate;
            }
        }
        decimal displayCost = rate > 1 ? p.UnitCost * rate : p.UnitCost;
        return (mainUnit, rate, displayCost);
    }

    internal static decimal ConvertBaseQtyToMainUnit(decimal baseQty, decimal rate)
    {
        if (rate <= 1m) return baseQty;
        return Math.Round(baseQty / rate, 2);
    }


    internal static string FormatPaymentMethod(string? m)
    {
        return (m ?? "").ToLowerInvariant() switch
        {
            "cash" or "tien_mat" => "Tiền mặt",
            "bank" or "chuyen_khoan" or "transfer" => "Chuyển khoản",
            "debt" or "cong_no" => "Ghi nợ",
            _ => string.IsNullOrWhiteSpace(m) ? "Tiền mặt" : m
        };
    }

    internal static string FormatSourceType(string? sourceType)
    {
        return (sourceType ?? "").ToLowerInvariant() switch
        {
            "export" => "Xuất bán",
            "import" => "Nhập hàng",
            "receipt" => "Thu tiền",
            "payment" => "Chi tiền",
            "init" => "Số dư đầu",
            "manual_adjustment" => "Điều chỉnh nợ",
            "export_cancelled" => "Hủy phiếu xuất",
            "import_cancelled" => "Hủy phiếu nhập",
            _ => sourceType ?? "Giao dịch"
        };
    }

    // ==========================================
    // HELPER: Generate standard matrix rows (Sales / Purchases)
    // ==========================================
}
