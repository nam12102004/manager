import { auditApi } from '../api/endpoints';

export function getDeviceInfo() {
  if (typeof window === 'undefined' || !navigator) return 'Web Browser';
  const ua = navigator.userAgent || '';
  let browser = 'Trình duyệt';
  if (ua.includes('Edg/')) browser = 'Edge';
  else if (ua.includes('Chrome/')) browser = 'Chrome';
  else if (ua.includes('Firefox/')) browser = 'Firefox';
  else if (ua.includes('Safari/') && !ua.includes('Chrome/')) browser = 'Safari';

  let os = 'Thiết bị';
  if (ua.includes('Windows NT 10.0')) os = 'Windows 10/11';
  else if (ua.includes('Windows')) os = 'Windows';
  else if (ua.includes('Macintosh')) os = 'macOS';
  else if (ua.includes('Linux')) os = 'Linux';
  else if (ua.includes('iPhone') || ua.includes('iPad')) os = 'iOS';
  else if (ua.includes('Android')) os = 'Android';

  return `${browser} (${os})`;
}

export const auditService = {
  async logAction({
    action,
    entityName,
    entityId,
    entityDisplayName,
    details,
    username = 'admin',
  }) {
    try {
      return await auditApi.createLog({
        action: action || 'UPDATE',
        entityName: entityName || 'System',
        entityId: String(entityId || ''),
        entityDisplayName: entityDisplayName || entityName || 'Hệ thống',
        details: details || '',
        username: username || 'admin',
      });
    } catch {
      return null;
    }
  },

  async getAuditLogs(params = {}) {
    const query = {};
    if (params.q && params.q.trim()) query.q = params.q.trim();
    if (params.entityName && params.entityName !== 'all') query.entityName = params.entityName;
    if (params.action && params.action !== 'all') query.action = params.action;
    if (params.username && params.username !== 'all') query.username = params.username;
    if (params.fromDate) query.fromDate = params.fromDate;
    if (params.toDate) query.toDate = params.toDate;
    if (params.page) query.page = params.page;
    if (params.pageSize) query.pageSize = params.pageSize;
    if (params.limit) query.limit = params.limit;

    const res = await auditApi.getLogs(query);
    return Array.isArray(res) ? res : (res?.items || []);
  },

  async logLogin({ username, isSuccess, note, device }) {
    try {
      return await auditApi.createLoginHistory({
        username: username || 'unknown',
        isSuccess: Boolean(isSuccess),
        device: device || getDeviceInfo(),
        note: note || (isSuccess ? 'Đăng nhập thành công' : 'Đăng nhập thất bại'),
      });
    } catch {
      return null;
    }
  },

  async getLoginHistory(params = {}) {
    const query = {};
    if (params.q && params.q.trim()) query.q = params.q.trim();
    if (params.username && params.username !== 'all') query.username = params.username;
    if (params.isSuccess !== undefined && params.isSuccess !== null && params.isSuccess !== 'all') {
      query.isSuccess = params.isSuccess === true || params.isSuccess === 'true';
    }
    if (params.page) query.page = params.page;
    if (params.pageSize) query.pageSize = params.pageSize;
    if (params.limit) query.limit = params.limit;

    const res = await auditApi.getLoginHistory(query);
    return Array.isArray(res) ? res : (res?.items || []);
  },

  async getSummaryStats() {
    const stats = await auditApi.getSummary();
    return {
      totalEdits: stats?.totalEdits ?? 0,
      editsToday: stats?.editsToday ?? 0,
      totalLogins: stats?.totalLogins ?? 0,
      successfulLogins: stats?.successfulLogins ?? 0,
      failedLogins: stats?.failedLogins ?? 0,
      lastActive: stats?.lastActive ?? null,
    };
  },
};
