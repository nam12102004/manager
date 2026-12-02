import { usersApi } from '../api/endpoints';

/**
 * Frontend Business Logic & Service for User Account Management & Roles
 */
export const userService = {
  /**
   * Validate user creation form
   */
  validateUser(formData) {
    const errors = {};
    if (!formData.username || !formData.username.trim()) {
      errors.username = 'Tên đăng nhập không được để trống';
    } else if (formData.username.trim().length < 3) {
      errors.username = 'Tên đăng nhập phải có ít nhất 3 ký tự';
    }

    if (!formData.password || !formData.password.trim()) {
      errors.password = 'Mật khẩu không được để trống';
    } else if (formData.password.length < 6) {
      errors.password = 'Mật khẩu phải có ít nhất 6 ký tự';
    }

    return {
      isValid: Object.keys(errors).length === 0,
      errors,
    };
  },

  /**
   * Get all users
   */
  async getAll() {
    return await usersApi.getAll();
  },

  /**
   * Create a new user (Staff or Admin)
   */
  async create(data) {
    const validation = this.validateUser(data);
    if (!validation.isValid) {
      const firstError = Object.values(validation.errors)[0];
      throw new Error(firstError);
    }

    const payload = {
      username: data.username.trim(),
      password: data.password.trim(),
      role: data.role || 'nv',
    };

    return await usersApi.create(payload);
  },

  /**
   * Change user password
   */
  async changePassword(id, _username, newPassword) {
    if (!newPassword || newPassword.length < 6) {
      throw new Error('Mật khẩu mới phải có ít nhất 6 ký tự');
    }

    return await usersApi.changePassword(id, newPassword);
  },

  /**
   * Update role
   */
  async updateRole(id, _username, role) {
    return await usersApi.updateRole(id, role);
  },

  /**
   * Delete user
   */
  async delete(id) {
    return await usersApi.delete(id);
  },
};
