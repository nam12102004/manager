import React from 'react';
import { Plus, Trash2 } from 'lucide-react';
import SearchableSelect from '../common/SearchableSelect';
import { formatVND, formatNumber } from '../../utils/formatters';
import { getProductStockForWarehouse } from '../../services';
import { getProductUnits, formatStockDisplay, getStockInUnit } from '../../utils/uomHelper';

export default function VoucherItemsEditor({
  type = 'export',
  title,
  addButtonLabel = 'Thêm dòng sản phẩm',
  items,
  warehouse,
  warehouses,
  products,
  selectableProducts = null,
  disableProductSelect = false,
  productPlaceholder = '-- Chọn sản phẩm --',
  highlightOutOfStock = false,
  showUomPrefixInSubLabel = false,
  onAddItem,
  onRemoveItem,
  onUpdateItem,
  setForm,
}) {
  const isImport = type === 'import';
  const priceField = isImport ? 'unitPrice' : 'salePrice';
  const uomColHeader = isImport ? 'ĐVT Nhập' : 'ĐVT Xuất';
  const qtyColHeader = isImport ? 'Số Lượng Nhập' : 'Số Lượng';
  const priceColHeader = isImport ? 'Đơn Giá Nhập' : 'Đơn Giá Bán';
  const productOptionsSource = selectableProducts || products;

  const productSelectOptions = productOptionsSource.map((p) => {
    const whStock = getProductStockForWarehouse(p, warehouse);
    const targetWh = warehouses.find((w) => w.id === warehouse);
    const whLabel = targetWh?.shortName || targetWh?.name || 'kho này';
    const priceVal = isImport ? (p.unitCost || 0) : (p.retailPrice || p.salePrice || 0);
    const priceLabel = isImport ? 'Giá nhập' : 'Giá bán';
    const prefix = showUomPrefixInSubLabel ? `ĐVT: ${p.uom || 'ĐVT'} | ` : '';
    return {
      id: p.id,
      value: p.id,
      label: p.name,
      code: p.sku || p.code,
      uom: p.uom || 'ĐVT',
      subLabel: `${prefix}Tồn ${whLabel}: ${formatStockDisplay(whStock, p.units, p.uom)} | ${priceLabel}: ${formatVND(priceVal)}`,
    };
  });

  const handleUnitChange = (idx, prod, newUnitName) => {
    const uList = getProductUnits(prod);
    const targetU = uList.find((u) => u.unitName === newUnitName) || uList[0];
    const conv = Number(targetU?.conversionRate || 1);

    const nextPrice = isImport
      ? Number(prod?.unitCost || 0) * conv
      : conv > 1
      ? targetU?.retailPrice || (prod?.retailPrice || 0) * conv
      : prod?.retailPrice || prod?.salePrice || 0;

    setForm((prev) => {
      const nextItems = [...prev.items];
      nextItems[idx] = {
        ...nextItems[idx],
        unitName: targetU?.unitName || newUnitName,
        conversionRate: conv,
        [priceField]: nextPrice || nextItems[idx][priceField],
      };
      return { ...prev, items: nextItems };
    });
  };

  return (
    <div style={{ marginBottom: '1.5rem' }}>
      <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', marginBottom: '0.75rem' }}>
        <h4 style={{ fontSize: '0.9375rem', fontWeight: 700 }}>{title}</h4>
        <button type="button" className="btn btn-outline btn-sm" onClick={onAddItem}>
          <Plus size={14} />
          <span>{addButtonLabel}</span>
        </button>
      </div>

      <div className="table-responsive" style={{ overflow: 'visible' }}>
        <table className="data-table">
          <thead>
            <tr>
              <th style={{ width: '30%' }}>Sản Phẩm</th>
              <th style={{ width: '12%' }}>{uomColHeader}</th>
              <th style={{ width: '14%', textAlign: 'center' }}>Tồn Tại Kho</th>
              <th style={{ width: '12%', textAlign: 'right' }}>{qtyColHeader}</th>
              <th style={{ width: '15%', textAlign: 'right' }}>{priceColHeader}</th>
              <th style={{ width: '12%', textAlign: 'right' }}>Thành Tiền</th>
              <th style={{ width: '5%', textAlign: 'center' }}>Xóa</th>
            </tr>
          </thead>
          <tbody>
            {items.map((item, idx) => {
              const prod = products.find((p) => p.id === Number(item.productId));
              const currentWhStock = getProductStockForWarehouse(prod, warehouse);
              const convRate = Number(item.conversionRate || 1);
              const currentUnitStock = getStockInUnit(currentWhStock, convRate);
              const lineTotal = Number(item.quantity || 0) * Number(item[priceField] || 0);
              const isOutOfStock = highlightOutOfStock && currentWhStock < Number(item.quantity || 0) * convRate;

              return (
                <tr key={idx}>
                  <td>
                    <SearchableSelect
                      disabled={disableProductSelect}
                      options={productSelectOptions}
                      value={item.productId}
                      onChange={(val) => onUpdateItem(idx, 'productId', val)}
                      placeholder={productPlaceholder}
                      searchPlaceholder="Tìm theo mã SKU, tên SP..."
                      searchFields={['label', 'code']}
                    />
                  </td>
                  <td>
                    <select
                      className="form-select"
                      value={item.unitName || prod?.uom || 'Cái'}
                      onChange={(e) => handleUnitChange(idx, prod, e.target.value)}
                    >
                      {getProductUnits(prod).map((u) => (
                        <option key={u.unitName} value={u.unitName}>
                          {u.unitName} {u.conversionRate > 1 ? `(x${u.conversionRate})` : ''}
                        </option>
                      ))}
                    </select>
                  </td>
                  <td style={{ textAlign: 'center' }}>
                    <span className={`badge badge-${isOutOfStock ? 'danger' : 'neutral'} mono`}>
                      {formatNumber(currentUnitStock)} {item.unitName || prod?.uom || ''}
                    </span>
                    {prod && prod.units && prod.units.length > 1 && (
                      <div style={{ fontSize: '0.6875rem', color: 'var(--text-muted)', marginTop: '2px' }}>
                        {formatStockDisplay(currentWhStock, prod.units, prod.uom)}
                      </div>
                    )}
                  </td>
                  <td>
                    <input
                      type="number"
                      min="0.001"
                      step="any"
                      className="form-input mono"
                      style={{ textAlign: 'right' }}
                      placeholder="0"
                      value={item.quantity ?? ''}
                      onChange={(e) => onUpdateItem(idx, 'quantity', e.target.value)}
                      required
                    />
                  </td>
                  <td>
                    <input
                      type="number"
                      min="0"
                      step="any"
                      className="form-input mono"
                      style={{ textAlign: 'right' }}
                      placeholder="0"
                      value={item[priceField] ?? ''}
                      onChange={(e) => onUpdateItem(idx, priceField, e.target.value)}
                      required
                    />
                  </td>
                  <td style={{ textAlign: 'right', fontWeight: 700 }} className="mono">
                    {formatVND(lineTotal)}
                  </td>
                  <td style={{ textAlign: 'center' }}>
                    <button
                      type="button"
                      className="btn btn-ghost btn-icon"
                      style={{ width: '28px', height: '28px', color: 'var(--danger)' }}
                      onClick={() => onRemoveItem(idx)}
                      disabled={items.length <= 1}
                    >
                      <Trash2 size={15} />
                    </button>
                  </td>
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>
    </div>
  );
}
