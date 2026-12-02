import { reportsApi } from '../api/endpoints';

const EMPTY_DASHBOARD = {
  metrics: {
    totalAllStock: 0,
    totalStockValue: 0,
    totalReceivables: 0,
    totalPayables: 0,
    totalReceivedMonth: 0,
    totalPaidMonth: 0,
    netCashflow: 0,
    productCount: 0,
    customerCount: 0,
    supplierCount: 0,
    debtCustomerCount: 0,
    debtSupplierCount: 0,
  },
  warehouseStats: [],
  lowStockProducts: [],
  recentActivities: [],
  recentExports: [],
  recentImports: [],
};

/**
 * Thin API Service for Dashboard
 */
export const dashboardService = {
  /**
   * Fetch backend-aggregated dashboard summary for a given month (YYYY-MM)
   */
  async getDashboardData(month) {
    const data = await reportsApi.getDashboard(month);
    return {
      ...EMPTY_DASHBOARD,
      ...data,
      metrics: {
        ...EMPTY_DASHBOARD.metrics,
        ...(data?.metrics || {}),
      },
      warehouseStats: data?.warehouseStats || [],
      lowStockProducts: data?.lowStockProducts || [],
      recentActivities: data?.recentActivities || [],
      recentExports: data?.recentExports || [],
      recentImports: data?.recentImports || [],
    };
  },
};
