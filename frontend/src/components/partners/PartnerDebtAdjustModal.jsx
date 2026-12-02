import React from 'react';
import Modal from '../common/Modal';
import { formatVND } from '../../utils/formatters';

export default function PartnerDebtAdjustModal({
  isOpen,
  onClose,
  partnerType = 'customer',
  partner,
  adjustData,
  setAdjustData,
  reasons,
  submitting,
  onSubmit,
}) {
  const isSupplier = partnerType === 'supplier';
  const curWh = adjustData.warehouse || 'warehouse1';
  const curWhDebt = partner?.warehouseDebts?.[curWh] ?? 0;
  const totalDebt = partner?.debt || 0;

  const formatBalance = (val) =>
    isSupplier && val < 0 ? `Cần trả: ${formatVND(Math.abs(val))}` : formatVND(val);

  return (
    <Modal
      isOpen={isOpen}
      onClose={onClose}
      title={`Điều Chỉnh Sổ Nợ${isSupplier ? ' NCC' : ''}: ${partner?.name || ''}`}
      size="md"
      footer={
        <>
          <button className="btn btn-outline" onClick={onClose} disabled={submitting}>
            Hủy
          </button>
          <button className="btn btn-primary" onClick={onSubmit} disabled={submitting}>
            {submitting ? 'Đang lưu...' : 'Xác nhận điều chỉnh'}
          </button>
        </>
      }
    >
      <form onSubmit={onSubmit}>
        <div className="form-group" style={{ marginBottom: '1rem' }}>
          <label className="form-label">Kho Điều Chỉnh Công Nợ <span className="req">*</span></label>
          <select
            className="form-select"
            value={curWh}
            onChange={(e) => {
              const wh = e.target.value;
              const whDebt = partner?.warehouseDebts?.[wh] ?? 0;
              setAdjustData({
                ...adjustData,
                warehouse: wh,
                newDebt: whDebt,
                delta: 0,
              });
            }}
          >
            <option value="warehouse1">Kho 1</option>
            <option value="warehouse2">Kho 2</option>
            <option value="warehouse3">Kho 3</option>
          </select>
        </div>

        <div
          style={{
            padding: '0.75rem 1rem',
            borderRadius: 'var(--radius-md)',
            background: 'var(--bg-tertiary)',
            marginBottom: '1rem',
            display: 'flex',
            justifyContent: 'space-between',
            alignItems: 'center',
          }}
        >
          <span style={{ fontSize: '0.875rem', color: 'var(--text-secondary)' }}>
            Nợ tại {curWh === 'warehouse2' ? 'Kho 2' : curWh === 'warehouse3' ? 'Kho 3' : 'Kho 1'}:
          </span>
          <span className="mono" style={{ fontSize: '1.125rem', fontWeight: 800 }}>
            {formatBalance(curWhDebt)}
            <span style={{ fontSize: '0.8125rem', fontWeight: 400, color: 'var(--text-muted)', marginLeft: '8px' }}>
              (Tổng: {isSupplier && totalDebt < 0 ? `Cần trả ${formatVND(Math.abs(totalDebt))}` : formatVND(totalDebt)})
            </span>
          </span>
        </div>

        <div className="form-group">
          <label className="form-label">{isSupplier ? 'Cách thức điều chỉnh' : 'Phương thức điều chỉnh'}</label>
          <div style={{ display: 'flex', gap: '1rem', marginTop: '0.25rem' }}>
            <label style={{ display: 'flex', alignItems: 'center', gap: '0.4rem', cursor: 'pointer', fontSize: '0.875rem' }}>
              <input
                type="radio"
                name={`${partnerType}DebtAdjustMode`}
                value="delta"
                checked={adjustData.mode === 'delta'}
                onChange={() => setAdjustData({ ...adjustData, mode: 'delta' })}
              />
              <span>Tăng / Giảm độ lệch</span>
            </label>
            <label style={{ display: 'flex', alignItems: 'center', gap: '0.4rem', cursor: 'pointer', fontSize: '0.875rem' }}>
              <input
                type="radio"
                name={`${partnerType}DebtAdjustMode`}
                value="newDebt"
                checked={adjustData.mode === 'newDebt'}
                onChange={() => setAdjustData({ ...adjustData, mode: 'newDebt' })}
              />
              <span>{isSupplier ? 'Thiết lập số nợ mới' : 'Thiết lập số nợ mới cụ thể'}</span>
            </label>
          </div>
        </div>

        {adjustData.mode === 'delta' ? (
          <div className="form-group">
            <label className="form-label">{isSupplier ? 'Độ lệch' : 'Độ Lệch Công Nợ'}</label>
            <input
              type="number"
              step="any"
              className="form-input mono"
              placeholder="VD: 500000 hoặc -200000"
              value={adjustData.delta ?? ''}
              onChange={(e) => setAdjustData({ ...adjustData, delta: e.target.value })}
              required
            />
          </div>
        ) : (
          <div className="form-group">
            <label className="form-label">Số Nợ Mới Thiết Lập</label>
            <input
              type="number"
              step="any"
              className="form-input mono"
              value={adjustData.newDebt}
              onChange={(e) => setAdjustData({ ...adjustData, newDebt: e.target.value })}
              required
            />
          </div>
        )}

        <div className="form-group">
          <label className="form-label">Lý do điều chỉnh</label>
          <select
            className="form-select"
            value={adjustData.reason}
            onChange={(e) => setAdjustData({ ...adjustData, reason: e.target.value })}
          >
            {reasons.map((r, i) => (
              <option key={i} value={r}>
                {r}
              </option>
            ))}
          </select>
        </div>

        <div className="form-group">
          <label className="form-label">Ghi chú chi tiết</label>
          <textarea
            className="form-textarea"
            rows={2}
            placeholder={!isSupplier ? 'VD: Biên bản đối soát ngày 30/10...' : undefined}
            value={adjustData.note}
            onChange={(e) => setAdjustData({ ...adjustData, note: e.target.value })}
          />
        </div>
      </form>
    </Modal>
  );
}
