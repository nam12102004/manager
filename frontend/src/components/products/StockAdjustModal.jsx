import React from 'react';
import Modal from '../common/Modal';
import { formatStockDisplay, getProductUnits, getBaseUnit } from '../../utils/uomHelper';

export default function StockAdjustModal({
  isOpen,
  onClose,
  selectedProduct,
  isOverview,
  currentWarehouseObj,
  warehouses,
  adjustData,
  setAdjustData,
  reasons,
  submitting,
  onSubmit,
  getProductStockForWarehouse,
}) {
  return (
    <Modal
      isOpen={isOpen}
      onClose={onClose}
      title={`Điều Chỉnh Tồn Kho: ${selectedProduct?.name || ''}`}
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
        <div className="form-group">
          <label className="form-label">Kho Điều Chỉnh</label>
          {!isOverview && currentWarehouseObj ? (
            <div
              style={{
                padding: '0.65rem 0.85rem',
                borderRadius: 'var(--radius-md)',
                background: 'var(--bg-tertiary)',
                border: '1px solid var(--border-color)',
                fontWeight: 700,
                fontSize: '0.875rem',
                color: 'var(--primary)',
                display: 'flex',
                justifyContent: 'space-between',
                alignItems: 'center',
              }}
            >
              <span>{currentWarehouseObj.name}</span>
              <span className="mono" style={{ color: 'var(--text-secondary)' }}>
                Tồn hiện tại: {formatStockDisplay(
                  getProductStockForWarehouse(selectedProduct, currentWarehouseObj.id),
                  getProductUnits(selectedProduct),
                  getBaseUnit(selectedProduct).unitName
                )}
              </span>
            </div>
          ) : (
            <select
              className="form-select"
              value={adjustData.warehouse}
              onChange={(e) => {
                const newWh = e.target.value;
                const newWhStock = getProductStockForWarehouse(selectedProduct, newWh);
                setAdjustData({
                  ...adjustData,
                  warehouse: newWh,
                  quantity: newWhStock,
                });
              }}
            >
              {warehouses.map((wh) => (
                <option key={wh.id} value={wh.id}>
                  {wh.name} - Tồn hiện tại: {formatStockDisplay(
                    getProductStockForWarehouse(selectedProduct, wh.id),
                    getProductUnits(selectedProduct),
                    getBaseUnit(selectedProduct).unitName
                  )}
                </option>
              ))}
            </select>
          )}
          {!isOverview && currentWarehouseObj && (
            <div style={{ fontSize: '0.75rem', color: 'var(--text-muted)', marginTop: '4px' }}>
              * Đang ở chế độ xem kho riêng, chỉ được phép điều chỉnh tồn kho cho {currentWarehouseObj.name}.
            </div>
          )}
        </div>

        <div className="form-group">
          <label className="form-label">Cách Thức Điều Chỉnh</label>
          <div style={{ display: 'flex', gap: '1rem', marginTop: '0.25rem' }}>
            <label style={{ display: 'flex', alignItems: 'center', gap: '0.4rem', cursor: 'pointer', fontSize: '0.875rem' }}>
              <input
                type="radio"
                name="adjustMode"
                value="delta"
                checked={adjustData.mode === 'delta'}
                onChange={() => setAdjustData({ ...adjustData, mode: 'delta' })}
              />
              <span>Tăng / Giảm độ lệch</span>
            </label>
            <label style={{ display: 'flex', alignItems: 'center', gap: '0.4rem', cursor: 'pointer', fontSize: '0.875rem' }}>
              <input
                type="radio"
                name="adjustMode"
                value="quantity"
                checked={adjustData.mode === 'quantity'}
                onChange={() => setAdjustData({ ...adjustData, mode: 'quantity' })}
              />
              <span>Nhập số lượng thực tế mới</span>
            </label>
          </div>
        </div>

        {adjustData.mode === 'delta' ? (
          <div className="form-group">
            <label className="form-label">Số Lượng Chênh Lệch</label>
            <input
              type="number"
              step="any"
              className="form-input mono"
              placeholder="VD: 5 hoặc -3"
              value={adjustData.delta ?? ''}
              onChange={(e) => setAdjustData({ ...adjustData, delta: e.target.value })}
              required
            />
          </div>
        ) : (
          <div className="form-group">
            <label className="form-label">Số Lượng Tồn Thực Tế Mới Tại Kho</label>
            <input
              type="number"
              step="any"
              min="0"
              className="form-input mono"
              value={adjustData.quantity}
              onChange={(e) => setAdjustData({ ...adjustData, quantity: e.target.value })}
              required
            />
          </div>
        )}

        <div className="form-group">
          <label className="form-label">Lý Do Điều Chỉnh</label>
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
          <label className="form-label">Ghi Chú Chi Tiết</label>
          <textarea
            className="form-textarea"
            rows={2}
            placeholder="VD: Kiểm kê kho cuối tháng 10..."
            value={adjustData.note}
            onChange={(e) => setAdjustData({ ...adjustData, note: e.target.value })}
          />
        </div>
      </form>
    </Modal>
  );
}
