import { ownersApi } from '../api/endpoints';

export const DEFAULT_WAREHOUSES = [
  { id: 'warehouse1', name: 'Kho 1 (Mặc định)', shortName: 'Kho 1', color: 'primary' },
  { id: 'warehouse2', name: 'Kho 2', shortName: 'Kho 2', color: 'info' },
  { id: 'warehouse3', name: 'Kho 3', shortName: 'Kho 3', color: 'purple' },
];

const LOCAL_STORAGE_KEY = 'debtmanager_warehouses_cache';

const syncCache = (warehouses) => {
  if (!Array.isArray(warehouses) || warehouses.length === 0) return DEFAULT_WAREHOUSES;
  try {
    localStorage.setItem(LOCAL_STORAGE_KEY, JSON.stringify(warehouses));
  } catch {
    // ignore storage errors
  }
  return warehouses;
};

const emitUpdated = (warehouses) => {
  window.dispatchEvent(new CustomEvent('warehouses-updated', { detail: warehouses }));
};

/**
 * Universal helper to get stock quantity of a product in a given warehouse
 */
export const getProductStockForWarehouse = (product, whId) => {
  if (!product) return 0;
  if (product.warehouseStocks && product.warehouseStocks[whId] !== undefined) {
    return Number(product.warehouseStocks[whId] || 0);
  }
  if (whId === 'warehouse1') return Number(product.stockWarehouse1 || 0);
  if (whId === 'warehouse2') return Number(product.stockWarehouse2 || 0);
  if (whId === 'warehouse3') return Number(product.stockWarehouse3 || 0);
  return 0;
};

/**
 * Thin API Service + local UI cache for Warehouses
 */
export const warehouseService = {
  async getWarehouses() {
    try {
      const list = await ownersApi.getWarehouses();
      if (Array.isArray(list) && list.length > 0) {
        return syncCache(list);
      }
    } catch (err) {
      console.warn('Error loading warehouses from backend:', err);
    }

    return this.getWarehousesSync();
  },

  getWarehousesSync() {
    try {
      const cached = localStorage.getItem(LOCAL_STORAGE_KEY);
      if (cached) {
        const parsed = JSON.parse(cached);
        if (Array.isArray(parsed) && parsed.length > 0) {
          return parsed;
        }
      }
    } catch {
      // ignore
    }
    return DEFAULT_WAREHOUSES;
  },

  async addWarehouse({ name, shortName, color, address, note }) {
    const updated = await ownersApi.addWarehouse({ name, shortName, color, address, note });
    syncCache(updated);
    emitUpdated(updated);
    return updated;
  },

  async renameWarehouse(warehouseId, newName, newShortName, color = null, address = null, note = null) {
    const updated = await ownersApi.updateWarehouse(warehouseId, {
      name: newName,
      shortName: newShortName,
      color,
      address,
      note,
    });
    syncCache(updated);
    emitUpdated(updated);
    return updated;
  },

  async deleteWarehouse(warehouseId) {
    const updated = await ownersApi.deleteWarehouse(warehouseId);
    syncCache(updated);
    emitUpdated(updated);
    return updated;
  },

  getWarehouseMap(warehouses = null) {
    const list = warehouses || this.getWarehousesSync();
    const map = {};
    list.forEach((w) => {
      map[w.id] = w.name;
    });
    return map;
  },

  getWarehouseName(whId, warehouses = null) {
    if (!whId) return 'Không xác định';
    const list = warehouses || this.getWarehousesSync();
    const found = list.find((w) => w.id === whId);
    return found ? found.name : whId;
  },
};
