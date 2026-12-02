import { productsApi, suppliersApi } from '../api/endpoints';

/**
 * Frontend API Service & Form Helpers for Products & Inventory Management
 */
export const productService = {
  /**
   * Validate product creation/update form
   */
  validateProduct(formData) {
    const errors = {};
    if (!formData.name || !formData.name.trim()) {
      errors.name = 'Tên sản phẩm không được để trống';
    }
    if (formData.unitCost !== undefined && Number(formData.unitCost) < 0) {
      errors.unitCost = 'Giá vốn không được âm';
    }
    if (formData.salePrice !== undefined && Number(formData.salePrice) < 0) {
      errors.salePrice = 'Giá bán không được âm';
    }
    return {
      isValid: Object.keys(errors).length === 0,
      errors,
    };
  },

  /**
   * Validate stock adjustment
   */
  validateStockAdjustment({ warehouse, delta, newStock, reason }) {
    if (!warehouse) {
      return { isValid: false, message: 'Vui lòng chọn kho cần điều chỉnh' };
    }
    if (newStock === undefined && (delta === undefined || Number(delta) === 0)) {
      return { isValid: false, message: 'Vui lòng nhập tồn kho mới hoặc số lượng điều chỉnh khác 0' };
    }
    if (!reason || !reason.trim()) {
      return { isValid: false, message: 'Vui lòng chọn hoặc nhập lý do kiểm kê' };
    }
    return { isValid: true };
  },

  // ================= API Wrappers =================
  async getAll(params) {
    return await productsApi.getAll(params);
  },

  async getById(id) {
    return await productsApi.getById(id);
  },

  async create(data) {
    const validation = this.validateProduct(data);
    if (!validation.isValid) {
      const firstError = Object.values(validation.errors)[0];
      throw new Error(firstError);
    }
    return await productsApi.create(data);
  },

  async update(id, data) {
    const validation = this.validateProduct(data);
    if (!validation.isValid) {
      const firstError = Object.values(validation.errors)[0];
      throw new Error(firstError);
    }
    return await productsApi.update(id, data);
  },

  async adjustStock(id, adjustData) {
    const validation = this.validateStockAdjustment(adjustData);
    if (!validation.isValid) {
      throw new Error(validation.message);
    }
    return await productsApi.adjustStock(id, adjustData);
  },

  async getStockHistory(id, paramsOrMonth) {
    return await productsApi.getStockHistory(id, paramsOrMonth);
  },

  async getCategories() {
    return await productsApi.getCategories();
  },

  async getLedger(id, params = {}) {
    return await productsApi.getLedger(id, params);
  },

  async getDependencies() {
    const supps = await suppliersApi.getAll();
    return {
      suppliers: Array.isArray(supps) ? supps : [],
    };
  },
};
