import React from 'react';
import Modal from '../common/Modal';
import SearchableSelect from '../common/SearchableSelect';

export default function PartnerFormModal({
  isOpen,
  onClose,
  mode = 'create',
  partnerType = 'customer',
  selectedPartner = null,
  formData,
  setFormData,
  regionOptions,
  submitting,
  onSubmit,
}) {
  const isCreate = mode === 'create';
  const isSupplier = partnerType === 'supplier';

  const title = isCreate
    ? isSupplier
      ? 'Thêm Mới Nhà Cung Cấp'
      : 'Thêm Mới Khách Hàng'
    : isSupplier
    ? `Chỉnh Sửa NCC: ${selectedPartner?.name || ''}`
    : `Chỉnh Sửa: ${selectedPartner?.name || ''}`;

  const submitLabel = submitting
    ? 'Đang lưu...'
    : isCreate
    ? isSupplier
      ? 'Thêm nhà cung cấp'
      : 'Thêm khách hàng'
    : 'Lưu thay đổi';

  return (
    <Modal
      isOpen={isOpen}
      onClose={onClose}
      title={title}
      size="lg"
      footer={
        <>
          <button className="btn btn-outline" onClick={onClose} disabled={submitting}>
            Hủy
          </button>
          <button className="btn btn-primary" onClick={onSubmit} disabled={submitting}>
            {submitLabel}
          </button>
        </>
      }
    >
      <form onSubmit={onSubmit}>
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(220px, 1fr))', gap: '1rem' }}>
          {isCreate && (
            <div className="form-group">
              <label className="form-label">
                {isSupplier ? 'Mã NCC' : 'Mã Khách Hàng'}
              </label>
              <input
                type="text"
                className="form-input mono"
                placeholder={isSupplier ? 'VD: NCC001' : 'VD: KH001'}
                value={formData.code}
                onChange={(e) => setFormData({ ...formData, code: e.target.value })}
              />
            </div>
          )}

          <div className="form-group" style={{ gridColumn: 'span 2' }}>
            <label className="form-label">
              {isSupplier ? 'Tên Nhà Cung Cấp' : 'Tên Khách Hàng'} <span className="req">*</span>
            </label>
            <input
              type="text"
              className="form-input"
              placeholder={
                isCreate
                  ? isSupplier
                    ? 'VD: Tổng Kho Phân Phối Miền Nam'
                    : 'VD: Công ty TNHH Hoàng Gia hoặc Nguyễn Văn A'
                  : undefined
              }
              value={formData.name}
              onChange={(e) => setFormData({ ...formData, name: e.target.value })}
              required
            />
          </div>

          <div className="form-group" style={isCreate && !isSupplier ? undefined : { gridColumn: 'span 2' }}>
            <label className="form-label">Số điện thoại (Nhập nhiều số cách nhau bởi phẩy hoặc /)</label>
            <input
              type="text"
              className="form-input mono"
              placeholder={isSupplier ? 'VD: 0912345678, 0987654321' : 'VD: 0987654321, 0912345678'}
              value={formData.phone}
              onChange={(e) => setFormData({ ...formData, phone: e.target.value })}
            />
          </div>

          <div className="form-group">
            <label className="form-label">Email</label>
            <input
              type="email"
              className="form-input"
              placeholder={isCreate ? (isSupplier ? 'VD: supplier@example.com' : 'VD: khachhang@gmail.com') : undefined}
              value={formData.email}
              onChange={(e) => setFormData({ ...formData, email: e.target.value })}
            />
          </div>

          {isSupplier && (
            <div className="form-group">
              <label className="form-label">
                {isCreate ? 'Số tài khoản ngân hàng' : 'Tài khoản ngân hàng'}
              </label>
              <input
                type="text"
                className="form-input mono"
                placeholder={isCreate ? 'VD: 1903... Techcombank' : undefined}
                value={formData.bankAccount}
                onChange={(e) => setFormData({ ...formData, bankAccount: e.target.value })}
              />
            </div>
          )}

          <div className="form-group">
            <label className="form-label">Khu Vực</label>
            <SearchableSelect
              allowCustom={true}
              options={regionOptions}
              value={formData.region}
              onChange={(val) => setFormData({ ...formData, region: val })}
              placeholder="-- Chọn hoặc gõ khu vực mới --"
              searchPlaceholder="Tìm hoặc gõ khu vực mới..."
            />
          </div>

          <div className="form-group" style={{ gridColumn: 'span 2' }}>
            <label className="form-label">
              {isCreate && isSupplier ? 'Địa chỉ trụ sở / kho' : 'Địa chỉ'}
            </label>
            <input
              type="text"
              className="form-input"
              placeholder={
                isCreate
                  ? isSupplier
                    ? 'VD: Lô A4, KCN Tân Bình, TP.HCM'
                    : 'VD: 123 Nguyễn Trãi, Quận 1, TP.HCM'
                  : undefined
              }
              value={formData.address}
              onChange={(e) => setFormData({ ...formData, address: e.target.value })}
            />
          </div>

          {!isCreate && (
            <div className="form-group" style={{ gridColumn: 'span 2' }}>
              <label className="form-label">Ghi chú</label>
              <textarea
                className="form-textarea"
                rows={2}
                value={formData.notes}
                onChange={(e) => setFormData({ ...formData, notes: e.target.value })}
              />
            </div>
          )}
        </div>

        {isCreate && (
          <>
            <div style={{ height: '1px', backgroundColor: 'var(--border-color)', margin: '1.25rem 0' }} />

            {!isSupplier ? (
              <>
                <h4 style={{ fontSize: '0.9375rem', fontWeight: 700, marginBottom: '0.875rem' }}>
                  Thiết Lập Công Nợ Ban Đầu
                </h4>

                <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: '1rem', marginBottom: '1rem' }}>
                  <div className="form-group">
                    <label className="form-label">Dư nợ ban đầu</label>
                    <input
                      type="number"
                      className="form-input mono"
                      placeholder="0"
                      value={formData.initialDebt ?? ''}
                      onChange={(e) => setFormData({ ...formData, initialDebt: e.target.value })}
                    />
                  </div>
                  <div className="form-group">
                    <label className="form-label">Kho ghi nhận nợ đầu</label>
                    <select
                      className="form-select"
                      value={formData.initialDebtWarehouse || 'warehouse1'}
                      onChange={(e) => setFormData({ ...formData, initialDebtWarehouse: e.target.value })}
                    >
                      <option value="warehouse1">Kho 1</option>
                      <option value="warehouse2">Kho 2</option>
                      <option value="warehouse3">Kho 3</option>
                    </select>
                  </div>
                </div>

                <div className="form-group">
                  <label className="form-label">Ghi chú thêm</label>
                  <textarea
                    className="form-textarea"
                    rows={2}
                    placeholder="VD: Khách sỉ đại lý cấp 1..."
                    value={formData.notes}
                    onChange={(e) => setFormData({ ...formData, notes: e.target.value })}
                  />
                </div>
              </>
            ) : (
              <>
                <div className="form-group" style={{ marginBottom: '1rem' }}>
                  <label className="form-label">Dư nợ ban đầu</label>
                  <input
                    type="number"
                    className="form-input mono"
                    placeholder="0"
                    value={formData.initialDebt ?? ''}
                    onChange={(e) => setFormData({ ...formData, initialDebt: e.target.value })}
                  />
                </div>

                <div className="form-group">
                  <label className="form-label">Ghi chú</label>
                  <textarea
                    className="form-textarea"
                    rows={2}
                    value={formData.notes}
                    onChange={(e) => setFormData({ ...formData, notes: e.target.value })}
                  />
                </div>
              </>
            )}
          </>
        )}
      </form>
    </Modal>
  );
}
