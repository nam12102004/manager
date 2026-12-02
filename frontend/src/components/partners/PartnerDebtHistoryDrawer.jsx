import React from 'react';
import { History } from 'lucide-react';
import Drawer from '../common/Drawer';
import TimeFilter from '../common/TimeFilter';
import EmptyState from '../common/EmptyState';
import { formatVND, formatDate } from '../../utils/formatters';

function getSourceTypeBadge(sourceType) {
  switch (sourceType) {
    case 'export':
      return { className: 'badge badge-primary', label: 'Xuất' };
    case 'import':
      return { className: 'badge badge-primary', label: 'Nhập' };
    case 'receipt':
      return { className: 'badge badge-success', label: 'Thu tiền' };
    case 'payment':
      return { className: 'badge badge-danger', label: 'Chi tiền' };
    case 'opening_balance':
    case 'init':
      return { className: 'badge badge-info', label: 'Số dư đầu' };
    default:
      return { className: 'badge badge-secondary', label: 'Điều chỉnh' };
  }
}

export default function PartnerDebtHistoryDrawer({
  isOpen,
  onClose,
  partnerType = 'customer',
  partner,
  warehouses,
  historyWarehouse,
  setHistoryWarehouse,
  historyTimeMode,
  setHistoryTimeMode,
  historyMonth,
  setHistoryMonth,
  historyDate,
  setHistoryDate,
  historyFromDate,
  setHistoryFromDate,
  historyToDate,
  setHistoryToDate,
  historyLoading,
  debtHistoryRecords,
  loadDebtHistory,
  selectedVoucherDetail,
  onSelectVoucherDetail,
}) {
  const isSupplier = partnerType === 'supplier';
  const title = isSupplier
    ? `Sổ Nợ NCC: ${partner?.name || ''}`
    : `Sổ Nợ Khách Hàng: ${partner?.name || ''}`;
  const codeLabel = isSupplier ? 'Mã NCC' : 'Mã KH';
  const subtitle = `${codeLabel}: ${partner?.code || ''} | Dư nợ hiện tại: ${formatVND(partner?.debt || 0)}`;

  return (
    <Drawer isOpen={isOpen} onClose={onClose} title={title} subtitle={subtitle} width="680px">
      <div style={{ marginBottom: '1.25rem', display: 'flex', alignItems: 'center', gap: '0.75rem', flexWrap: 'wrap' }}>
        <select
          className="form-control"
          style={{ width: 'auto', minWidth: '130px', fontSize: '0.8125rem', padding: '0.35rem 0.65rem' }}
          value={historyWarehouse}
          onChange={(e) => {
            const wh = e.target.value;
            setHistoryWarehouse(wh);
            if (partner) {
              const p =
                historyTimeMode === 'all'
                  ? undefined
                  : historyTimeMode === 'day'
                  ? historyDate
                  : historyTimeMode === 'range'
                  ? { fromDate: historyFromDate, toDate: historyToDate }
                  : historyMonth;
              loadDebtHistory(partner.id, p, wh);
            }
          }}
        >
          <option value="all">Tất cả kho</option>
          {warehouses.map((w) => (
            <option key={w.id} value={w.id}>
              {w.name || w.shortName}
            </option>
          ))}
        </select>

        <TimeFilter
          mode={historyTimeMode}
          onModeChange={(newMode) => {
            setHistoryTimeMode(newMode);
            if (partner) {
              const p =
                newMode === 'all'
                  ? undefined
                  : newMode === 'day'
                  ? historyDate
                  : newMode === 'range'
                  ? { fromDate: historyFromDate, toDate: historyToDate }
                  : historyMonth;
              loadDebtHistory(partner.id, p);
            }
          }}
          month={historyMonth}
          onMonthChange={(m) => {
            setHistoryMonth(m);
            if (partner) loadDebtHistory(partner.id, m);
          }}
          date={historyDate}
          onDateChange={(d) => {
            setHistoryDate(d);
            if (partner) loadDebtHistory(partner.id, d);
          }}
          fromDate={historyFromDate}
          onFromDateChange={(fd) => {
            setHistoryFromDate(fd);
            if (partner) loadDebtHistory(partner.id, { fromDate: fd, toDate: historyToDate });
          }}
          toDate={historyToDate}
          onToDateChange={(td) => {
            setHistoryToDate(td);
            if (partner) loadDebtHistory(partner.id, { fromDate: historyFromDate, toDate: td });
          }}
          showAll={true}
          allLabel="Toàn bộ"
          showRange={true}
        />
      </div>

      {historyLoading ? (
        <p style={{ textAlign: 'center', padding: '2rem', color: 'var(--text-muted)' }}>
          Đang tải dữ liệu sổ nợ...
        </p>
      ) : debtHistoryRecords.length === 0 ? (
        <EmptyState
          icon={History}
          title="Chưa có lịch sử công nợ"
          description={
            historyTimeMode === 'all'
              ? 'Chưa ghi nhận giao dịch công nợ nào trong toàn bộ thời gian.'
              : historyTimeMode === 'day'
              ? `Không có giao dịch công nợ nào trong ngày ${historyDate}.`
              : historyTimeMode === 'range'
              ? `Không có giao dịch công nợ nào từ ngày ${historyFromDate} đến ${historyToDate}.`
              : `Không có giao dịch công nợ nào trong tháng ${historyMonth}.`
          }
        />
      ) : (
        <div className="table-responsive">
          <table className="data-table">
            <thead>
              <tr>
                <th style={{ width: '135px' }}>Thời Gian</th>
                <th style={{ width: '120px' }}>Mã Phiếu</th>
                <th style={{ width: '95px' }}>Nghiệp Vụ</th>
                <th style={{ textAlign: 'right', width: '110px' }}>Nợ Trước</th>
                <th style={{ textAlign: 'right', width: '115px' }}>Phát Sinh</th>
                <th style={{ textAlign: 'right', width: '110px' }}>Nợ Sau</th>
                <th>Lý Do / Ghi Chú</th>
              </tr>
            </thead>
            <tbody>
              {debtHistoryRecords.map((r) => {
                const isIncrease = Number(r.delta || 0) > 0;
                const isRowSelected = selectedVoucherDetail?.record?.id === r.id;
                const badge = getSourceTypeBadge(r.sourceType);
                return (
                  <tr
                    key={r.id}
                    onClick={() => onSelectVoucherDetail(r)}
                    style={{
                      cursor: 'pointer',
                      backgroundColor: isRowSelected ? 'rgba(37, 99, 235, 0.12)' : undefined,
                      transition: 'background-color 0.15s ease',
                    }}
                    title="Bấm để xem chi tiết phiếu xuất / thu / chi ở bảng bên trái"
                  >
                    <td style={{ fontSize: '0.8125rem', whiteSpace: 'nowrap' }}>{formatDate(r.createdAt, true)}</td>
                    <td>
                      {r.referenceId ? (
                        <span
                          className="mono"
                          style={{
                            fontWeight: 700,
                            fontSize: '0.78rem',
                            color: 'var(--primary, #2563eb)',
                            backgroundColor: 'var(--primary-light, #eff6ff)',
                            padding: '2px 6px',
                            borderRadius: '4px',
                            border: '1px solid rgba(37, 99, 235, 0.2)',
                          }}
                        >
                          {r.referenceId}
                        </span>
                      ) : (
                        <span style={{ color: 'var(--text-muted)' }}>—</span>
                      )}
                    </td>
                    <td>
                      <span className={badge.className}>{badge.label}</span>
                    </td>
                    <td style={{ textAlign: 'right' }} className="mono">
                      {formatVND(Math.abs(r.beforeDebt))}
                    </td>
                    <td
                      style={{
                        textAlign: 'right',
                        fontWeight: 700,
                        color: isSupplier ? undefined : (isIncrease ? 'var(--danger)' : 'var(--success)'),
                      }}
                      className="mono"
                    >
                      {formatVND(Math.abs(r.delta))}
                    </td>
                    <td style={{ textAlign: 'right', fontWeight: 600 }} className="mono">
                      {formatVND(Math.abs(r.afterDebt))}
                    </td>
                    <td style={{ fontSize: '0.8125rem' }}>{r.reason || r.note || '—'}</td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      )}
    </Drawer>
  );
}
