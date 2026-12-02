import React from 'react';
import { History } from 'lucide-react';
import Drawer from '../common/Drawer';
import TimeFilter from '../common/TimeFilter';
import EmptyState from '../common/EmptyState';
import { formatNumber, formatDate } from '../../utils/formatters';

export default function StockHistoryDrawer({
  isOpen,
  onClose,
  selectedProduct,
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
  loadStockHistory,
  historyLoading,
  historyRecords,
  isOverview,
  selectedWarehouse,
  warehouses,
}) {
  return (
    <Drawer
      isOpen={isOpen}
      onClose={onClose}
      title={`Sổ Kho: ${selectedProduct?.name || ''}`}
      subtitle={`Mã SKU: ${selectedProduct?.sku || ''} | Tổng tồn: ${formatNumber(selectedProduct?.totalStock || 0)}`}
      width="680px"
    >
      <div style={{ marginBottom: '1.25rem', display: 'flex', alignItems: 'center', gap: '0.75rem', flexWrap: 'wrap' }}>
        <TimeFilter
          mode={historyTimeMode}
          onModeChange={(newMode) => {
            setHistoryTimeMode(newMode);
            if (selectedProduct) {
              const p =
                newMode === 'all'
                  ? undefined
                  : newMode === 'day'
                  ? historyDate
                  : newMode === 'range'
                  ? { fromDate: historyFromDate, toDate: historyToDate }
                  : historyMonth;
              loadStockHistory(selectedProduct.id, p);
            }
          }}
          month={historyMonth}
          onMonthChange={(m) => {
            setHistoryMonth(m);
            if (selectedProduct) loadStockHistory(selectedProduct.id, m);
          }}
          date={historyDate}
          onDateChange={(d) => {
            setHistoryDate(d);
            if (selectedProduct) loadStockHistory(selectedProduct.id, d);
          }}
          fromDate={historyFromDate}
          onFromDateChange={(fd) => {
            setHistoryFromDate(fd);
            if (selectedProduct) loadStockHistory(selectedProduct.id, { fromDate: fd, toDate: historyToDate });
          }}
          toDate={historyToDate}
          onToDateChange={(td) => {
            setHistoryToDate(td);
            if (selectedProduct) loadStockHistory(selectedProduct.id, { fromDate: historyFromDate, toDate: td });
          }}
          showAll={true}
          allLabel="Toàn bộ"
          showRange={true}
        />
      </div>

      {historyLoading ? (
        <p style={{ textAlign: 'center', padding: '2rem', color: 'var(--text-muted)' }}>
          Đang tải dữ liệu sổ kho...
        </p>
      ) : historyRecords.length === 0 ? (
        <EmptyState
          icon={History}
          title="Chưa có biến động kho"
          description={
            historyTimeMode === 'day'
              ? `Không có bản ghi xuất/nhập/điều chỉnh kho nào trong ngày ${historyDate}.`
              : historyTimeMode === 'range'
              ? `Không có bản ghi xuất/nhập/điều chỉnh kho nào từ ngày ${historyFromDate} đến ${historyToDate}.`
              : `Không có bản ghi xuất/nhập/điều chỉnh kho nào trong tháng ${historyMonth}.`
          }
        />
      ) : (
        <div className="table-responsive">
          <table className="data-table">
            <thead>
              <tr>
                <th>Thời Gian</th>
                <th>Kho</th>
                <th>Nguồn</th>
                <th style={{ textAlign: 'right' }}>Trước</th>
                <th style={{ textAlign: 'right' }}>Biến Động</th>
                <th style={{ textAlign: 'right' }}>Sau</th>
                <th>Lý Do</th>
              </tr>
            </thead>
            <tbody>
              {historyRecords
                .filter((r) => isOverview || r.warehouse === selectedWarehouse || !r.warehouse)
                .map((r) => {
                  const isPositive = Number(r.delta || 0) > 0;
                  const whObj = warehouses.find((w) => w.id === r.warehouse);
                  return (
                    <tr key={r.id}>
                      <td style={{ fontSize: '0.8125rem' }}>{formatDate(r.changeDate || r.createdAt, true)}</td>
                      <td>
                        <span className="badge badge-neutral">{whObj?.shortName || whObj?.name || r.warehouse}</span>
                      </td>
                      <td>
                        <span className="badge badge-primary">{r.sourceType}</span>
                      </td>
                      <td style={{ textAlign: 'right' }} className="mono">
                        {formatNumber(r.beforeWarehouseStock)}
                      </td>
                      <td
                        style={{
                          textAlign: 'right',
                          fontWeight: 700,
                          color: isPositive ? 'var(--success)' : 'var(--danger)',
                        }}
                        className="mono"
                      >
                        {isPositive ? `+${formatNumber(r.delta)}` : formatNumber(r.delta)}
                      </td>
                      <td style={{ textAlign: 'right', fontWeight: 600 }} className="mono">
                        {formatNumber(r.afterWarehouseStock)}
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
