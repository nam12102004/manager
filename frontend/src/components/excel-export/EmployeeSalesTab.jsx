import React from 'react';
import {
  Users,
  UserCheck,
  Check,
  ChevronLeft,
  ChevronRight,
  ChevronRight as ArrowStep,
  RefreshCw,
  Loader2,
  Download,
} from 'lucide-react';
import { formatVND, formatNumber } from '../../utils/formatters';

export default function EmployeeSalesTab({
  empTargetMode,
  setEmpTargetMode,
  selectedEmployeeId,
  setSelectedEmployeeId,
  employees,
  empTimeMode,
  setEmpTimeMode,
  empMonth,
  setEmpMonth,
  empDay,
  setEmpDay,
  empFromDate,
  setEmpFromDate,
  empToDate,
  setEmpToDate,
  shiftEmpMonth,
  shiftEmpDay,
  loadingEmpStats,
  loadEmployeeStats,
  employeeStats,
  submitting,
  onQuickExportEmployee,
}) {
  return (
    <>
      {/* Step 1: Chọn Phạm Vi Nhân Viên */}
      <div className="xe-section">
        <div className="xe-section-head">
          <span className="xe-step">1</span>
          <span className="xe-section-title">Phạm vi nhân viên</span>
        </div>
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(220px, 1fr))', gap: '10px', marginBottom: '12px' }}>
          <button
            type="button"
            className={`xe-report-card ${empTargetMode === 'all' ? 'active' : ''}`}
            onClick={() => {
              setEmpTargetMode('all');
              setSelectedEmployeeId('');
            }}
            style={empTargetMode === 'all' ? { borderColor: 'var(--primary)', background: 'var(--primary-light)' } : {}}
          >
            <div className="xe-report-card-top">
              <div className="xe-report-card-icon" style={empTargetMode === 'all' ? { background: 'var(--primary)', color: '#fff' } : {}}>
                <Users size={18} />
              </div>
              <span className="xe-check" style={empTargetMode === 'all' ? { background: 'var(--primary)', borderColor: 'var(--primary)', color: '#fff' } : {}}>
                {empTargetMode === 'all' && <Check size={11} strokeWidth={3} />}
              </span>
            </div>
            <div>
              <div className="xe-report-card-title">Tất cả nhân viên</div>
              <div style={{ fontSize: '0.75rem', color: 'var(--text-muted)', marginTop: '2px' }}>
                Tổng hợp toàn bộ công ty + danh sách phiếu + sản phẩm bán ra
              </div>
            </div>
          </button>

          <button
            type="button"
            className={`xe-report-card ${empTargetMode === 'single' ? 'active' : ''}`}
            onClick={() => {
              setEmpTargetMode('single');
              if (!selectedEmployeeId && employees.length > 0) setSelectedEmployeeId(String(employees[0].id));
            }}
            style={empTargetMode === 'single' ? { borderColor: 'var(--primary)', background: 'var(--primary-light)' } : {}}
          >
            <div className="xe-report-card-top">
              <div className="xe-report-card-icon" style={empTargetMode === 'single' ? { background: 'var(--primary)', color: '#fff' } : {}}>
                <UserCheck size={18} />
              </div>
              <span className="xe-check" style={empTargetMode === 'single' ? { background: 'var(--primary)', borderColor: 'var(--primary)', color: '#fff' } : {}}>
                {empTargetMode === 'single' && <Check size={11} strokeWidth={3} />}
              </span>
            </div>
            <div>
              <div className="xe-report-card-title">Một nhân viên cụ thể</div>
              <div style={{ fontSize: '0.75rem', color: 'var(--text-muted)', marginTop: '2px' }}>
                Báo cáo chuyên sâu: chi tiết phiếu xuất, sản phẩm và mặt hàng bán
              </div>
            </div>
          </button>
        </div>

        {empTargetMode === 'single' && (
          <div style={{ marginTop: '12px', padding: '12px', background: 'var(--bg-tertiary)', borderRadius: 'var(--radius-md)', border: '1px solid var(--border-color)' }}>
            <label className="xe-label">Chọn nhân viên xuất báo cáo:</label>
            <select
              className="form-input"
              value={selectedEmployeeId}
              onChange={(e) => setSelectedEmployeeId(e.target.value)}
              style={{ width: '100%' }}
            >
              <option value="">-- Chọn nhân viên --</option>
              {employees.map((emp) => (
                <option key={emp.id} value={emp.id}>
                  {emp.code ? `[${emp.code}] ` : ''}{emp.name} {emp.phone ? `(${emp.phone})` : ''}
                </option>
              ))}
            </select>
          </div>
        )}
      </div>

      {/* Step 2: Thời gian báo cáo */}
      <div className="xe-section">
        <div className="xe-section-head">
          <span className="xe-step">2</span>
          <span className="xe-section-title">Thời gian & Kỳ thống kê</span>
        </div>
        <div className="xe-time-grid">
          <div>
            <div className="xe-label">Khoảng thời gian</div>
            <div className="xe-period-pills" role="tablist">
              <button
                type="button"
                className={`xe-period-pill ${empTimeMode === 'month' ? 'active' : ''}`}
                onClick={() => setEmpTimeMode('month')}
              >
                Theo tháng
              </button>
              <button
                type="button"
                className={`xe-period-pill ${empTimeMode === 'day' ? 'active' : ''}`}
                onClick={() => setEmpTimeMode('day')}
              >
                Theo ngày
              </button>
              <button
                type="button"
                className={`xe-period-pill ${empTimeMode === 'range' ? 'active' : ''}`}
                onClick={() => setEmpTimeMode('range')}
              >
                Khoảng ngày
              </button>
              <button
                type="button"
                className={`xe-period-pill ${empTimeMode === 'all' ? 'active' : ''}`}
                onClick={() => setEmpTimeMode('all')}
              >
                Toàn bộ
              </button>
            </div>

            <div className="xe-time-picker-box" style={{ marginTop: '10px' }}>
              {empTimeMode === 'month' && (
                <div style={{ display: 'flex', alignItems: 'center', gap: '8px' }}>
                  <button
                    type="button"
                    className="xe-nav-btn"
                    onClick={() => shiftEmpMonth(-1)}
                    title="Tháng trước"
                  >
                    <ChevronLeft size={16} />
                  </button>
                  <input
                    type="month"
                    className="form-input mono"
                    value={empMonth}
                    onChange={(e) => setEmpMonth(e.target.value)}
                    style={{ flex: 1 }}
                  />
                  <button
                    type="button"
                    className="xe-nav-btn"
                    onClick={() => shiftEmpMonth(1)}
                    title="Tháng sau"
                  >
                    <ChevronRight size={16} />
                  </button>
                </div>
              )}
              {empTimeMode === 'day' && (
                <div style={{ display: 'flex', alignItems: 'center', gap: '8px' }}>
                  <button
                    type="button"
                    className="xe-nav-btn"
                    onClick={() => shiftEmpDay(-1)}
                    title="Ngày trước"
                  >
                    <ChevronLeft size={16} />
                  </button>
                  <input
                    type="date"
                    className="form-input mono"
                    value={empDay}
                    onChange={(e) => setEmpDay(e.target.value)}
                    style={{ flex: 1 }}
                  />
                  <button
                    type="button"
                    className="xe-nav-btn"
                    onClick={() => shiftEmpDay(1)}
                    title="Ngày sau"
                  >
                    <ChevronRight size={16} />
                  </button>
                </div>
              )}
              {empTimeMode === 'range' && (
                <div style={{ display: 'flex', alignItems: 'center', gap: '8px', flexWrap: 'wrap' }}>
                  <input
                    type="date"
                    className="form-input mono"
                    value={empFromDate}
                    onChange={(e) => setEmpFromDate(e.target.value)}
                    style={{ width: '150px' }}
                  />
                  <ArrowStep size={14} color="var(--text-muted)" />
                  <input
                    type="date"
                    className="form-input mono"
                    value={empToDate}
                    onChange={(e) => setEmpToDate(e.target.value)}
                    style={{ width: '150px' }}
                  />
                </div>
              )}
              {empTimeMode === 'all' && (
                <div style={{ fontSize: '0.85rem', color: 'var(--text-muted)', fontStyle: 'italic', padding: '6px 0' }}>
                  Thống kê toàn bộ dữ liệu lịch sử bán hàng của nhân viên từ trước đến nay.
                </div>
              )}
            </div>
          </div>

          {/* Cấu trúc file Excel */}
          <div>
            <div className="xe-label">Cấu trúc các Sheet xuất ra</div>
            <div style={{ background: 'var(--bg-tertiary)', border: '1px solid var(--border-color)', borderRadius: 'var(--radius-md)', padding: '12px' }}>
              <div style={{ display: 'flex', flexDirection: 'column', gap: '8px', fontSize: '0.8125rem' }}>
                <div style={{ display: 'flex', alignItems: 'center', gap: '8px', color: 'var(--text-primary)' }}>
                  <span style={{ display: 'inline-block', width: '20px', height: '20px', borderRadius: '4px', background: 'var(--primary-light)', color: 'var(--primary)', textAlign: 'center', lineHeight: '20px', fontWeight: 700, fontSize: '0.75rem' }}>1</span>
                  <span>{empTargetMode === 'single' ? 'Doanh số phiếu xuất (Chi tiết từng phiếu)' : 'Tổng hợp doanh số từng nhân viên'}</span>
                </div>
                <div style={{ display: 'flex', alignItems: 'center', gap: '8px', color: 'var(--text-primary)' }}>
                  <span style={{ display: 'inline-block', width: '20px', height: '20px', borderRadius: '4px', background: 'var(--primary-light)', color: 'var(--primary)', textAlign: 'center', lineHeight: '20px', fontWeight: 700, fontSize: '0.75rem' }}>2</span>
                  <span>{empTargetMode === 'single' ? 'Sản phẩm bán ra (Số lượng, Doanh số, Đơn giá TB)' : 'Danh sách phiếu xuất toàn bộ nhân viên'}</span>
                </div>
                <div style={{ display: 'flex', alignItems: 'center', gap: '8px', color: 'var(--text-primary)' }}>
                  <span style={{ display: 'inline-block', width: '20px', height: '20px', borderRadius: '4px', background: 'var(--primary-light)', color: 'var(--primary)', textAlign: 'center', lineHeight: '20px', fontWeight: 700, fontSize: '0.75rem' }}>3</span>
                  <span>{empTargetMode === 'single' ? 'Chi tiết từng dòng mặt hàng trong phiếu' : 'Tổng hợp sản phẩm bán ra toàn công ty'}</span>
                </div>
                {empTargetMode === 'all' && (
                  <div style={{ display: 'flex', alignItems: 'center', gap: '8px', color: 'var(--text-primary)' }}>
                    <span style={{ display: 'inline-block', width: '20px', height: '20px', borderRadius: '4px', background: 'var(--primary-light)', color: 'var(--primary)', textAlign: 'center', lineHeight: '20px', fontWeight: 700, fontSize: '0.75rem' }}>4</span>
                    <span>Chi tiết từng mặt hàng từng phiếu xuất</span>
                  </div>
                )}
              </div>
            </div>
          </div>
        </div>
      </div>

      {/* Step 3: Xem trước số liệu nhân viên trong kỳ */}
      <div className="xe-section">
        <div className="xe-section-head">
          <span className="xe-step">3</span>
          <span className="xe-section-title">Xem trước số liệu nhân viên trong kỳ</span>
          <button
            type="button"
            className="btn btn-ghost btn-sm"
            onClick={loadEmployeeStats}
            disabled={loadingEmpStats}
            style={{ marginLeft: 'auto' }}
            title="Tải lại số liệu"
          >
            <RefreshCw size={13} className={loadingEmpStats ? 'animate-spin' : ''} />
            <span>Làm mới</span>
          </button>
        </div>

        {loadingEmpStats ? (
          <div style={{ padding: '24px', textAlign: 'center', color: 'var(--text-muted)' }}>
            <Loader2 size={24} className="animate-spin" style={{ margin: '0 auto 8px' }} />
            <div>Đang tổng hợp số liệu nhân viên...</div>
          </div>
        ) : employeeStats.length === 0 ? (
          <div style={{ padding: '20px', textAlign: 'center', color: 'var(--text-muted)', fontSize: '0.875rem' }}>
            Không có dữ liệu nhân viên hoặc chưa có phiếu xuất trong kỳ này.
          </div>
        ) : (
          <div className="table-responsive" style={{ maxHeight: '340px', overflowY: 'auto' }}>
            <table className="data-table">
              <thead>
                <tr>
                  <th style={{ width: '80px' }}>Mã NV</th>
                  <th>Nhân Viên</th>
                  <th style={{ textAlign: 'right', width: '90px' }}>Số Phiếu</th>
                  <th style={{ textAlign: 'right' }}>Doanh Số</th>
                  <th style={{ textAlign: 'right' }}>Đã Thu</th>
                  <th style={{ textAlign: 'right' }}>Còn Nợ</th>
                  <th style={{ textAlign: 'center', width: '80px' }}>Tải Riêng</th>
                </tr>
              </thead>
              <tbody>
                {employeeStats
                  .filter((emp) => empTargetMode === 'all' || String(emp.id) === String(selectedEmployeeId))
                  .map((emp) => {
                    const hasSales = Number(emp.exportCount || 0) > 0 || Number(emp.totalExportValue || 0) > 0;
                    return (
                      <tr key={emp.id} style={{ background: String(emp.id) === String(selectedEmployeeId) ? 'var(--primary-light)' : undefined }}>
                        <td className="mono" style={{ fontWeight: 600 }}>{emp.code || `NV${emp.id}`}</td>
                        <td>
                          <div style={{ fontWeight: 600 }}>{emp.name}</div>
                          {emp.phone && <div style={{ fontSize: '0.75rem', color: 'var(--text-muted)' }}>{emp.phone}</div>}
                        </td>
                        <td style={{ textAlign: 'right' }} className="mono">
                          {formatNumber(emp.exportCount || 0)}
                        </td>
                        <td style={{ textAlign: 'right', fontWeight: 700, color: hasSales ? 'var(--primary)' : 'var(--text-muted)' }} className="mono">
                          {formatVND(emp.totalExportValue || 0)}
                        </td>
                        <td style={{ textAlign: 'right', color: '#16a34a' }} className="mono">
                          {formatVND(emp.paidExportValue || 0)}
                        </td>
                        <td style={{ textAlign: 'right', color: Number(emp.unpaidExportValue || 0) > 0 ? '#dc2626' : 'var(--text-muted)' }} className="mono">
                          {formatVND(emp.unpaidExportValue || 0)}
                        </td>
                        <td style={{ textAlign: 'center' }}>
                          <button
                            type="button"
                            className="btn btn-ghost btn-sm"
                            style={{ padding: '4px 8px' }}
                            onClick={() => onQuickExportEmployee(emp)}
                            disabled={submitting}
                            title={`Tải riêng Excel cho ${emp.name}`}
                          >
                            <Download size={14} />
                          </button>
                        </td>
                      </tr>
                    );
                  })}
              </tbody>
            </table>
          </div>
        )}
      </div>
    </>
  );
}
