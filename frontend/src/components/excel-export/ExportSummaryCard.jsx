import React from 'react';
import { Layers, FileSpreadsheet, Loader2, Play, BookmarkPlus, X } from 'lucide-react';
import { formatVND } from '../../utils/formatters';

export default function ExportSummaryCard({
  activeTab,
  reportType,
  reportTypeMeta,
  periodText,
  granularityLabel,
  estimatedBuckets,
  groupBy,
  getGroupByDisplayLabel,
  showPartnerFilter,
  partnerCountText,
  showProductFilter,
  productCountText,
  showWarehouseFilter,
  warehouseCountText,
  isWhBreakdownActive,
  selectedEmployeeIds,
  metricsSummary,
  debtMode,
  includeDetailSheet,
  empTargetMode,
  employees,
  selectedEmployeeId,
  empTimeMode,
  empMonth,
  empDay,
  empFromDate,
  empToDate,
  employeeStats,
  defaultReportFileName,
  customFileName,
  setCustomFileName,
  canSubmit,
  submitting,
  onStartExport,
  isSavingPreset,
  setIsSavingPreset,
  newPresetName,
  setNewPresetName,
  onSaveCustomPreset,
}) {
  return (
    <div className="xe-card">
      <div className="xe-summary-head">
        <Layers size={17} color="var(--primary)" />
        Tóm tắt cấu hình
      </div>
      <div className="xe-summary-list">
        {activeTab === 'report' ? (
          <>
            <div className="xe-summary-row">
              <span>Loại báo cáo</span>
              <span style={{ color: 'var(--primary)' }}>{reportTypeMeta?.label}</span>
            </div>
            {reportType === 'inventory' ? (
              <div className="xe-summary-row">
                <span>Thời điểm</span>
                <span>Tức thời (Hiện tại)</span>
              </div>
            ) : (
              <>
                <div className="xe-summary-row">
                  <span>Kỳ thời gian</span>
                  <span>{periodText}</span>
                </div>
                <div className="xe-summary-row">
                  <span>Mốc thống kê</span>
                  <span>
                    {granularityLabel} · ~{estimatedBuckets} cột
                  </span>
                </div>
              </>
            )}
            <div className="xe-summary-row">
              <span>Gom nhóm</span>
              <span>{getGroupByDisplayLabel(groupBy)}</span>
            </div>
            {showPartnerFilter && (
              <div className="xe-summary-row">
                <span>Đối tác</span>
                <span>{partnerCountText}</span>
              </div>
            )}
            {showProductFilter && (
              <div className="xe-summary-row">
                <span>Sản phẩm</span>
                <span>{productCountText}</span>
              </div>
            )}
            {showWarehouseFilter && (
              <>
                <div className="xe-summary-row">
                  <span>Kho hàng</span>
                  <span>{warehouseCountText}</span>
                </div>
                {isWhBreakdownActive && (
                  <div className="xe-summary-row">
                    <span>Phân tách kho</span>
                    <span style={{ color: 'var(--primary)' }}>Tách cột từng kho</span>
                  </div>
                )}
              </>
            )}
            {(reportType === 'sales' || reportType === 'employee_sales') && selectedEmployeeIds.length > 0 && (
              <div className="xe-summary-row">
                <span>Nhân viên</span>
                <span>{selectedEmployeeIds.length} nhân viên</span>
              </div>
            )}
            <div className="xe-summary-row">
              <span>Chỉ số</span>
              <span>{metricsSummary}</span>
            </div>
            {reportType === 'debt' && (
              <div className="xe-summary-row">
                <span>Cách tính nợ</span>
                <span style={{ color: 'var(--primary)', fontWeight: 600 }}>
                  {debtMode === 'from_beginning' ? 'Công nợ từ đầu (Mặc định)' : 'Chỉ phát sinh trong kỳ'}
                </span>
              </div>
            )}
            <div className="xe-summary-row">
              <span>Sheet chi tiết</span>
              <span>{includeDetailSheet ? 'Có' : 'Không'}</span>
            </div>
          </>
        ) : (
          <>
            <div className="xe-summary-row">
              <span>Loại báo cáo</span>
              <span style={{ color: 'var(--primary)', fontWeight: 700 }}>Doanh số & SP Nhân viên</span>
            </div>
            <div className="xe-summary-row">
              <span>Phạm vi</span>
              <span style={{ fontWeight: 600 }}>
                {empTargetMode === 'all'
                  ? `Tất cả nhân viên (${employees.length} NV)`
                  : employees.find((e) => e.id === Number(selectedEmployeeId))?.name || 'Chưa chọn'}
              </span>
            </div>
            <div className="xe-summary-row">
              <span>Kỳ thời gian</span>
              <span>
                {empTimeMode === 'month'
                  ? `Tháng ${empMonth}`
                  : empTimeMode === 'day'
                  ? `Ngày ${empDay}`
                  : empTimeMode === 'range'
                  ? `${empFromDate} đến ${empToDate}`
                  : 'Toàn bộ'}
              </span>
            </div>
            <div className="xe-summary-row">
              <span>NV có doanh số</span>
              <span style={{ color: '#16a34a', fontWeight: 700 }}>
                {employeeStats.filter((e) => Number(e.totalExportValue || 0) > 0).length} / {employeeStats.length} NV
              </span>
            </div>
            <div className="xe-summary-row">
              <span>Tổng doanh số</span>
              <span style={{ color: 'var(--primary)', fontWeight: 700 }}>
                {formatVND(employeeStats.reduce((sum, e) => sum + Number(e.totalExportValue || 0), 0))}
              </span>
            </div>
            <div className="xe-summary-row">
              <span>Cấu trúc xuất</span>
              <span>{empTargetMode === 'single' ? '3 Sheet chi tiết' : '4 Sheet chi tiết'}</span>
            </div>
          </>
        )}
      </div>

      <div style={{ margin: '12px 14px 4px 14px', padding: '10px 12px', background: 'var(--bg-secondary)', borderRadius: 'var(--radius-md)', border: '1px solid var(--border-color)' }}>
        <label style={{ fontSize: '0.78rem', fontWeight: 600, display: 'flex', alignItems: 'center', gap: '5px', marginBottom: '6px', color: 'var(--text-primary)' }}>
          <FileSpreadsheet size={14} color="var(--primary)" />
          <span>Tên file tải về (.xlsx):</span>
        </label>
        <input
          type="text"
          className="form-input"
          style={{ fontSize: '0.8125rem', padding: '6px 8px' }}
          placeholder={defaultReportFileName}
          value={customFileName}
          onChange={(e) => setCustomFileName(e.target.value)}
          title="Sửa tên file Excel tải về theo ý muốn"
        />
        <div style={{ fontSize: '0.7rem', color: 'var(--text-muted)', marginTop: '4px' }}>
          * Để trống sẽ dùng mặc định: <em>{defaultReportFileName}</em>
        </div>
      </div>

      <div className="xe-summary-foot">
        <button
          type="button"
          className="btn btn-primary xe-export-btn"
          onClick={onStartExport}
          disabled={!canSubmit || submitting}
        >
          {submitting ? <Loader2 size={18} className="animate-spin" /> : <Play size={18} />}
          <span>
            {activeTab === 'report'
              ? `Xuất báo cáo ${reportTypeMeta?.label || ''}`
              : empTargetMode === 'single'
              ? `Xuất Excel (${employees.find((e) => e.id === Number(selectedEmployeeId))?.name || 'Nhân viên'})`
              : 'Xuất Excel Doanh số toàn bộ NV'}
          </span>
        </button>

        {!isSavingPreset ? (
          <button
            type="button"
            className="btn btn-ghost btn-sm"
            onClick={() => setIsSavingPreset(true)}
            style={{ justifyContent: 'center' }}
          >
            <BookmarkPlus size={14} />
            <span>Lưu cấu hình thành mẫu</span>
          </button>
        ) : (
          <div className="xe-save-row">
            <input
              type="text"
              className="form-input"
              placeholder="Tên mẫu..."
              value={newPresetName}
              onChange={(e) => setNewPresetName(e.target.value)}
              autoFocus
              onKeyDown={(e) => {
                if (e.key === 'Enter') onSaveCustomPreset();
                else if (e.key === 'Escape') setIsSavingPreset(false);
              }}
            />
            <button
              type="button"
              className="btn btn-primary btn-sm"
              onClick={onSaveCustomPreset}
            >
              Lưu
            </button>
            <button
              type="button"
              className="btn btn-ghost btn-sm"
              onClick={() => setIsSavingPreset(false)}
              aria-label="Hủy"
            >
              <X size={14} />
            </button>
          </div>
        )}
      </div>
    </div>
  );
}
