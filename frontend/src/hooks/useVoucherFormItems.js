import { getProductUnits, getPrimaryDisplayUnit } from '../utils/uomHelper';

/**
 * Factory hook/helper returning { addItem, removeItem, updateItem } handlers
 * for either Create or Edit voucher forms (Export: salePrice, Import: unitPrice).
 */
export function useVoucherFormItems({
  setForm,
  products,
  priceField = 'salePrice',
  getFirstProduct = null,
}) {
  const resolveDefaultPrice = (prod, defUnit, conv) => {
    if (!prod) return '';
    if (priceField === 'unitPrice') {
      const cost = conv > 1 ? (prod.unitCost || 0) * conv : (prod.unitCost || 0);
      return cost || '';
    }
    const price = conv > 1
      ? (defUnit?.retailPrice || (prod.retailPrice || 0) * conv)
      : (prod.retailPrice || prod.salePrice || 0);
    return price || '';
  };

  const addItem = () => {
    const firstP = getFirstProduct ? getFirstProduct() : products[0];
    if (!firstP && products.length === 0) return;
    const prod = firstP || products[0];
    const units = prod ? getProductUnits(prod) : [];
    const defUnit = (prod ? getPrimaryDisplayUnit(prod) : null) || units.find((u) => u.isBaseUnit) || units[0];
    const conv = Number(defUnit?.conversionRate || 1);

    setForm((prev) => ({
      ...prev,
      items: [
        ...prev.items,
        {
          productId: prod ? prod.id : '',
          quantity: '',
          unitName: defUnit?.unitName || prod?.uom || 'Cái',
          conversionRate: conv,
          [priceField]: resolveDefaultPrice(prod, defUnit, conv),
        },
      ],
    }));
  };

  const removeItem = (index) => {
    setForm((prev) => ({
      ...prev,
      items: prev.items.filter((_, i) => i !== index),
    }));
  };

  const updateItem = (index, field, value) => {
    setForm((prev) => {
      const newItems = [...prev.items];
      const item = { ...newItems[index] };

      if (field === 'productId') {
        const prod = products.find((p) => p.id === Number(value));
        item.productId = Number(value);
        if (prod) {
          const units = getProductUnits(prod);
          const defUnit = getPrimaryDisplayUnit(prod) || units.find((u) => u.isBaseUnit) || units[0];
          const conv = Number(defUnit?.conversionRate || 1);
          item.unitName = defUnit?.unitName || prod.uom || 'Cái';
          item.conversionRate = conv;
          item[priceField] = resolveDefaultPrice(prod, defUnit, conv);
        }
      } else if (field === 'quantity' || field === priceField) {
        item[field] = value === '' ? '' : (isNaN(value) ? value : Number(value));
      } else {
        item[field] = value;
      }

      newItems[index] = item;
      return { ...prev, items: newItems };
    });
  };

  return { addItem, removeItem, updateItem };
}
