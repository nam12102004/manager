using DebtManager.Application.Interfaces.Repositories;
using DebtManager.Domain.Common;
using DebtManager.Domain.Entities;

namespace DebtManager.Application.Common;

/// <summary>
/// Manages automatic Receipts/Payments linked to Export and Import vouchers and their debt histories.
/// </summary>
public static class VoucherSettlementHelper
{
    public static async Task CreateExportReceiptAsync(
        IUnitOfWork uow,
        bool isSupplier,
        Customer? customer,
        Supplier? supplier,
        string warehouse,
        string voucherNumber,
        decimal paidAmount,
        DateTime voucherDate,
        string notes,
        CancellationToken ct = default,
        DateTime? historyCreatedAt = null)
    {
        if (paidAmount <= 0) return;

        var receiptNumber = $"PT{voucherDate:yyyyMMdd}-{(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() % 1000000):D6}";
        var receipt = new Receipt
        {
            ReceiptNumber = receiptNumber,
            Date = voucherDate,
            Warehouse = warehouse,
            CustomerId = isSupplier ? null : customer?.Id,
            Customer = isSupplier ? null : customer,
            SupplierId = isSupplier ? supplier?.Id : null,
            Supplier = isSupplier ? supplier : null,
            Amount = paidAmount,
            Method = "cash",
            RelatedVoucherType = "export_voucher",
            RelatedVoucherId = voucherNumber,
            Notes = notes,
            CreatedAt = voucherDate
        };
        await uow.Receipts.AddAsync(receipt, ct);

        await DebtHelper.RecordPartnerDebtChangeAsync(
            uow,
            isSupplier,
            customer?.Id,
            supplier?.Id,
            warehouse,
            -paidAmount,
            DomainConstants.SourceTypes.Receipt,
            DomainConstants.ReferenceTypes.Receipt,
            receiptNumber,
            notes,
            historyCreatedAt ?? voucherDate.AddMilliseconds(1),
            ct);
    }

    public static async Task RemoveLinkedReceiptsAsync(
        IUnitOfWork uow,
        string voucherNumber,
        CancellationToken ct = default)
    {
        var linkedReceipts = await uow.Receipts.GetByRelatedVoucherAsync(voucherNumber, "export_voucher", ct);

        if (linkedReceipts.Count > 0)
        {
            uow.Receipts.RemoveRange(linkedReceipts);
        }
    }

    public static async Task CreateImportPaymentAsync(
        IUnitOfWork uow,
        bool isCustomer,
        Customer? customer,
        Supplier? supplier,
        string warehouse,
        string voucherNumber,
        decimal paidAmount,
        DateTime voucherDate,
        string method,
        string notes,
        CancellationToken ct = default)
    {
        if (paidAmount <= 0) return;

        var paymentNumber = $"PC{voucherDate:yyyyMMdd}-{(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() % 1000000):D6}";
        var payment = new Payment
        {
            PaymentNumber = paymentNumber,
            Date = voucherDate,
            Warehouse = warehouse,
            CustomerId = isCustomer ? customer?.Id : null,
            Customer = isCustomer ? customer : null,
            SupplierId = isCustomer ? null : supplier?.Id,
            Supplier = isCustomer ? null : supplier,
            Amount = paidAmount,
            Method = method,
            Status = DomainConstants.VoucherStatuses.Confirmed,
            RelatedVoucherType = "import_voucher",
            RelatedVoucherId = voucherNumber,
            Notes = notes,
            CreatedAt = voucherDate
        };
        await uow.Payments.AddAsync(payment, ct);

        await DebtHelper.RecordPartnerDebtChangeAsync(
            uow,
            !isCustomer,
            customer?.Id,
            supplier?.Id,
            warehouse,
            paidAmount,
            DomainConstants.SourceTypes.Payment,
            DomainConstants.ReferenceTypes.Payment,
            paymentNumber,
            notes,
            voucherDate.AddMilliseconds(1),
            ct);
    }

    public static async Task RemoveLinkedPaymentsAsync(
        IUnitOfWork uow,
        string voucherNumber,
        CancellationToken ct = default)
    {
        var linkedPayments = await uow.Payments.GetByRelatedVoucherAsync(voucherNumber, "import_voucher", ct);

        if (linkedPayments.Count > 0)
        {
            uow.Payments.RemoveRange(linkedPayments);
        }
    }
}
