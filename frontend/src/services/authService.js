import { authApi } from '../api/endpoints';
import { getDeviceInfo } from './auditService';

const USER_STORAGE_KEY = 'debt_manager_user';
const LEGACY_TOKEN_KEY = 'debt_manager_token';

/**
 * Frontend Service for Simple/Normal User Authentication
 */
export const authService = {
  getCurrentUser() {
    try {
      const saved = localStorage.getItem(USER_STORAGE_KEY);
      if (!saved) return null;
      return JSON.parse(saved);
    } catch {
      localStorage.removeItem(USER_STORAGE_KEY);
      return null;
    }
  },

  isAuthenticated() {
    return !!this.getCurrentUser();
  },

  async login(username, password) {
    if (!username || !username.trim() || !password || !password.trim()) {
      throw new Error('Vui lòng nhập đầy đủ tên đăng nhập và mật khẩu');
    }

    const res = await authApi.login({
      username: username.trim(),
      password: password.trim(),
      device: getDeviceInfo(),
    });

    const user = {
      username: res.username || username.trim(),
      role: res.role || 'admin',
    };

    localStorage.setItem(USER_STORAGE_KEY, JSON.stringify(user));
    localStorage.removeItem(LEGACY_TOKEN_KEY);

    return user;
  },

  logout() {
    const user = this.getCurrentUser();
    if (user) {
      authApi.logout().catch(() => {});
    }
    localStorage.removeItem(USER_STORAGE_KEY);
    localStorage.removeItem(LEGACY_TOKEN_KEY);
  },
};
