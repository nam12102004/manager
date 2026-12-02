import React from 'react';
import { Info } from 'lucide-react';
import Modal from '../common/Modal';
import SearchableSelect from '../common/SearchableSelect';
import SubUnitsEditor from '../common/SubUnitsEditor';

export default function ProductFormModal({
  isOpen,
  onClose,
  mode = 'create',
  title,
  submitLabel,
  formData,
  setFormData,
  suppliers,
  productUnits,
  setProductUnits,
  submitting,
  onSubmit,
  requireSku = true,
  supplierValueAsString = false,
  showPriceHeadingOnEdit = false,
  showReorderPoint = false,
  showInitialStockSection = false,
  isOverview = true,
  currentWarehouseObj = null,
  warehouses = [],
}) {
  const isCreate = mode === 'create';

  const supplierOptions = supplierValueAsString
    ? [
        { value: '', label: '-- Không chọn nhà cung cấp --' },
        ...suppliers.map((s) => ({
          id: s.id,
          value: String(s.id),
          label: s.name,
          code: s.code,
          phone: s.phone || '',
          subLabel: s.phone ? `SĐT: ${s.phone}` : '',
        })),
      ]
    : suppliers.map((s) => ({
        id: s.id,
        value: s.id,
        label: s.name,
        code: s.code,
        phone: s.phone || '',
        subLabel: s.phone ? `SĐT: ${s.phone}` : '',
      }));

  return (
    <Modal
      isOpen={isOpen}
      onClose={onClose}
      title={title}
      size="lg"
      footer={
        <>
          <button type="button" className="btn btn-outline" onClick={onClose} disabled={submitting}>
            Hủy
          </button>
          <button type="button" className="btn btn-primary" onClick={onSubmit} disabled={submitting}>
            {submitting ? 'Đang lưu...' : submitLabel}
          </button>
        </>
      }
    >
      <form onSubmit={onSubmit}>
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(220px, 1fr))', gap: '1rem' }}>
          <div className="form-group">
            <label className="form-label">
              Mã SKU {requireSku && <span className="req">*</span>}
            </label>
            <input
              type="text"
              className="form-input mono"
              placeholder="VD: SP001"
              value={formData.sku}
              onChange={(e) => setFormData({ ...formData, sku: e.target.value })}
              required={requireSku}
            />
          </div>

          <div className="form-group" style={{ gridColumn: 'span 2' }}>
            <label className="form-label">
              Tên Sản Phẩm <span className="req">*</span>
            </label>
            <input
              type="text"
              className="form-input"
              placeholder={isCreate ? 'VD: Nước giặt cao cấp 3.8kg' : undefined}
              value={formData.name}
              onChange={(e) => setFormData({ ...formData, name: e.target.value })}
              required
            />
          </div>

          <div className="form-group">
            <label className="form-label">Danh mục</label>
            <input
              type="text"
              className="form-input"
              placeholder={isCreate ? 'VD: Hóa mỹ phẩm' : undefined}
              value={formData.category}
              onChange={(e) => setFormData({ ...formData, category: e.target.value })}
            />
          </div>

          <div className="form-group">
            <label className="form-label">{isCreate ? 'Đơn vị tính' : 'Đơn vị tính hiển thị chính'}</label>
            <input
              type="text"
              className="form-input"
              placeholder={isCreate ? 'VD: Chai, Can, Hộp...' : undefined}
              value={formData.uom}
              onChange={(e) => setFormData({ ...formData, uom: e.target.value })}
            />
          </div>

          <div className="form-group">
            <label className="form-label">Mã vạch</label>
            <input
              type="text"
              className="form-input mono"
              placeholder={isCreate ? 'VD: 893500123456' : undefined}
              value={formData.barcode}
              onChange={(e) => setFormData({ ...formData, barcode: e.target.value })}
            />
          </div>

          <div className="form-group">
            <label className="form-label">
              {isCreate || supplierValueAsString ? 'Nhà Cung Cấp Mặc Định' : 'Nhà Cung Cấp'}
            </label>
            <SearchableSelect
              options={supplierOptions}
              value={formData.supplierId}
              onChange={(val) => setFormData({ ...formData, supplierId: val })}
              placeholder={isCreate ? '-- Chọn nhà cung cấp --' : '-- Không có / Chọn NCC --'}
              searchPlaceholder="Tìm theo tên, mã NCC, SĐT..."
              searchFields={['label', 'code', 'phone']}
            />
          </div>
        </div>

        <div style={{ height: '1px', backgroundColor: 'var(--border-color)', margin: '1.25rem 0' }} />

        {(isCreate || showPriceHeadingOnEdit) && (
          <h4 style={{ fontSize: '0.9375rem', fontWeight: 700, marginBottom: '0.875rem' }}>
            Thiết Lập Giá Bán
          </h4>
        )}

        <div
          style={{
            display: 'grid',
            gridTemplateColumns: 'repeat(auto-fit, minmax(180px, 1fr))',
            gap: '1rem',
            marginBottom: isCreate || showPriceHeadingOnEdit ? '1.25rem' : undefined,
          }}
        >
          <div className="form-group">
            <label className="form-label">{isCreate ? 'Giá Vốn' : 'Giá Vốn (Theo ĐV bé nhất)'}</label>
            <input
              type="number"
              className="form-input mono"
              min="0"
              placeholder="0"
              value={formData.unitCost ?? ''}
              onChange={(e) => setFormData({ ...formData, unitCost: e.target.value })}
            />
          </div>

          <div className="form-group">
            <label className="form-label">{isCreate ? 'Giá Bán Sỉ' : 'Giá Sỉ (Theo ĐV bé nhất)'}</label>
            <input
              type="number"
              className="form-input mono"
              min="0"
              placeholder="0"
              value={formData.wholesalePrice ?? ''}
              onChange={(e) => setFormData({ ...formData, wholesalePrice: e.target.value })}
            />
          </div>

          <div className="form-group">
            <label className="form-label">{isCreate ? 'Giá Bán Lẻ' : 'Giá Lẻ (Theo ĐV bé nhất)'}</label>
            <input
              type="number"
              className="form-input mono"
              min="0"
              placeholder="0"
              value={formData.retailPrice ?? ''}
              onChange={(e) => setFormData({ ...formData, retailPrice: e.target.value })}
            />
          </div>

          {showReorderPoint && (
            <div className="form-group">
              <label className="form-label">Định mức tồn tối thiểu</label>
              <input
                type="number"
                className="form-input mono"
                min="0"
                placeholder="Cảnh báo khi dưới mức này"
                value={formData.reorderPoint ?? ''}
                onChange={(e) => setFormData({ ...formData, reorderPoint: e.target.value })}
              />
            </div>
          )}
        </div>

        {isCreate && showInitialStockSection && (
          <>
            <h4 style={{ fontSize: '0.9375rem', fontWeight: 700, marginBottom: '0.875rem' }}>
              {isOverview ? 'Tồn Kho Ban Đầu Cho Từng Kho' : `Tồn Kho Ban Đầu Tại ${currentWarehouseObj?.name}`}
            </h4>

            {!isOverview && currentWarehouseObj ? (
              <div
                style={{
                  background: 'var(--bg-tertiary)',
                  padding: '1rem',
                  borderRadius: 'var(--radius-md)',
                  marginBottom: '0.5rem',
                }}
              >
                <div
                  style={{
                    fontSize: '0.8125rem',
                    color: 'var(--text-secondary)',
                    marginBottom: '0.75rem',
                    display: 'flex',
                    alignItems: 'center',
                    gap: '0.4rem',
                  }}
                >
                  <Info size={14} color="var(--primary)" />
                  <span>
                    Bạn đang thêm sản phẩm vào <strong>{currentWarehouseObj.name}</strong>. Tồn kho ban đầu chỉ được nhập
                    cho kho này, không nhập cho các kho khác.
                  </span>
                </div>

                <div className="form-group">
                  <label className="form-label" style={{ fontWeight: 700 }}>
                    Số Lượng Tồn Ban Đầu Tại {currentWarehouseObj.shortName || currentWarehouseObj.name}
                  </label>
                  <input
                    type="number"
                    className="form-input mono"
                    min="0"
                    placeholder="0"
                    value={formData.warehouseStocks?.[currentWarehouseObj.id] ?? ''}
                    onChange={(e) => {
                      const val = e.target.value === '' ? '' : Number(e.target.value);
                      setFormData({
                        ...formData,
                        warehouseStocks: {
                          ...formData.warehouseStocks,
                          [currentWarehouseObj.id]: val,
                        },
                      });
                    }}
                  />
                </div>
              </div>
            ) : (
              <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(140px, 1fr))', gap: '1rem' }}>
                {warehouses.map((wh) => (
                  <div key={wh.id} className="form-group">
                    <label className="form-label">{wh.shortName || wh.name}</label>
                    <input
                      type="number"
                      className="form-input mono"
                      min="0"
                      placeholder="0"
                      value={formData.warehouseStocks?.[wh.id] ?? ''}
                      onChange={(e) => {
                        const val = e.target.value === '' ? '' : Number(e.target.value);
                        setFormData({
                          ...formData,
                          warehouseStocks: {
                            ...formData.warehouseStocks,
                            [wh.id]: val,
                          },
                        });
                      }}
                    />
                  </div>
                ))}
              </div>
            )}
          </>
        )}

        <div style={{ height: '1px', backgroundColor: 'var(--border-color)', margin: '1.25rem 0' }} />

        <SubUnitsEditor
          baseUom={formData.uom}
          onBaseUomChange={(newUom) => setFormData((prev) => ({ ...prev, uom: newUom }))}
          units={productUnits}
          onChange={setProductUnits}
          disabled={submitting}
        />
      </form>
    </Modal>
  );
}
