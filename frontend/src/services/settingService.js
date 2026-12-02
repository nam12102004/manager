import { ownersApi } from '../api/endpoints';

const DEFAULT_SETTINGS = {
  storeName: 'KHO HÀNG & PHÂN PHỐI TỔNG HỢP',
  storePhone: '0988.123.456',
  storeAddress: '123 Đường Số 7, KCN Vĩnh Lộc, Bình Chánh, TP.HCM',
  bankName: 'MB',
  bankAccount: '0988123456',
  accountHolder: 'NGUYEN VAN ADMIN',
};

/**
 * Thin API Service for Store Settings & Owner Profile
 */
export const settingService = {
  async getSettings() {
    try {
      const data = await ownersApi.getSettings();
      return {
        ...DEFAULT_SETTINGS,
        ...(data || {}),
      };
    } catch (err) {
      console.warn('Error loading store settings:', err);
      return { ...DEFAULT_SETTINGS, rawInfo: '' };
    }
  },

  validateSettings(data) {
    if (!data?.storeName || !data.storeName.trim()) {
      return { isValid: false, message: 'Tên cửa hàng không được để trống' };
    }
    return { isValid: true };
  },

  async saveSettings(data) {
    const validation = this.validateSettings(data);
    if (!validation.isValid) {
      throw new Error(validation.message);
    }

    return await ownersApi.updateSettings({
      storeName: data.storeName.trim(),
      storePhone: data.storePhone?.trim() || '',
      storeAddress: data.storeAddress?.trim() || '',
      bankName: data.bankName?.trim() || '',
      bankAccount: data.bankAccount?.trim() || '',
      accountHolder: data.accountHolder?.trim() || '',
      ...(data.warehouses ? { warehouses: data.warehouses } : {}),
    });
  },
};
