import React from 'react';
import Modal from '../common/Modal';
import ConfirmModal from '../common/ConfirmModal';

export default function WarehouseModals({
  isRenameOpen,
  onCloseRename,
  renameData,
  setRenameData,
  onSubmitRename,
  isAddOpen,
  onCloseAdd,
  addData,
  setAddData,
  onSubmitAdd,
  isDeleteConfirmOpen,
  onCloseDeleteConfirm,
  warehouseToDelete,
  onConfirmDelete,
  submitting,
}) {
  return (
    <>
      <Modal
        isOpen={isRenameOpen}
        onClose={onCloseRename}
        title="Đổi Tên Kho Hàng"
        size="md"
        footer={
          <>
            <button className="btn btn-outline" onClick={onCloseRename} disabled={submitting}>
              Hủy
            </button>
            <button className="btn btn-primary" onClick={onSubmitRename} disabled={submitting}>
              {submitting ? 'Đang lưu...' : 'Lưu tên mới'}
            </button>
          </>
        }
      >
        <form onSubmit={onSubmitRename}>
          <div className="form-group">
            <label className="form-label">Mã Kho (Định danh hệ thống)</label>
            <input
              type="text"
              className="form-input mono"
              value={renameData.id}
              disabled
              style={{ background: 'var(--bg-tertiary)' }}
            />
          </div>

          <div className="form-group">
            <label className="form-label">
              Tên Kho Đầy Đủ <span className="req">*</span>
            </label>
            <input
              type="text"
              className="form-input"
              placeholder="VD: Kho Trung Tâm - KCN Vĩnh Lộc"
              value={renameData.name}
              onChange={(e) => setRenameData({ ...renameData, name: e.target.value })}
              required
            />
          </div>

          <div className="form-group">
            <label className="form-label">Tên Viết Tắt Hiển Thị Trên Bảng & Menu</label>
            <input
              type="text"
              className="form-input"
              placeholder="VD: Kho 1"
              value={renameData.shortName}
              onChange={(e) => setRenameData({ ...renameData, shortName: e.target.value })}
            />
          </div>
        </form>
      </Modal>

      <Modal
        isOpen={isAddOpen}
        onClose={onCloseAdd}
        title="Thêm Kho Hàng Mới"
        size="md"
        footer={
          <>
            <button className="btn btn-outline" onClick={onCloseAdd} disabled={submitting}>
              Hủy
            </button>
            <button className="btn btn-primary" onClick={onSubmitAdd} disabled={submitting}>
              {submitting ? 'Đang tạo...' : 'Tạo kho hàng'}
            </button>
          </>
        }
      >
        <form onSubmit={onSubmitAdd}>
          <div className="form-group">
            <label className="form-label">
              Tên Kho Đầy Đủ <span className="req">*</span>
            </label>
            <input
              type="text"
              className="form-input"
              placeholder="VD: Kho Đà Nẵng, Kho Cần Thơ..."
              value={addData.name}
              onChange={(e) => setAddData({ ...addData, name: e.target.value })}
              required
              autoFocus
            />
          </div>

          <div className="form-group">
            <label className="form-label">Tên Viết Tắt (Hiển thị thẻ tab & bảng)</label>
            <input
              type="text"
              className="form-input"
              placeholder="VD: Kho 4, Kho ĐN..."
              value={addData.shortName}
              onChange={(e) => setAddData({ ...addData, shortName: e.target.value })}
            />
          </div>

          <div className="form-group">
            <label className="form-label">Địa Chỉ / Vị Trí Kho</label>
            <input
              type="text"
              className="form-input"
              placeholder="VD: 123 Đường Số 5, P. Hòa Khánh..."
              value={addData.address || ''}
              onChange={(e) => setAddData({ ...addData, address: e.target.value })}
            />
          </div>

          <div className="form-group">
            <label className="form-label">Ghi Chú</label>
            <textarea
              className="form-textarea"
              rows={2}
              placeholder="Ghi chú thêm về kho..."
              value={addData.note || ''}
              onChange={(e) => setAddData({ ...addData, note: e.target.value })}
            />
          </div>
        </form>
      </Modal>

      <ConfirmModal
        isOpen={isDeleteConfirmOpen}
        onClose={onCloseDeleteConfirm}
        onConfirm={onConfirmDelete}
        title="Xác Nhận Xóa Kho Hàng"
        message={`Bạn có chắc chắn muốn xóa kho "${warehouseToDelete?.name || ''}" (${warehouseToDelete?.id || ''}) không? Thao tác này sẽ xóa định danh kho khỏi hệ thống.`}
        confirmText="Xóa kho"
        isDanger={true}
        isLoading={submitting}
      />
    </>
  );
}
