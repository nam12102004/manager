import React from 'react';
import Modal from '../common/Modal';
import SubUnitsEditor from '../common/SubUnitsEditor';

export default function SubUnitsModal({
  isOpen,
  onClose,
  selectedProduct,
  baseUom,
  onBaseUomChange,
  units,
  onUnitsChange,
  submitting,
  onSave,
}) {
  return (
    <Modal
      isOpen={isOpen}
      onClose={onClose}
      title={`Đơn Vị Tính & Đơn Vị Hiển Thị Chính: ${selectedProduct?.name || ''}`}
      size="lg"
      footer={
        <>
          <button className="btn btn-outline" onClick={onClose} disabled={submitting}>
            Đóng
          </button>
          <button className="btn btn-primary" onClick={onSave} disabled={submitting}>
            {submitting ? 'Đang lưu...' : 'Lưu thay đổi'}
          </button>
        </>
      }
    >
      <SubUnitsEditor
        baseUom={baseUom}
        onBaseUomChange={onBaseUomChange}
        units={units}
        onChange={onUnitsChange}
        disabled={submitting}
      />
    </Modal>
  );
}
