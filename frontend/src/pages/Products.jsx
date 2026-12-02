import React, { useState, useEffect } from 'react';
import {
  Boxes,
  Plus,
  Edit2,
  Edit3,
  Sliders,
  History,
  AlertTriangle,
  RefreshCw,
  Building,
  CheckCircle2,
  Package,
  ArrowRightLeft,
  ArrowDownLeft,
  ArrowUpRight,
  ShieldAlert,
  Layers,
  Warehouse as WarehouseIcon,
  ChevronRight,
  ChevronLeft,
  Menu,
  Coins,
  DollarSign,
  X,
  Trash2,
  BarChart2,
  ReceiptText,
  Truck,
} from 'lucide-react';
import { formatVND, formatNumber, getCurrentMonthStr, getCurrentDateStr } from '../utils/formatters';
import { STOCK_ADJUST_REASONS } from '../utils/constants';
import { useNotification } from '../context/NotificationContext';
import SearchBar from '../components/common/SearchBar';
import StatCard from '../components/common/StatCard';
import EmptyState from '../components/common/EmptyState';
import SearchableSelect from '../components/common/SearchableSelect';
import SortDropdown from '../components/common/SortDropdown';
import SubUnitsModal from '../components/products/SubUnitsModal';
import StockAdjustModal from '../components/products/StockAdjustModal';
import WarehouseModals from '../components/products/WarehouseModals';
import ProductFormModal from '../components/products/ProductFormModal';
import StockHistoryDrawer from '../components/products/StockHistoryDrawer';
import Pagination from '../components/common/Pagination';
import WarehouseSalesTab from '../components/warehouse/WarehouseSalesTab';
import EntityTransactionLedger from '../components/common/EntityTransactionLedger';
import WarehouseMetricCheckboxes, { loadSavedMetrics, getMetricTimeParams } from '../components/common/WarehouseMetricCheckboxes';
import { productService, warehouseService } from '../services';
import useDragScroll from '../hooks/useDragScroll';
import TableScrollContainer from '../components/common/TableScrollContainer';
import {
  getProductUnits,
  getBaseUnit,
  getPrimaryDisplayUnit,
  saveDisplayUnitForProduct,
  loadDisplayUnitsMap,
  convertQtyToDisplayUnit,
  getDisplayPrices,
  formatStockDisplay,
} from '../utils/uomHelper';

const PRODUCT_SORT_OPTIONS = [
  { value: 'default', label: 'Sắp xếp: Mặc định' },
  { value: 'stock_desc', label: 'Tồn kho: Nhiều nhất → Ít nhất' },
  { value: 'stock_asc', label: 'Tồn kho: Ít nhất → Nhiều nhất' },
  { value: 'cost_desc', label: 'Giá vốn: Cao nhất → Thấp nhất' },
  { value: 'cost_asc', label: 'Giá vốn: Thấp nhất → Cao nhất' },
  { value: 'wholesale_desc', label: 'Giá sỉ: Cao nhất → Thấp nhất' },
  { value: 'wholesale_asc', label: 'Giá sỉ: Thấp nhất → Cao nhất' },
  { value: 'retail_desc', label: 'Giá lẻ: Cao nhất → Thấp nhất' },
  { value: 'retail_asc', label: 'Giá lẻ: Thấp nhất → Cao nhất' },
];

export default function Products({ initialWarehouse = 'overview', onWarehouseChange }) {
  const tableContainerRef = useDragScroll();
  const notify = useNotification();

  const [products, setProducts] = useState([]);
  const [suppliers, setSuppliers] = useState([]);
  const [loading, setLoading] = useState(false);

  // Pagination states (15 items per page)
  const [currentPage, setCurrentPage] = useState(1);
  const [totalPages, setTotalPages] = useState(1);
  const [totalCount, setTotalCount] = useState(0);
  const [serverSummary, setServerSummary] = useState({
    totalStockQty: 0,
    totalCostVal: 0,
    totalWholesaleVal: 0,
    totalRetailVal: 0,
  });
  const isFirstFilterChange = React.useRef(true);

  // Warehouses list
  const [warehouses, setWarehouses] = useState(() => warehouseService.getWarehousesSync());
  const [selectedWarehouse, setSelectedWarehouse] = useState(initialWarehouse || 'overview');

  // Filters & Sorting
  const [searchQuery, setSearchQuery] = useState('');
  const [selectedSupplierId, setSelectedSupplierId] = useState('');
  const [selectedCategory, setSelectedCategory] = useState('ALL'); // 'ALL' | 'NONE' | category name
  const [categories, setCategories] = useState([]);
  const [categoryCounts, setCategoryCounts] = useState({});
  const [supplierCounts, setSupplierCounts] = useState({});
  const categoryTabsRef = React.useRef(null);
  const supplierTabsRef = React.useRef(null);
  const isFirstTimeChange = React.useRef(true);
  const [sortBy, setSortBy] = useState('default');
  const [warehouseViewMode, setWarehouseViewMode] = useState('inventory'); // 'inventory' | 'sales'
  const [ledgerProduct, setLedgerProduct] = useState(null);
  const [visibleMetrics, setVisibleMetrics] = useState(() =>
    loadSavedMetrics('dm_product_metrics_v3')
  );

  // Modals state
  const [isCreateOpen, setIsCreateOpen] = useState(false);
  const [isEditOpen, setIsEditOpen] = useState(false);
  const [isAdjustOpen, setIsAdjustOpen] = useState(false);
  const [isHistoryOpen, setIsHistoryOpen] = useState(false);
  const [isSubUnitOpen, setIsSubUnitOpen] = useState(false);
  const [productUnits, setProductUnits] = useState([]);
  const [displayUnitOverrides, setDisplayUnitOverrides] = useState(() => loadDisplayUnitsMap());

  // Warehouse Management Modals
  const [isAddWarehouseOpen, setIsAddWarehouseOpen] = useState(false);
  const [addWarehouseData, setAddWarehouseData] = useState({
    name: '',
    shortName: '',
    color: 'primary',
    address: '',
    note: '',
  });

  const [isRenameWarehouseOpen, setIsRenameWarehouseOpen] = useState(false);
  const [renameWarehouseData, setRenameWarehouseData] = useState({
    id: '',
    name: '',
    shortName: '',
    color: 'primary',
    address: '',
    note: '',
  });

  const [isDeleteWhConfirmOpen, setIsDeleteWhConfirmOpen] = useState(false);
  const [warehouseToDelete, setWarehouseToDelete] = useState(null);

  const [selectedProduct, setSelectedProduct] = useState(null);
  const [historyRecords, setHistoryRecords] = useState([]);
  const [historyTimeMode, setHistoryTimeMode] = useState('month'); // 'month' | 'day'
  const [historyMonth, setHistoryMonth] = useState(getCurrentMonthStr());
  const [historyDate, setHistoryDate] = useState(getCurrentDateStr());
  const [historyFromDate, setHistoryFromDate] = useState(getCurrentDateStr());
  const [historyToDate, setHistoryToDate] = useState(getCurrentDateStr());
  const [historyLoading, setHistoryLoading] = useState(false);

  // Form states
  const [formData, setFormData] = useState({
    sku: '',
    name: '',
    category: '',
    uom: 'Cái',
    barcode: '',
    supplierId: '',
    unitCost: 0,
    wholesalePrice: 0,
    retailPrice: 0,
    warehouseStocks: {},
    stockWarehouse1: 0,
    stockWarehouse2: 0,
    stockWarehouse3: 0,
    reorderPoint: 5,
  });

  const [adjustData, setAdjustData] = useState({
    warehouse: 'warehouse1',
    mode: 'delta', // 'delta' or 'quantity'
    delta: '',
    quantity: 0,
    reason: STOCK_ADJUST_REASONS[0],
    note: '',
  });

  const [submitting, setSubmitting] = useState(false);

  // Synchronize with parent initialWarehouse prop if changed
  useEffect(() => {
    if (initialWarehouse && initialWarehouse !== selectedWarehouse) {
      setSelectedWarehouse(initialWarehouse);
    }
  }, [initialWarehouse]);

  // Load warehouses from warehouseService
  useEffect(() => {
    warehouseService.getWarehouses().then((res) => {
      if (res && Array.isArray(res)) setWarehouses(res);
    });

    const handleWhUpdate = (e) => {
      if (e.detail && Array.isArray(e.detail)) {
        setWarehouses(e.detail);
      } else {
        warehouseService.getWarehouses().then((res) => setWarehouses(res));
      }
    };

    window.addEventListener('warehouses-updated', handleWhUpdate);
    return () => window.removeEventListener('warehouses-updated', handleWhUpdate);
  }, []);

  // Load suppliers dependencies & category list
  useEffect(() => {
    productService.getDependencies().then((res) => {
      if (res?.suppliers) setSuppliers(res.suppliers);
    }).catch(() => {});
    productService.getCategories().then((res) => {
      if (Array.isArray(res)) setCategories(res);
    }).catch(() => {});
  }, []);

  // Load products with server-side pagination (15 items/page)
  const loadProducts = React.useCallback(async (page = currentPage) => {
    setLoading(true);
    try {
      const timeParams = getMetricTimeParams(visibleMetrics);
      const parsedSupplierId =
        selectedSupplierId === 'NONE'
          ? -1
          : selectedSupplierId
          ? Number(selectedSupplierId)
          : undefined;

      const res = await productService.getAll({
        page,
        pageSize: 15,
        q: searchQuery || undefined,
        supplierId: parsedSupplierId,
        warehouse: selectedWarehouse,
        sortBy: sortBy !== 'default' ? sortBy : undefined,
        category: selectedCategory !== 'ALL' ? selectedCategory : undefined,
        fromDate: timeParams.fromDate,
        toDate: timeParams.toDate,
      });

      if (res && res.items) {
        setProducts(res.items);
        setCurrentPage(res.page || page);
        setTotalPages(res.totalPages || 1);
        setTotalCount(res.totalCount || 0);
        setCategoryCounts(res.categoryCounts || {});
        setSupplierCounts(res.supplierCounts || {});
        setServerSummary({
          totalStockQty: res.totalStockQty || 0,
          totalCostVal: res.totalCostVal || 0,
          totalWholesaleVal: res.totalWholesaleVal || 0,
          totalRetailVal: res.totalRetailVal || 0,
        });
      } else if (Array.isArray(res)) {
        setProducts(res);
        setTotalCount(res.length);
        setTotalPages(Math.ceil(res.length / 15) || 1);
      }
    } catch (err) {
      notify.error(err.message || 'Không thể tải danh sách sản phẩm');
    } finally {
      setLoading(false);
    }
  }, [currentPage, searchQuery, selectedSupplierId, selectedWarehouse, sortBy, selectedCategory, visibleMetrics.timeMode, visibleMetrics.timeDate, visibleMetrics.timeMonth, visibleMetrics.timeFromDate, visibleMetrics.timeToDate, notify]);

  // Initial & page change load
  useEffect(() => {
    loadProducts(currentPage);
  }, [currentPage]);

  // Reload current page when metric time filter changes
  useEffect(() => {
    if (isFirstTimeChange.current) {
      isFirstTimeChange.current = false;
      return;
    }
    loadProducts(currentPage);
  }, [visibleMetrics.timeMode, visibleMetrics.timeDate, visibleMetrics.timeMonth, visibleMetrics.timeFromDate, visibleMetrics.timeToDate]);

  // Reset to page 1 on filters or search change
  useEffect(() => {
    if (isFirstFilterChange.current) {
      isFirstFilterChange.current = false;
      return;
    }
    if (currentPage === 1) {
      loadProducts(1);
    } else {
      setCurrentPage(1);
    }
  }, [searchQuery, selectedSupplierId, selectedWarehouse, sortBy, selectedCategory]);

  const loadData = () => {
    productService.getCategories().then((res) => {
      if (Array.isArray(res)) setCategories(res);
    }).catch(() => {});
    return loadProducts(currentPage);
  };

  const scrollCategoryTabs = (direction) => {
    if (categoryTabsRef.current) {
      categoryTabsRef.current.scrollBy({ left: direction === 'left' ? -220 : 220, behavior: 'smooth' });
    }
  };

  const scrollSupplierTabs = (direction) => {
    if (supplierTabsRef.current) {
      supplierTabsRef.current.scrollBy({ left: direction === 'left' ? -220 : 220, behavior: 'smooth' });
    }
  };

  // Total across all categories & suppliers
  const allCategoriesCount = Object.values(categoryCounts).reduce((sum, n) => sum + Number(n || 0), 0);
  const allSuppliersCount = Object.values(supplierCounts).reduce((sum, n) => sum + Number(n || 0), 0);

  // Cascading horizontal filter logic:
  // When category is selected, filter suppliers to only those with count > 0 (or selected).
  // When unselected (ALL), restore all suppliers.
  const visibleSuppliers = React.useMemo(() => {
    if (selectedCategory === 'ALL') {
      return suppliers;
    }
    return suppliers.filter((sup) => {
      const supKey = String(sup.id);
      const count = supplierCounts[supKey] || 0;
      const isSelected = String(selectedSupplierId) === supKey;
      return count > 0 || isSelected;
    });
  }, [suppliers, selectedCategory, supplierCounts, selectedSupplierId]);

  const showNoneSupplier = selectedCategory !== 'ALL'
    ? (supplierCounts.NONE || 0) > 0 || selectedSupplierId === 'NONE'
    : (supplierCounts.NONE || 0) > 0;

  // When supplier is selected, filter categories to only those with count > 0 (or selected).
  // When unselected (''), restore all categories.
  const visibleCategories = React.useMemo(() => {
    if (!selectedSupplierId) {
      return categories;
    }
    return categories.filter((cat) => {
      const count = categoryCounts[cat.trim()] ?? categoryCounts[cat] ?? 0;
      const isSelected = selectedCategory === cat || (selectedCategory && selectedCategory.trim() === cat.trim());
      return count > 0 || isSelected;
    });
  }, [categories, selectedSupplierId, categoryCounts, selectedCategory]);

  const showNoneCategory = Boolean(selectedSupplierId)
    ? (categoryCounts.NONE || 0) > 0 || selectedCategory === 'NONE'
    : (categoryCounts.NONE || 0) > 0;

  // Current active warehouse object if in specific warehouse mode
  const currentWarehouseObj = warehouses.find((w) => w.id === selectedWarehouse);
  const isOverview = selectedWarehouse === 'overview';

  // Helper to get stock of product for a specific warehouse
  const getProductStockForWarehouse = (product, whId) => {
    if (!product) return 0;
    if (product.warehouseStocks && product.warehouseStocks[whId] !== undefined) {
      return Number(product.warehouseStocks[whId] || 0);
    }
    if (whId === 'warehouse1') return Number(product.stockWarehouse1 || 0);
    if (whId === 'warehouse2') return Number(product.stockWarehouse2 || 0);
    if (whId === 'warehouse3') return Number(product.stockWarehouse3 || 0);
    return 0;
  };

  const displayedProducts = products;
  const sortedAndDisplayedProducts = products;

  // Dynamic Totals Summary directly from backend database calculations
  const summary = React.useMemo(() => {
    return {
      totalItems: totalCount,
      totalStockQty: serverSummary.totalStockQty,
      totalCostVal: serverSummary.totalCostVal,
      totalWholesaleVal: serverSummary.totalWholesaleVal,
      totalRetailVal: serverSummary.totalRetailVal,
    };
  }, [totalCount, serverSummary]);

  const handleTabSelect = (tabId) => {
    setSelectedWarehouse(tabId);
    onWarehouseChange?.(tabId);
  };

  // Open Create Modal
  const handleOpenCreate = () => {
    const initialStocks = {};
    warehouses.forEach((w) => {
      initialStocks[w.id] = 0;
    });

    setFormData({
      sku: '',
      name: '',
      category: '',
      uom: 'Cái',
      barcode: '',
      supplierId: '',
      unitCost: '',
      wholesalePrice: '',
      retailPrice: '',
      warehouseStocks: {},
      stockWarehouse1: '',
      stockWarehouse2: '',
      stockWarehouse3: '',
      reorderPoint: 5,
    });
    setProductUnits([{ unitName: 'Cái', conversionRate: 1, isBaseUnit: true }]);
    setIsCreateOpen(true);
  };

  // Open Edit Modal
  const handleOpenEdit = (product) => {
    setSelectedProduct(product);
    const primaryUnit = getPrimaryDisplayUnit(product, displayUnitOverrides[String(product.id)]);
    setFormData({
      sku: product.sku,
      name: product.name,
      category: product.category || '',
      uom: primaryUnit?.unitName || product.uom || 'Cái',
      barcode: product.barcode || '',
      supplierId: product.supplierId || '',
      unitCost: product.unitCost,
      wholesalePrice: product.wholesalePrice,
      retailPrice: product.retailPrice,
      reorderPoint: product.reorderPoint,
    });
    setProductUnits(
      product.units && product.units.length > 0
        ? product.units
        : [{ unitName: product.uom || 'Cái', conversionRate: 1, isBaseUnit: true }]
    );
    setIsEditOpen(true);
  };

  // Open Sub-Units Modal
  const handleOpenSubUnits = (product) => {
    setSelectedProduct(product);
    const primaryUnit = getPrimaryDisplayUnit(product, displayUnitOverrides[String(product.id)]);
    setFormData((prev) => ({
      ...prev,
      uom: primaryUnit?.unitName || product.uom || 'Cái',
    }));
    setProductUnits(
      product.units && product.units.length > 0
        ? product.units
        : [{ unitName: product.uom || 'Cái', conversionRate: 1, isBaseUnit: true }]
    );
    setIsSubUnitOpen(true);
  };

  const handleSaveSubUnits = async () => {
    if (!selectedProduct) return;
    setSubmitting(true);
    try {
      const chosenUom = formData.uom?.trim() || selectedProduct.uom || 'Cái';
      await productService.update(selectedProduct.id, {
        sku: selectedProduct.sku,
        name: selectedProduct.name,
        category: selectedProduct.category,
        uom: chosenUom,
        barcode: selectedProduct.barcode,
        supplierId: selectedProduct.supplierId ? Number(selectedProduct.supplierId) : null,
        unitCost: Number(selectedProduct.unitCost || 0),
        wholesalePrice: Number(selectedProduct.wholesalePrice || 0),
        retailPrice: Number(selectedProduct.retailPrice || 0),
        reorderPoint: Number(selectedProduct.reorderPoint || 0),
        units: productUnits,
      });
      saveDisplayUnitForProduct(selectedProduct.id, chosenUom);
      setDisplayUnitOverrides(loadDisplayUnitsMap());
      notify.success('Cập nhật đơn vị tính & đơn vị hiển thị chính thành công!');
      setIsSubUnitOpen(false);
      loadData();
    } catch (err) {
      notify.error(err.message || 'Cập nhật đơn vị tính thất bại');
    } finally {
      setSubmitting(false);
    }
  };

  // Đổi nhanh Đơn vị hiển thị chính của từng sản phẩm ngay trên bảng Kho & Sản phẩm
  const handleChangeProductDisplayUnit = async (product, newUnitName) => {
    if (!product || !newUnitName) return;
    saveDisplayUnitForProduct(product.id, newUnitName);
    setDisplayUnitOverrides((prev) => ({
      ...prev,
      [String(product.id)]: newUnitName,
    }));
    setProducts((prev) =>
      prev.map((item) => (item.id === product.id ? { ...item, uom: newUnitName } : item))
    );
    try {
      await productService.update(product.id, {
        sku: product.sku,
        name: product.name,
        category: product.category,
        uom: newUnitName,
        barcode: product.barcode,
        supplierId: product.supplierId ? Number(product.supplierId) : null,
        unitCost: Number(product.unitCost || 0),
        wholesalePrice: Number(product.wholesalePrice || 0),
        retailPrice: Number(product.retailPrice || 0),
        reorderPoint: Number(product.reorderPoint || 0),
        units: product.units && product.units.length > 0 ? product.units : undefined,
      });
    } catch {
      // Lựa chọn vẫn được giữ trong localStorage nếu mất kết nối tạm thời
    }
  };

  // Open Adjust Modal
  const handleOpenAdjust = (product) => {
    setSelectedProduct(product);
    const targetWhId = !isOverview && currentWarehouseObj ? currentWarehouseObj.id : (warehouses[0]?.id || 'warehouse1');
    const currentWhStock = getProductStockForWarehouse(product, targetWhId);

    setAdjustData({
      warehouse: targetWhId,
      mode: 'delta',
      delta: '',
      quantity: currentWhStock,
      reason: STOCK_ADJUST_REASONS[0],
      note: '',
    });
    setIsAdjustOpen(true);
  };

  // Open History Drawer via productService
  const handleOpenHistory = async (product) => {
    setSelectedProduct(product);
    setIsHistoryOpen(true);
    const targetPeriod = historyTimeMode === 'all' ? undefined : (historyTimeMode === 'day' ? historyDate : (historyTimeMode === 'range' ? { fromDate: historyFromDate, toDate: historyToDate } : historyMonth));
    loadStockHistory(product.id, targetPeriod);
  };

  const loadStockHistory = async (productId, period) => {
    setHistoryLoading(true);
    try {
      const records = await productService.getStockHistory(productId, period);
      setHistoryRecords(records || []);
    } catch (err) {
      notify.error(err.message || 'Lỗi khi tải lịch sử sổ kho');
    } finally {
      setHistoryLoading(false);
    }
  };

  // Open Add Warehouse Modal
  const handleOpenAddWarehouse = () => {
    setAddWarehouseData({
      name: '',
      shortName: '',
      color: 'primary',
      address: '',
      note: '',
    });
    setIsAddWarehouseOpen(true);
  };

  // Submit Add Warehouse
  const handleAddWarehouseSubmit = async (e) => {
    e.preventDefault();
    if (!addWarehouseData.name.trim()) {
      notify.error('Tên kho không được để trống');
      return;
    }
    setSubmitting(true);
    try {
      const updated = await warehouseService.addWarehouse(addWarehouseData);
      setWarehouses(updated);
      const newWh = updated[updated.length - 1];
      notify.success(`Thêm mới kho hàng "${newWh.name}" thành công!`);
      setIsAddWarehouseOpen(false);
      handleTabSelect(newWh.id);
    } catch (err) {
      notify.error(err.message || 'Thêm kho hàng thất bại');
    } finally {
      setSubmitting(false);
    }
  };

  // Open Rename Warehouse Modal
  const handleOpenRenameWarehouse = (wh) => {
    setRenameWarehouseData({
      id: wh.id,
      name: wh.name,
      shortName: wh.shortName || wh.name,
      color: wh.color || 'primary',
      address: wh.address || '',
      note: wh.note || '',
    });
    setIsRenameWarehouseOpen(true);
  };

  // Submit Rename Warehouse
  const handleRenameWarehouseSubmit = async (e) => {
    e.preventDefault();
    if (!renameWarehouseData.name.trim()) {
      notify.error('Tên kho không được để trống');
      return;
    }
    setSubmitting(true);
    try {
      const updated = await warehouseService.renameWarehouse(
        renameWarehouseData.id,
        renameWarehouseData.name,
        renameWarehouseData.shortName,
        renameWarehouseData.color,
        renameWarehouseData.address,
        renameWarehouseData.note
      );
      setWarehouses(updated);
      notify.success('Cập nhật thông tin kho thành công!');
      setIsRenameWarehouseOpen(false);
    } catch (err) {
      notify.error(err.message || 'Cập nhật kho thất bại');
    } finally {
      setSubmitting(false);
    }
  };

  // Open Delete Warehouse Modal
  const handleOpenDeleteWarehouse = (wh) => {
    if (wh.id === 'warehouse1') {
      notify.error('Không thể xóa kho chính mặc định của hệ thống');
      return;
    }
    setWarehouseToDelete(wh);
    setIsDeleteWhConfirmOpen(true);
  };

  // Confirm Delete Warehouse
  const handleConfirmDeleteWarehouse = async () => {
    if (!warehouseToDelete) return;
    setSubmitting(true);
    try {
      const updated = await warehouseService.deleteWarehouse(warehouseToDelete.id);
      setWarehouses(updated);
      notify.success(`Đã xóa kho hàng "${warehouseToDelete.name}" thành công!`);
      setIsDeleteWhConfirmOpen(false);
      setWarehouseToDelete(null);
      handleTabSelect('overview');
    } catch (err) {
      notify.error(err.message || 'Xóa kho thất bại');
    } finally {
      setSubmitting(false);
    }
  };

  // Submit Create Product
  const handleCreateSubmit = async (e) => {
    e.preventDefault();
    setSubmitting(true);
    try {
      const stocks = {};
      warehouses.forEach((wh) => {
        stocks[wh.id] = Number(formData.warehouseStocks?.[wh.id] || 0);
      });

      if (!isOverview && currentWarehouseObj) {
        warehouses.forEach((wh) => {
          stocks[wh.id] = wh.id === currentWarehouseObj.id ? Number(formData.warehouseStocks?.[wh.id] || 0) : 0;
        });
      }

      const created = await productService.create({
        ...formData,
        supplierId: formData.supplierId ? Number(formData.supplierId) : null,
        unitCost: Number(formData.unitCost || 0),
        wholesalePrice: Number(formData.wholesalePrice || 0),
        retailPrice: Number(formData.retailPrice || 0),
        stockWarehouse1: stocks.warehouse1 || 0,
        stockWarehouse2: stocks.warehouse2 || 0,
        stockWarehouse3: stocks.warehouse3 || 0,
        warehouseStocks: stocks,
        reorderPoint: Number(formData.reorderPoint || 0),
        units: productUnits,
      });

      if (created?.id && formData.uom?.trim()) {
        saveDisplayUnitForProduct(created.id, formData.uom.trim());
        setDisplayUnitOverrides(loadDisplayUnitsMap());
      }

      notify.success(
        !isOverview && currentWarehouseObj
          ? `Thêm sản phẩm mới vào ${currentWarehouseObj.name} thành công!`
          : 'Thêm sản phẩm mới thành công!'
      );
      setIsCreateOpen(false);
      loadData();
    } catch (err) {
      notify.error(err.message || 'Thêm sản phẩm thất bại');
    } finally {
      setSubmitting(false);
    }
  };

  // Submit Edit Product
  const handleEditSubmit = async (e) => {
    e.preventDefault();
    if (!formData.sku || !formData.sku.trim()) {
      notify.warning('Vui lòng nhập mã SKU sản phẩm');
      return;
    }
    if (!formData.name || !formData.name.trim()) {
      notify.warning('Vui lòng nhập tên sản phẩm');
      return;
    }
    setSubmitting(true);
    try {
      const chosenUom = formData.uom?.trim() || 'Cái';
      const updated = await productService.update(selectedProduct.id, {
        sku: formData.sku.trim(),
        name: formData.name.trim(),
        category: formData.category,
        uom: chosenUom,
        barcode: formData.barcode,
        supplierId: formData.supplierId ? Number(formData.supplierId) : null,
        unitCost: Number(formData.unitCost || 0),
        wholesalePrice: Number(formData.wholesalePrice || 0),
        retailPrice: Number(formData.retailPrice || 0),
        reorderPoint: Number(formData.reorderPoint || 0),
        units: productUnits,
      });
      saveDisplayUnitForProduct(selectedProduct.id, chosenUom);
      setDisplayUnitOverrides(loadDisplayUnitsMap());
      if (ledgerProduct?.id === selectedProduct.id) {
        setLedgerProduct((prev) =>
          prev
            ? {
                ...prev,
                sku: updated?.sku || formData.sku.trim(),
                name: updated?.name || formData.name.trim(),
              }
            : prev
        );
      }
      notify.success('Cập nhật sản phẩm thành công!');
      setIsEditOpen(false);
      loadData();
    } catch (err) {
      notify.error(err.message || 'Cập nhật thất bại');
    } finally {
      setSubmitting(false);
    }
  };

  // Submit Stock Adjust
  const handleAdjustSubmit = async (e) => {
    e.preventDefault();
    setSubmitting(true);
    try {
      const targetWh = !isOverview && currentWarehouseObj ? currentWarehouseObj.id : adjustData.warehouse;

      const payload = {
        warehouse: targetWh,
        reason: adjustData.reason,
        note: adjustData.note,
        changeDate: new Date().toISOString(),
      };

      if (adjustData.mode === 'delta') {
        payload.delta = Number(adjustData.delta || 0);
      } else {
        payload.quantity = Number(adjustData.quantity || 0);
      }

      await productService.adjustStock(selectedProduct.id, payload);
      notify.success('Điều chỉnh tồn kho thành công!');
      setIsAdjustOpen(false);
      loadData();
    } catch (err) {
      notify.error(err.message || 'Điều chỉnh tồn kho thất bại');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div>
      {/* Page Header */}
      <div className="page-header">
        <div className="page-title-group">
          <h1 className="page-title">
            <span>{isOverview ? 'Quản Lý Sản Phẩm & Kho Đa Điểm' : `Chi Tiết Kho: ${currentWarehouseObj?.name || 'Kho'}`}</span>
          </h1>
          <p className="page-subtitle">
            {isOverview
              ? 'Xem tổng quan tồn kho, quản lý danh mục hàng hóa và đổi tên các kho'
              : `Quản lý danh sách hàng hóa và điều chỉnh số lượng tồn kho riêng tại ${currentWarehouseObj?.name || 'Kho'}`}
          </p>
        </div>
        <div className="page-actions">
          <button className="btn btn-outline" onClick={handleOpenAddWarehouse} title="Thêm kho hàng mới vào hệ thống">
            <Plus size={16} />
            <span>Thêm kho</span>
          </button>
          <button className="btn btn-outline" onClick={loadData} disabled={loading}>
            <RefreshCw size={16} className={loading ? 'animate-spin' : ''} />
            <span>Tải lại</span>
          </button>
          <button className="btn btn-primary" onClick={handleOpenCreate}>
            <Plus size={16} />
            <span>{isOverview ? 'Thêm sản phẩm mới' : `Thêm sản phẩm vào ${currentWarehouseObj?.shortName || 'Kho'}`}</span>
          </button>
        </div>
      </div>

      {/* Warehouse Navigation Tabs */}
      <div
        style={{
          display: 'flex',
          alignItems: 'center',
          gap: '0.5rem',
          overflowX: 'auto',
          paddingBottom: '0.75rem',
          marginBottom: '1.25rem',
          borderBottom: '1px solid var(--border-color)',
        }}
      >
        <button
          className={`btn ${isOverview ? 'btn-primary' : 'btn-outline'}`}
          style={{ padding: '0.55rem 1rem', borderRadius: 'var(--radius-full)', fontSize: '0.875rem' }}
          onClick={() => handleTabSelect('overview')}
        >
          <span>Tổng quan (Tất cả kho)</span>
        </button>

        {warehouses.map((wh) => {
          const isActive = selectedWarehouse === wh.id;
          return (
            <button
              key={wh.id}
              className={`btn ${isActive ? 'btn-primary' : 'btn-outline'}`}
              style={{
                padding: '0.55rem 1rem',
                borderRadius: 'var(--radius-full)',
                fontSize: '0.875rem',
                display: 'flex',
                alignItems: 'center',
                gap: '0.4rem',
              }}
              onClick={() => handleTabSelect(wh.id)}
            >
              <span>{wh.shortName || wh.name}</span>
            </button>
          );
        })}

        <button
          className="btn btn-outline"
          style={{
            padding: '0.55rem 1rem',
            borderRadius: 'var(--radius-full)',
            fontSize: '0.875rem',
            display: 'flex',
            alignItems: 'center',
            gap: '0.4rem',
            borderStyle: 'dashed',
            color: 'var(--primary)',
            borderColor: 'var(--primary)',
          }}
          onClick={handleOpenAddWarehouse}
          title="Thêm kho hàng mới"
        >
          <Plus size={14} />
          <span>Thêm kho</span>
        </button>
      </div>

      {/* View Mode Toggle: Tồn Kho vs Doanh Số Kho */}
      <div
        style={{
          display: 'flex',
          alignItems: 'center',
          gap: '0.5rem',
          marginBottom: '1.25rem',
        }}
      >
        <button
          className={`btn ${warehouseViewMode === 'inventory' ? 'btn-primary' : 'btn-outline'}`}
          style={{ padding: '0.45rem 1rem', fontSize: '0.875rem' }}
          onClick={() => setWarehouseViewMode('inventory')}
        >
          <Boxes size={15} />
          <span>Tồn kho hàng hóa</span>
        </button>
        <button
          className={`btn ${warehouseViewMode === 'sales' ? 'btn-primary' : 'btn-outline'}`}
          style={{ padding: '0.45rem 1rem', fontSize: '0.875rem' }}
          onClick={() => setWarehouseViewMode('sales')}
        >
          <BarChart2 size={15} />
          <span>Doanh số từng kho (Nhập / Xuất)</span>
        </button>
      </div>

      {warehouseViewMode === 'sales' ? (
        <WarehouseSalesTab
          selectedWarehouse={selectedWarehouse}
          warehouses={warehouses}
        />
      ) : (
        <>
      {/* SPECIFIC WAREHOUSE MODE: Banner Alert */}
      {!isOverview && currentWarehouseObj && (
        <div
          style={{
            padding: '1rem 1.25rem',
            borderRadius: 'var(--radius-md)',
            background: 'var(--primary-light)',
            border: '1px solid rgba(37, 99, 235, 0.25)',
            marginBottom: '1.25rem',
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'space-between',
            flexWrap: 'wrap',
            gap: '0.75rem',
          }}
        >
          <div>
            <div style={{ fontWeight: 800, fontSize: '1rem', color: 'var(--primary)' }}>
              Đang quản lý: {currentWarehouseObj.name}
            </div>
            <div style={{ fontSize: '0.8125rem', color: 'var(--text-secondary)' }}>
              Mọi thao tác thêm sản phẩm và điều chỉnh số lượng ở màn hình này chỉ tác động lên <strong>{currentWarehouseObj.shortName || currentWarehouseObj.name}</strong>.
            </div>
          </div>

          <div style={{ display: 'flex', gap: '0.5rem', alignItems: 'center' }}>
            <button
              className="btn btn-outline btn-sm"
              onClick={() => handleOpenRenameWarehouse(currentWarehouseObj)}
            >
              <Edit3 size={14} />
              <span>Chỉnh sửa kho này</span>
            </button>
            {currentWarehouseObj.id !== 'warehouse1' && (
              <button
                className="btn btn-outline btn-sm"
                style={{ color: 'var(--danger)', borderColor: 'rgba(239, 68, 68, 0.4)' }}
                onClick={() => handleOpenDeleteWarehouse(currentWarehouseObj)}
                title="Xóa kho hàng này"
              >
                <Trash2 size={14} />
                <span>Xóa kho</span>
              </button>
            )}
            <button
              className="btn btn-outline btn-sm"
              onClick={() => handleTabSelect('overview')}
            >
              <span>Xem tất cả kho</span>
            </button>
          </div>
        </div>
      )}

      {/* Dynamic Summary Stat Cards (Updates continuously on search / filter) */}
      <div className="stats-grid" style={{ marginBottom: '1.25rem' }}>
        <StatCard
          title="TỔNG GIÁ TRỊ VỐN"
          value={formatVND(summary.totalCostVal)}
          subtitle={
            isOverview
              ? `∑ (Tồn kho × Giá vốn) ${searchQuery || selectedSupplierId ? 'theo kết quả lọc' : 'toàn bộ kho'}`
              : `Giá trị vốn tại ${currentWarehouseObj?.shortName || currentWarehouseObj?.name || 'kho'}`
          }
          icon={Layers}
          color="primary"
        />
        <StatCard
          title="TỔNG GIÁ TRỊ BÁN SỈ"
          value={formatVND(summary.totalWholesaleVal)}
          subtitle="Doanh thu dự kiến theo giá sỉ"
          icon={Building}
          color="warning"
        />
        <StatCard
          title="TỔNG GIÁ TRỊ BÁN LẺ"
          value={formatVND(summary.totalRetailVal)}
          subtitle="Doanh thu dự kiến theo giá bán lẻ"
          icon={Coins}
          color="success"
        />
        <StatCard
          title="TỔNG LƯỢNG TỒN KHO"
          value={formatNumber(summary.totalStockQty)}
          subtitle={`${summary.totalItems} mặt hàng ${searchQuery || selectedSupplierId ? 'phù hợp tìm kiếm' : 'trong danh sách'}`}
          icon={Boxes}
          color="info"
        />
      </div>

      {/* Filter Bar */}
      <div className="filter-bar">
        <SearchBar
          value={searchQuery}
          onChange={setSearchQuery}
          placeholder="Tìm theo tên, mã SKU, barcode, danh mục, nhà cung cấp..."
          debounceMs={0}
          style={{ flex: 1, minWidth: '280px' }}
        />

        <div style={{ minWidth: '240px' }}>
          <SearchableSelect
            options={visibleSuppliers.map((s) => ({
              id: s.id,
              value: s.id,
              label: s.name,
              code: s.code,
              phone: s.phone || '',
              subLabel: s.phone ? `SĐT: ${s.phone}` : '',
            }))}
            value={selectedSupplierId}
            onChange={(val) => setSelectedSupplierId(val)}
            placeholder="-- Tất cả nhà cung cấp --"
            searchPlaceholder="Tìm theo tên, mã NCC, SĐT..."
            searchFields={['label', 'code', 'phone']}
          />
        </div>

        <SortDropdown
          value={sortBy}
          onChange={setSortBy}
          options={PRODUCT_SORT_OPTIONS}
          style={{ minWidth: '240px' }}
        />

        <WarehouseMetricCheckboxes
          warehouses={warehouses}
          activeWarehouse={isOverview ? null : currentWarehouseObj}
          visibleMetrics={visibleMetrics}
          onChange={setVisibleMetrics}
          showCashBook={true}
          primaryDirection="export"
          storageKey="dm_product_metrics_v3"
        />

        {(searchQuery || selectedSupplierId || sortBy !== 'default' || selectedCategory !== 'ALL') && (
          <button
            className="btn btn-outline btn-sm"
            onClick={() => {
              setSearchQuery('');
              setSelectedSupplierId('');
              setSortBy('default');
              setSelectedCategory('ALL');
            }}
            title="Xóa bộ lọc & sắp xếp để xem toàn bộ danh sách"
            style={{ display: 'flex', alignItems: 'center', gap: '0.35rem' }}
          >
            <X size={14} />
            <span>Xóa lọc</span>
          </button>
        )}
      </div>

      {/* Horizontal Supplier (NCC) Filter Strip */}
      <div
        style={{
          display: 'flex',
          alignItems: 'center',
          backgroundColor: '#f8fafc',
          border: '1px solid var(--border-color, #e2e8f0)',
          borderBottom: 'none',
          borderRadius: 'var(--radius, 8px) var(--radius, 8px) 0 0',
          marginBottom: 0,
          position: 'relative',
          userSelect: 'none',
        }}
      >
        <div
          style={{
            display: 'flex',
            alignItems: 'center',
            gap: '5px',
            padding: '0.55rem 0.75rem',
            color: '#0f172a',
            fontWeight: 700,
            fontSize: '0.78rem',
            borderRight: '1px solid var(--border-color, #e2e8f0)',
            backgroundColor: '#ffffff',
            flexShrink: 0,
          }}
          title="Lọc ngang theo Nhà cung cấp (NCC)"
        >
          <Truck size={15} color="#2563eb" />
          <span>NCC:</span>
        </div>

        <button
          type="button"
          onClick={() => scrollSupplierTabs('left')}
          style={{
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'center',
            width: '28px',
            height: '100%',
            border: 'none',
            background: 'none',
            cursor: 'pointer',
            color: 'var(--text-muted, #64748b)',
            padding: '0 4px',
            flexShrink: 0,
          }}
          title="Cuộn sang trái"
        >
          <ChevronLeft size={16} />
        </button>

        <div
          ref={supplierTabsRef}
          style={{
            display: 'flex',
            alignItems: 'center',
            overflowX: 'auto',
            whiteSpace: 'nowrap',
            scrollbarWidth: 'thin',
            WebkitOverflowScrolling: 'touch',
            flex: 1,
            gap: '2px',
          }}
          onWheel={(e) => {
            if (supplierTabsRef.current && e.deltaY !== 0) {
              supplierTabsRef.current.scrollLeft += e.deltaY;
            }
          }}
        >
          <button
            type="button"
            onClick={() => setSelectedSupplierId('')}
            style={{
              display: 'inline-flex',
              alignItems: 'center',
              gap: '6px',
              padding: '0.55rem 0.9rem',
              fontSize: '0.84rem',
              fontWeight: !selectedSupplierId ? 700 : 500,
              color: !selectedSupplierId ? '#0f172a' : '#475569',
              backgroundColor: !selectedSupplierId ? '#ffffff' : 'transparent',
              border: 'none',
              cursor: 'pointer',
              borderBottom: !selectedSupplierId ? '3px solid #2563eb' : '3px solid transparent',
              transition: 'all 0.15s ease',
              flexShrink: 0,
            }}
          >
            <span>Tất cả NCC</span>
            <span
              style={{
                fontSize: '0.72rem',
                padding: '1px 6px',
                borderRadius: '10px',
                backgroundColor: !selectedSupplierId ? '#dbeafe' : '#e2e8f0',
                color: !selectedSupplierId ? '#1e40af' : '#475569',
                fontWeight: 600,
              }}
            >
              {allSuppliersCount || totalCount}
            </span>
          </button>

          {visibleSuppliers.map((sup) => {
            const supKey = String(sup.id);
            const isSelected = String(selectedSupplierId) === supKey;
            const count = supplierCounts[supKey] || 0;
            return (
              <button
                key={sup.id}
                type="button"
                onClick={() => setSelectedSupplierId(isSelected ? '' : sup.id)}
                style={{
                  display: 'inline-flex',
                  alignItems: 'center',
                  gap: '6px',
                  padding: '0.55rem 0.9rem',
                  fontSize: '0.84rem',
                  fontWeight: isSelected ? 700 : 500,
                  color: isSelected ? '#0f172a' : '#475569',
                  backgroundColor: isSelected ? '#ffffff' : 'transparent',
                  border: 'none',
                  cursor: 'pointer',
                  borderBottom: isSelected ? '3px solid #2563eb' : '3px solid transparent',
                  transition: 'all 0.15s ease',
                  flexShrink: 0,
                }}
              >
                <span>{sup.name}</span>
                <span
                  style={{
                    fontSize: '0.72rem',
                    padding: '1px 6px',
                    borderRadius: '10px',
                    backgroundColor: isSelected ? '#dbeafe' : '#e2e8f0',
                    color: isSelected ? '#1e40af' : '#475569',
                    fontWeight: 600,
                  }}
                >
                  {count}
                </span>
              </button>
            );
          })}

          {showNoneSupplier && (
            <button
              type="button"
              onClick={() => setSelectedSupplierId(selectedSupplierId === 'NONE' ? '' : 'NONE')}
              style={{
                display: 'inline-flex',
                alignItems: 'center',
                gap: '6px',
                padding: '0.55rem 0.9rem',
                fontSize: '0.84rem',
                fontWeight: selectedSupplierId === 'NONE' ? 700 : 500,
                color: selectedSupplierId === 'NONE' ? '#0f172a' : '#64748b',
                backgroundColor: selectedSupplierId === 'NONE' ? '#ffffff' : 'transparent',
                border: 'none',
                cursor: 'pointer',
                borderBottom: selectedSupplierId === 'NONE' ? '3px solid #2563eb' : '3px solid transparent',
                transition: 'all 0.15s ease',
                flexShrink: 0,
                fontStyle: 'italic',
              }}
            >
              <span>Chưa gán NCC</span>
              <span
                style={{
                  fontSize: '0.72rem',
                  padding: '1px 6px',
                  borderRadius: '10px',
                  backgroundColor: selectedSupplierId === 'NONE' ? '#dbeafe' : '#e2e8f0',
                  color: selectedSupplierId === 'NONE' ? '#1e40af' : '#475569',
                  fontWeight: 600,
                }}
              >
                {supplierCounts.NONE}
              </span>
            </button>
          )}
        </div>

        <button
          type="button"
          onClick={() => scrollSupplierTabs('right')}
          style={{
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'center',
            width: '28px',
            height: '100%',
            border: 'none',
            background: 'none',
            cursor: 'pointer',
            color: 'var(--text-muted, #64748b)',
            padding: '0 4px',
            flexShrink: 0,
          }}
          title="Cuộn sang phải"
        >
          <ChevronRight size={16} />
        </button>
      </div>

      {/* Category Tabs Strip (Excel-like Sheet Tabs Bar, same style as Customers region tabs) */}
      {(() => {
        const renderTab = (key, label, count, extraStyle = {}) => {
          const isSelected = selectedCategory === key || (selectedCategory && selectedCategory.trim() === key.trim());
          return (
            <button
              key={key}
              type="button"
              onClick={() => setSelectedCategory(isSelected && key !== 'ALL' ? 'ALL' : key)}
              style={{
                display: 'inline-flex',
                alignItems: 'center',
                gap: '6px',
                padding: '0.65rem 1rem',
                fontSize: '0.875rem',
                fontWeight: isSelected ? 700 : 500,
                color: isSelected ? '#0f172a' : '#475569',
                backgroundColor: isSelected ? '#ffffff' : 'transparent',
                border: 'none',
                cursor: 'pointer',
                borderBottom: isSelected ? '3px solid #16a34a' : '3px solid transparent',
                transition: 'all 0.15s ease',
                flexShrink: 0,
                ...extraStyle,
              }}
            >
              <span>{label}</span>
              <span
                style={{
                  fontSize: '0.75rem',
                  padding: '1px 6px',
                  borderRadius: '10px',
                  backgroundColor: isSelected ? '#dcfce7' : '#e2e8f0',
                  color: isSelected ? '#166534' : '#475569',
                  fontWeight: 600,
                }}
              >
                {count}
              </span>
            </button>
          );
        };

        const scrollBtnStyle = {
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'center',
          width: '28px',
          height: '100%',
          border: 'none',
          background: 'none',
          cursor: 'pointer',
          color: 'var(--text-muted, #64748b)',
          padding: '0 4px',
          flexShrink: 0,
        };

        return (
          <div
            style={{
              display: 'flex',
              alignItems: 'center',
              backgroundColor: '#f8fafc',
              border: '1px solid var(--border-color, #e2e8f0)',
              borderRadius: '0',
              marginBottom: 0,
              position: 'relative',
              userSelect: 'none',
            }}
          >
            <div
              style={{
                display: 'flex',
                alignItems: 'center',
                gap: '5px',
                padding: '0.6rem 0.75rem',
                color: 'var(--text-muted, #64748b)',
                fontWeight: 700,
                fontSize: '0.78rem',
                borderRight: '1px solid var(--border-color, #e2e8f0)',
                backgroundColor: '#ffffff',
                flexShrink: 0,
              }}
              title="Danh mục sản phẩm"
            >
              <Menu size={15} />
              <span>Loại:</span>
            </div>

            <button type="button" onClick={() => scrollCategoryTabs('left')} style={scrollBtnStyle} title="Cuộn sang trái">
              <ChevronLeft size={16} />
            </button>

            <div
              ref={categoryTabsRef}
              style={{
                display: 'flex',
                alignItems: 'center',
                overflowX: 'auto',
                whiteSpace: 'nowrap',
                scrollbarWidth: 'thin',
                WebkitOverflowScrolling: 'touch',
                flex: 1,
                gap: '2px',
              }}
              onWheel={(e) => {
                if (categoryTabsRef.current && e.deltaY !== 0) {
                  categoryTabsRef.current.scrollLeft += e.deltaY;
                }
              }}
            >
              {renderTab('ALL', 'Tất cả', allCategoriesCount)}
              {visibleCategories.map((cat) => renderTab(cat, cat, categoryCounts[cat.trim()] ?? categoryCounts[cat] ?? 0, { textTransform: 'uppercase' }))}
              {showNoneCategory &&
                renderTab('NONE', 'Chưa phân danh mục', categoryCounts.NONE || 0, { fontStyle: 'italic' })}
            </div>

            <button type="button" onClick={() => scrollCategoryTabs('right')} style={scrollBtnStyle} title="Cuộn sang phải">
              <ChevronRight size={16} />
            </button>
          </div>
        );
      })()}

      {/* Products Table */}
      {sortedAndDisplayedProducts.length === 0 && !loading ? (
        <EmptyState
          icon={Package}
          title={isOverview ? 'Không tìm thấy sản phẩm' : `Không có sản phẩm tại ${currentWarehouseObj?.name || 'kho này'}`}
          description={
            isOverview
              ? 'Chưa có sản phẩm nào thỏa mãn điều kiện lọc hoặc danh mục đang trống.'
              : `Kho ${currentWarehouseObj?.shortName || currentWarehouseObj?.name || ''} hiện không có sản phẩm nào. Cả sản phẩm còn hàng lẫn hết hàng/nợ hàng đều được hiển thị.`
          }
          action={
            <button className="btn btn-primary btn-sm" onClick={handleOpenCreate}>
              <Plus size={15} />
              <span>{isOverview ? 'Thêm sản phẩm ngay' : `Thêm sản phẩm vào ${currentWarehouseObj?.shortName || 'kho'} ngay`}</span>
            </button>
          }
        />
      ) : (
        <TableScrollContainer targetRef={tableContainerRef}>
        <div ref={tableContainerRef} className="table-responsive">
          <table className="data-table">
            <thead>
              <tr>
                <th>Mã SKU</th>
                <th>Tên Sản Phẩm</th>
                <th>ĐVT</th>
                {isOverview ? (
                  <th style={{ textAlign: 'right' }}>Tổng Tồn</th>
                ) : (
                  <>
                    <th style={{ textAlign: 'right', color: 'var(--primary)', fontWeight: 800 }}>
                      Tồn {currentWarehouseObj?.shortName || currentWarehouseObj?.name}
                    </th>
                    <th style={{ textAlign: 'center' }}>Trạng Thái Kho Này</th>
                  </>
                )}

                {isOverview ? (
                  <>
                    {/* Cột Xuất theo từng kho & Tổng */}
                    {warehouses.map((wh) => (
                      visibleMetrics.exportWarehouses?.[wh.id] ? (
                        <th key={`th-prod-exp-${wh.id}`} style={{ textAlign: 'right', color: '#ea580c' }}>
                          Xuất {wh.shortName || wh.name}
                        </th>
                      ) : null
                    ))}
                    {visibleMetrics.exportTotal && (
                      <th style={{ textAlign: 'right', color: '#ea580c', fontWeight: 800 }}>
                        Tổng Xuất
                      </th>
                    )}

                    {/* Cột Nhập theo từng kho & Tổng */}
                    {warehouses.map((wh) => (
                      visibleMetrics.importWarehouses?.[wh.id] ? (
                        <th key={`th-prod-imp-${wh.id}`} style={{ textAlign: 'right', color: '#1d4ed8' }}>
                          Nhập {wh.shortName || wh.name}
                        </th>
                      ) : null
                    ))}
                    {visibleMetrics.importTotal && (
                      <th style={{ textAlign: 'right', color: '#1d4ed8', fontWeight: 800 }}>
                        Tổng Nhập
                      </th>
                    )}

                    {visibleMetrics.receipt && (
                      <th style={{ textAlign: 'right', color: '#16a34a', fontWeight: 800 }}>
                        Đã Thu
                      </th>
                    )}
                    {visibleMetrics.payment && (
                      <th style={{ textAlign: 'right', color: '#dc2626', fontWeight: 800 }}>
                        Đã Chi
                      </th>
                    )}
                  </>
                ) : (
                  currentWarehouseObj && (
                    <>
                      {(visibleMetrics.exportWarehouses?.[currentWarehouseObj.id] || visibleMetrics.exportTotal) && (
                        <th style={{ textAlign: 'right', color: '#ea580c', fontWeight: 800 }}>
                          Xuất {currentWarehouseObj.shortName || currentWarehouseObj.name}
                        </th>
                      )}
                      {(visibleMetrics.importWarehouses?.[currentWarehouseObj.id] || visibleMetrics.importTotal) && (
                        <th style={{ textAlign: 'right', color: '#1d4ed8', fontWeight: 800 }}>
                          Nhập {currentWarehouseObj.shortName || currentWarehouseObj.name}
                        </th>
                      )}
                      {visibleMetrics.receipt && (
                        <th style={{ textAlign: 'right', color: '#16a34a', fontWeight: 800 }}>
                          Đã Thu ({currentWarehouseObj.shortName || currentWarehouseObj.name})
                        </th>
                      )}
                      {visibleMetrics.payment && (
                        <th style={{ textAlign: 'right', color: '#dc2626', fontWeight: 800 }}>
                          Đã Chi ({currentWarehouseObj.shortName || currentWarehouseObj.name})
                        </th>
                      )}
                    </>
                  )
                )}

                <th style={{ textAlign: 'right' }}>Giá Vốn</th>
                <th style={{ textAlign: 'right' }}>Giá Sỉ</th>
                <th style={{ textAlign: 'right' }}>Giá Lẻ</th>
                <th style={{ textAlign: 'center' }}>Thao Tác</th>
              </tr>
            </thead>
            <tbody>
              {sortedAndDisplayedProducts.map((p) => {
                const whStock = !isOverview && currentWarehouseObj ? getProductStockForWarehouse(p, currentWarehouseObj.id) : 0;
                const activeWhMetric = !isOverview && currentWarehouseObj
                  ? (p.warehouseMetrics?.[currentWarehouseObj.id] || p.warehouseMetrics?.[currentWarehouseObj.id.toLowerCase()])
                  : null;

                const allUnits = getProductUnits(p);
                const baseUnit = getBaseUnit(p);
                const displayUnit = getPrimaryDisplayUnit(p, displayUnitOverrides[String(p.id)]);
                const displayUnitName = displayUnit?.unitName || p.uom || 'Cái';
                const displayPrices = getDisplayPrices(p, displayUnit);
                const displayTotalStock = convertQtyToDisplayUnit(p.totalStock, displayUnit);
                const displayWhStock = convertQtyToDisplayUnit(whStock, displayUnit);

                return (
                  <tr
                    key={p.id}
                    onClick={() => setLedgerProduct(ledgerProduct?.id === p.id ? null : p)}
                    style={{
                      cursor: 'pointer',
                      backgroundColor: ledgerProduct?.id === p.id ? 'rgba(37, 99, 235, 0.08)' : undefined,
                      transition: 'background-color 0.15s ease',
                    }}
                    title="Bấm vào để xem sổ chi tiết Nhập / Xuất / Thu / Chi"
                  >
                    <td className="mono" style={{ fontWeight: 700, color: 'var(--primary)' }}>
                      {p.sku}
                    </td>
                    <td>
                      <div style={{ fontWeight: 600 }}>{p.name}</div>
                      {p.category && (
                        <span className="badge badge-neutral" style={{ fontSize: '0.6875rem', marginTop: '2px' }}>
                          {p.category}
                        </span>
                      )}
                    </td>
                    <td onClick={(e) => e.stopPropagation()}>
                      <div style={{ display: 'flex', flexDirection: 'column', gap: '3px', minWidth: '105px' }}>
                        <div style={{ display: 'flex', alignItems: 'center', gap: '4px' }}>
                          {allUnits.length > 1 ? (
                            <select
                              className="form-select"
                              style={{
                                padding: '2px 22px 2px 6px',
                                fontSize: '0.78rem',
                                fontWeight: 700,
                                height: '26px',
                                minWidth: '82px',
                                color: 'var(--primary)',
                                borderColor: 'rgba(37, 99, 235, 0.35)',
                                backgroundColor: '#eff6ff',
                              }}
                              value={displayUnitName}
                              onChange={(e) => handleChangeProductDisplayUnit(p, e.target.value)}
                              title="Chọn đơn vị hiển thị chính cho sản phẩm này"
                            >
                              {allUnits.map((u) => (
                                <option key={u.unitName} value={u.unitName}>
                                  {u.unitName} {Number(u.conversionRate) > 1 ? `(x${u.conversionRate} ${baseUnit.unitName})` : ''}
                                </option>
                              ))}
                            </select>
                          ) : (
                            <span style={{ fontWeight: 600 }}>{displayUnitName}</span>
                          )}
                          <button
                            type="button"
                            className="btn btn-ghost btn-icon"
                            style={{ width: '24px', height: '24px', color: 'var(--primary)', flexShrink: 0 }}
                            title="Cấu hình đơn vị quy đổi (Thêm Hộp / Viên / Thùng...)"
                            onClick={() => handleOpenSubUnits(p)}
                          >
                            <Layers size={13} />
                          </button>
                        </div>
                        {allUnits.length > 1 && (
                          <div style={{ display: 'flex', flexWrap: 'wrap', gap: '2px' }}>
                            {allUnits
                              .filter((u) => Number(u.conversionRate) > 1)
                              .map((u) => (
                                <span
                                  key={u.id || u.unitName}
                                  className="badge badge-neutral mono"
                                  style={{ fontSize: '0.65rem', padding: '1px 5px' }}
                                >
                                  1 {u.unitName} = {u.conversionRate} {baseUnit.unitName}
                                </span>
                              ))}
                          </div>
                        )}
                      </div>
                    </td>

                    {isOverview ? (
                      <td style={{ textAlign: 'right' }}>
                        <span className={`badge badge-${Number(p.totalStock) <= 0 ? 'danger' : 'success'} mono`} style={{ fontWeight: 700 }}>
                          {formatNumber(displayTotalStock)} {displayUnitName}
                        </span>
                        {allUnits.length > 1 && (
                          <div style={{ fontSize: '0.6875rem', color: 'var(--text-muted)', marginTop: '2px' }}>
                            {formatStockDisplay(p.totalStock, allUnits, baseUnit.unitName)}
                          </div>
                        )}
                      </td>
                    ) : (
                      <>
                        <td style={{ textAlign: 'right' }} className="mono">
                          <span
                            className={`badge badge-${whStock <= 0 ? 'danger' : 'success'} mono`}
                            style={{ fontWeight: 800, fontSize: '0.875rem' }}
                          >
                            {formatNumber(displayWhStock)} {displayUnitName}
                          </span>
                          {allUnits.length > 1 && (
                            <div style={{ fontSize: '0.6875rem', color: 'var(--text-muted)', marginTop: '2px' }}>
                              {formatStockDisplay(whStock, allUnits, baseUnit.unitName)}
                            </div>
                          )}
                        </td>
                        <td style={{ textAlign: 'center' }}>
                          {whStock < 0 ? (
                            <span className="badge badge-error" title="Số lượng âm - nợ hàng">Nợ hàng</span>
                          ) : whStock === 0 ? (
                            <span className="badge badge-warning">Hết hàng</span>
                          ) : (
                            <span className="badge badge-success">Đủ hàng</span>
                          )}
                        </td>
                      </>
                    )}

                    {isOverview ? (
                      <>
                        {/* Cột Xuất theo từng kho */}
                        {warehouses.map((wh) => {
                          if (!visibleMetrics.exportWarehouses?.[wh.id]) return null;
                          const metric = p.warehouseMetrics?.[wh.id] || p.warehouseMetrics?.[wh.id.toLowerCase()];
                          const exportQty = convertQtyToDisplayUnit(metric?.exportQty || 0, displayUnit);
                          const exportAmount = metric?.exportAmount || 0;
                          return (
                            <td key={`td-prod-exp-${wh.id}`} style={{ textAlign: 'right' }} className="mono">
                              <div style={{ fontWeight: 700, color: exportQty > 0 ? '#ea580c' : 'var(--text-muted)' }}>
                                SL: {formatNumber(exportQty)} {displayUnitName}
                              </div>
                              <div style={{ fontSize: '0.75rem', color: exportAmount > 0 ? '#c2410c' : 'var(--text-muted)' }}>
                                {formatVND(exportAmount)}
                              </div>
                            </td>
                          );
                        })}

                        {/* Tổng Xuất */}
                        {visibleMetrics.exportTotal && (
                          <td style={{ textAlign: 'right' }} className="mono">
                            <div style={{ fontWeight: 800, color: (p.totalExportQty || 0) > 0 ? '#ea580c' : 'var(--text-muted)' }}>
                              SL: {formatNumber(convertQtyToDisplayUnit(p.totalExportQty || 0, displayUnit))} {displayUnitName}
                            </div>
                            <div style={{ fontSize: '0.75rem', color: (p.totalExportAmount || 0) > 0 ? '#c2410c' : 'var(--text-muted)' }}>
                              {formatVND(p.totalExportAmount || 0)}
                            </div>
                          </td>
                        )}

                        {/* Cột Nhập theo từng kho */}
                        {warehouses.map((wh) => {
                          if (!visibleMetrics.importWarehouses?.[wh.id]) return null;
                          const metric = p.warehouseMetrics?.[wh.id] || p.warehouseMetrics?.[wh.id.toLowerCase()];
                          const importQty = convertQtyToDisplayUnit(metric?.importQty || 0, displayUnit);
                          const importAmount = metric?.importAmount || 0;
                          return (
                            <td key={`td-prod-imp-${wh.id}`} style={{ textAlign: 'right' }} className="mono">
                              <div style={{ fontWeight: 700, color: importQty > 0 ? '#1d4ed8' : 'var(--text-muted)' }}>
                                SL: {formatNumber(importQty)} {displayUnitName}
                              </div>
                              <div style={{ fontSize: '0.75rem', color: importAmount > 0 ? '#1e40af' : 'var(--text-muted)' }}>
                                {formatVND(importAmount)}
                              </div>
                            </td>
                          );
                        })}

                        {/* Tổng Nhập */}
                        {visibleMetrics.importTotal && (
                          <td style={{ textAlign: 'right' }} className="mono">
                            <div style={{ fontWeight: 800, color: (p.totalImportQty || 0) > 0 ? '#1d4ed8' : 'var(--text-muted)' }}>
                              SL: {formatNumber(convertQtyToDisplayUnit(p.totalImportQty || 0, displayUnit))} {displayUnitName}
                            </div>
                            <div style={{ fontSize: '0.75rem', color: (p.totalImportAmount || 0) > 0 ? '#1e40af' : 'var(--text-muted)' }}>
                              {formatVND(p.totalImportAmount || 0)}
                            </div>
                          </td>
                        )}

                        {/* Đã Thu (Tổng) */}
                        {visibleMetrics.receipt && (
                          <td style={{ textAlign: 'right' }} className="mono">
                            <span style={{ fontWeight: 700, color: (p.totalReceiptAmount || 0) > 0 ? '#16a34a' : 'var(--text-muted)' }}>
                              {formatVND(p.totalReceiptAmount || 0)}
                            </span>
                          </td>
                        )}

                        {/* Đã Chi (Tổng) */}
                        {visibleMetrics.payment && (
                          <td style={{ textAlign: 'right' }} className="mono">
                            <span style={{ fontWeight: 700, color: (p.totalPaymentAmount || 0) > 0 ? '#dc2626' : 'var(--text-muted)' }}>
                              {formatVND(p.totalPaymentAmount || 0)}
                            </span>
                          </td>
                        )}
                      </>
                    ) : (
                      currentWarehouseObj && (
                        <>
                          {(visibleMetrics.exportWarehouses?.[currentWarehouseObj.id] || visibleMetrics.exportTotal) && (
                            <td style={{ textAlign: 'right' }} className="mono">
                              <div style={{ fontWeight: 800, color: (activeWhMetric?.exportQty || 0) > 0 ? '#ea580c' : 'var(--text-muted)' }}>
                                SL: {formatNumber(convertQtyToDisplayUnit(activeWhMetric?.exportQty || 0, displayUnit))} {displayUnitName}
                              </div>
                              <div style={{ fontSize: '0.75rem', color: (activeWhMetric?.exportAmount || 0) > 0 ? '#c2410c' : 'var(--text-muted)' }}>
                                {formatVND(activeWhMetric?.exportAmount || 0)}
                              </div>
                            </td>
                          )}
                          {(visibleMetrics.importWarehouses?.[currentWarehouseObj.id] || visibleMetrics.importTotal) && (
                            <td style={{ textAlign: 'right' }} className="mono">
                              <div style={{ fontWeight: 800, color: (activeWhMetric?.importQty || 0) > 0 ? '#1d4ed8' : 'var(--text-muted)' }}>
                                SL: {formatNumber(convertQtyToDisplayUnit(activeWhMetric?.importQty || 0, displayUnit))} {displayUnitName}
                              </div>
                              <div style={{ fontSize: '0.75rem', color: (activeWhMetric?.importAmount || 0) > 0 ? '#1e40af' : 'var(--text-muted)' }}>
                                {formatVND(activeWhMetric?.importAmount || 0)}
                              </div>
                            </td>
                          )}
                          {visibleMetrics.receipt && (
                            <td style={{ textAlign: 'right' }} className="mono">
                              <span style={{ fontWeight: 700, color: (activeWhMetric?.receiptAmount || 0) > 0 ? '#16a34a' : 'var(--text-muted)' }}>
                                {formatVND(activeWhMetric?.receiptAmount || 0)}
                              </span>
                            </td>
                          )}
                          {visibleMetrics.payment && (
                            <td style={{ textAlign: 'right' }} className="mono">
                              <span style={{ fontWeight: 700, color: (activeWhMetric?.paymentAmount || 0) > 0 ? '#dc2626' : 'var(--text-muted)' }}>
                                {formatVND(activeWhMetric?.paymentAmount || 0)}
                              </span>
                            </td>
                          )}
                        </>
                      )
                    )}

                    <td style={{ textAlign: 'right' }} className="mono">
                      <div>{formatVND(displayPrices.unitCost)}</div>
                      {allUnits.length > 1 && (
                        <div style={{ fontSize: '0.68rem', color: 'var(--text-muted)' }}>/{displayUnitName}</div>
                      )}
                    </td>
                    <td style={{ textAlign: 'right' }} className="mono">
                      <div>{formatVND(displayPrices.wholesalePrice)}</div>
                      {allUnits.length > 1 && (
                        <div style={{ fontSize: '0.68rem', color: 'var(--text-muted)' }}>/{displayUnitName}</div>
                      )}
                    </td>
                    <td style={{ textAlign: 'right', fontWeight: 600 }} className="mono">
                      <div>{formatVND(displayPrices.retailPrice)}</div>
                      {allUnits.length > 1 && (
                        <div style={{ fontSize: '0.68rem', color: 'var(--text-muted)', fontWeight: 500 }}>/{displayUnitName}</div>
                      )}
                    </td>
                    <td style={{ textAlign: 'center' }}>
                      <div style={{ display: 'inline-flex', gap: '0.35rem' }} onClick={(e) => e.stopPropagation()}>
                        <button
                          className="btn btn-outline btn-icon"
                          style={{ width: '32px', height: '32px', color: '#2563eb', borderColor: '#bfdbfe', backgroundColor: '#eff6ff' }}
                          title="Xem sổ chi tiết Nhập / Xuất / Thu / Chi (4 cột)"
                          onClick={() => setLedgerProduct(p)}
                        >
                          <ReceiptText size={15} />
                        </button>
                        <button
                          className="btn btn-outline btn-icon"
                          style={{ width: '32px', height: '32px' }}
                          title="Sửa thông tin sản phẩm"
                          onClick={() => handleOpenEdit(p)}
                        >
                          <Edit2 size={15} />
                        </button>
                        <button
                          className="btn btn-outline btn-icon"
                          style={{ width: '32px', height: '32px', color: 'var(--warning-text)' }}
                          title={!isOverview && currentWarehouseObj ? `Điều chỉnh tồn ${currentWarehouseObj.name}` : 'Điều chỉnh tồn kho'}
                          onClick={() => handleOpenAdjust(p)}
                        >
                          <Sliders size={15} />
                        </button>
                        <button
                          className="btn btn-outline btn-icon"
                          style={{ width: '32px', height: '32px', color: 'var(--info-text)' }}
                          title="Xem sổ kho / Lịch sử biến động"
                          onClick={() => handleOpenHistory(p)}
                        >
                          <History size={15} />
                        </button>
                      </div>
                    </td>
                  </tr>
                );
              })}
            </tbody>
            {displayedProducts.length > 0 && (
              <tfoot>
                <tr style={{ background: 'var(--bg-tertiary)', fontWeight: 700, borderTop: '2px solid var(--border-color)' }}>
                  <td colSpan={3} style={{ textAlign: 'left', fontWeight: 800 }}>
                    TỔNG CỘNG ({displayedProducts.length} mặt hàng):
                  </td>
                  <td style={{ textAlign: 'right' }} className="mono">
                    <span className="badge badge-primary mono" style={{ fontWeight: 800 }}>
                      {formatNumber(summary.totalStockQty)}
                    </span>
                  </td>
                  {!isOverview && <td style={{ textAlign: 'center' }}>-</td>}

                  {isOverview ? (
                    <>
                      {/* Cột Xuất theo từng kho (TFOOT) */}
                      {warehouses.map((wh) => {
                        if (!visibleMetrics.exportWarehouses?.[wh.id]) return null;
                        const totQty = displayedProducts.reduce((sum, p) => {
                          const m = p.warehouseMetrics?.[wh.id] || p.warehouseMetrics?.[wh.id.toLowerCase()];
                          return sum + (Number(m?.exportQty) || 0);
                        }, 0);
                        const totAmt = displayedProducts.reduce((sum, p) => {
                          const m = p.warehouseMetrics?.[wh.id] || p.warehouseMetrics?.[wh.id.toLowerCase()];
                          return sum + (Number(m?.exportAmount) || 0);
                        }, 0);
                        return (
                          <td key={`tf-prod-exp-${wh.id}`} style={{ textAlign: 'right' }} className="mono">
                            <div style={{ fontWeight: 800, color: '#ea580c' }}>SL: {formatNumber(totQty)}</div>
                            <div style={{ fontSize: '0.75rem', color: 'var(--text-muted)' }}>{formatVND(totAmt)}</div>
                          </td>
                        );
                      })}

                      {/* Tổng Xuất (TFOOT) */}
                      {visibleMetrics.exportTotal && (
                        <td style={{ textAlign: 'right' }} className="mono">
                          <div style={{ fontWeight: 800, color: '#ea580c' }}>
                            SL: {formatNumber(displayedProducts.reduce((sum, p) => sum + (Number(p.totalExportQty) || 0), 0))}
                          </div>
                          <div style={{ fontSize: '0.75rem', color: 'var(--text-muted)' }}>
                            {formatVND(displayedProducts.reduce((sum, p) => sum + (Number(p.totalExportAmount) || 0), 0))}
                          </div>
                        </td>
                      )}

                      {/* Cột Nhập theo từng kho (TFOOT) */}
                      {warehouses.map((wh) => {
                        if (!visibleMetrics.importWarehouses?.[wh.id]) return null;
                        const totQty = displayedProducts.reduce((sum, p) => {
                          const m = p.warehouseMetrics?.[wh.id] || p.warehouseMetrics?.[wh.id.toLowerCase()];
                          return sum + (Number(m?.importQty) || 0);
                        }, 0);
                        const totAmt = displayedProducts.reduce((sum, p) => {
                          const m = p.warehouseMetrics?.[wh.id] || p.warehouseMetrics?.[wh.id.toLowerCase()];
                          return sum + (Number(m?.importAmount) || 0);
                        }, 0);
                        return (
                          <td key={`tf-prod-imp-${wh.id}`} style={{ textAlign: 'right' }} className="mono">
                            <div style={{ fontWeight: 800, color: '#1d4ed8' }}>SL: {formatNumber(totQty)}</div>
                            <div style={{ fontSize: '0.75rem', color: 'var(--text-muted)' }}>{formatVND(totAmt)}</div>
                          </td>
                        );
                      })}

                      {/* Tổng Nhập (TFOOT) */}
                      {visibleMetrics.importTotal && (
                        <td style={{ textAlign: 'right' }} className="mono">
                          <div style={{ fontWeight: 800, color: '#1d4ed8' }}>
                            SL: {formatNumber(displayedProducts.reduce((sum, p) => sum + (Number(p.totalImportQty) || 0), 0))}
                          </div>
                          <div style={{ fontSize: '0.75rem', color: 'var(--text-muted)' }}>
                            {formatVND(displayedProducts.reduce((sum, p) => sum + (Number(p.totalImportAmount) || 0), 0))}
                          </div>
                        </td>
                      )}

                      {/* Đã Thu (TFOOT) */}
                      {visibleMetrics.receipt && (
                        <td style={{ textAlign: 'right', fontWeight: 800, color: '#16a34a' }} className="mono">
                          {formatVND(displayedProducts.reduce((sum, p) => sum + (Number(p.totalReceiptAmount) || 0), 0))}
                        </td>
                      )}

                      {/* Đã Chi (TFOOT) */}
                      {visibleMetrics.payment && (
                        <td style={{ textAlign: 'right', fontWeight: 800, color: '#dc2626' }} className="mono">
                          {formatVND(displayedProducts.reduce((sum, p) => sum + (Number(p.totalPaymentAmount) || 0), 0))}
                        </td>
                      )}
                    </>
                  ) : (
                    currentWarehouseObj && (
                      <>
                        {(visibleMetrics.exportWarehouses?.[currentWarehouseObj.id] || visibleMetrics.exportTotal) && (
                          <td style={{ textAlign: 'right' }} className="mono">
                            <div style={{ fontWeight: 800, color: '#ea580c' }}>
                              SL: {formatNumber(
                                displayedProducts.reduce((sum, p) => {
                                  const m = p.warehouseMetrics?.[currentWarehouseObj.id] || p.warehouseMetrics?.[currentWarehouseObj.id.toLowerCase()];
                                  return sum + (Number(m?.exportQty) || 0);
                                }, 0)
                              )}
                            </div>
                            <div style={{ fontSize: '0.75rem', color: 'var(--text-muted)' }}>
                              {formatVND(
                                displayedProducts.reduce((sum, p) => {
                                  const m = p.warehouseMetrics?.[currentWarehouseObj.id] || p.warehouseMetrics?.[currentWarehouseObj.id.toLowerCase()];
                                  return sum + (Number(m?.exportAmount) || 0);
                                }, 0)
                              )}
                            </div>
                          </td>
                        )}
                        {(visibleMetrics.importWarehouses?.[currentWarehouseObj.id] || visibleMetrics.importTotal) && (
                          <td style={{ textAlign: 'right' }} className="mono">
                            <div style={{ fontWeight: 800, color: '#1d4ed8' }}>
                              SL: {formatNumber(
                                displayedProducts.reduce((sum, p) => {
                                  const m = p.warehouseMetrics?.[currentWarehouseObj.id] || p.warehouseMetrics?.[currentWarehouseObj.id.toLowerCase()];
                                  return sum + (Number(m?.importQty) || 0);
                                }, 0)
                              )}
                            </div>
                            <div style={{ fontSize: '0.75rem', color: 'var(--text-muted)' }}>
                              {formatVND(
                                displayedProducts.reduce((sum, p) => {
                                  const m = p.warehouseMetrics?.[currentWarehouseObj.id] || p.warehouseMetrics?.[currentWarehouseObj.id.toLowerCase()];
                                  return sum + (Number(m?.importAmount) || 0);
                                }, 0)
                              )}
                            </div>
                          </td>
                        )}
                        {visibleMetrics.receipt && (
                          <td style={{ textAlign: 'right', fontWeight: 800, color: '#16a34a' }} className="mono">
                            {formatVND(
                              displayedProducts.reduce((sum, p) => {
                                const m = p.warehouseMetrics?.[currentWarehouseObj.id] || p.warehouseMetrics?.[currentWarehouseObj.id.toLowerCase()];
                                return sum + (Number(m?.receiptAmount) || 0);
                              }, 0)
                            )}
                          </td>
                        )}
                        {visibleMetrics.payment && (
                          <td style={{ textAlign: 'right', fontWeight: 800, color: '#dc2626' }} className="mono">
                            {formatVND(
                              displayedProducts.reduce((sum, p) => {
                                const m = p.warehouseMetrics?.[currentWarehouseObj.id] || p.warehouseMetrics?.[currentWarehouseObj.id.toLowerCase()];
                                return sum + (Number(m?.paymentAmount) || 0);
                              }, 0)
                            )}
                          </td>
                        )}
                      </>
                    )
                  )}

                  <td style={{ textAlign: 'right' }} className="mono" title="Tổng giá trị vốn = ∑(Tồn kho × Giá vốn)">
                    <span style={{ color: 'var(--primary)', fontWeight: 800 }}>{formatVND(summary.totalCostVal)}</span>
                  </td>
                  <td style={{ textAlign: 'right' }} className="mono" title="Tổng giá trị sỉ = ∑(Tồn kho × Giá sỉ)">
                    <span style={{ color: 'var(--warning-text)', fontWeight: 800 }}>{formatVND(summary.totalWholesaleVal)}</span>
                  </td>
                  <td style={{ textAlign: 'right' }} className="mono" title="Tổng giá trị lẻ = ∑(Tồn kho × Giá lẻ)">
                    <span style={{ color: 'var(--success-text)', fontWeight: 800 }}>{formatVND(summary.totalRetailVal)}</span>
                  </td>
                  <td style={{ textAlign: 'center' }}>-</td>
                </tr>
              </tfoot>
            )}
          </table>
        </div>
        </TableScrollContainer>
      )}

      {/* Modal Sổ Chi Tiết Nhập / Xuất / Thu / Chi Sản Phẩm */}
      {ledgerProduct && (
        <EntityTransactionLedger
          entityType="product"
          entityId={ledgerProduct.id}
          entityName={ledgerProduct.name}
          entityCode={ledgerProduct.sku}
          asModal={true}
          onClose={() => setLedgerProduct(null)}
        />
      )}

      {/* Pagination (15 items per page) */}
      <Pagination
        currentPage={currentPage}
        totalPages={totalPages}
        totalCount={totalCount}
        pageSize={15}
        onPageChange={(p) => setCurrentPage(p)}
        disabled={loading}
        itemLabel="sản phẩm"
      />
        </>
      )}

      <ProductFormModal
        isOpen={isCreateOpen}
        onClose={() => setIsCreateOpen(false)}
        mode="create"
        title={!isOverview && currentWarehouseObj ? `Thêm Mới Sản Phẩm Vào ${currentWarehouseObj.name}` : 'Thêm Mới Sản Phẩm & Khởi Tạo Kho'}
        submitLabel="Thêm sản phẩm"
        formData={formData}
        setFormData={setFormData}
        suppliers={suppliers}
        productUnits={productUnits}
        setProductUnits={setProductUnits}
        submitting={submitting}
        onSubmit={handleCreateSubmit}
        requireSku={false}
        showInitialStockSection={true}
        isOverview={isOverview}
        currentWarehouseObj={currentWarehouseObj}
        warehouses={warehouses}
      />

      <ProductFormModal
        isOpen={isEditOpen}
        onClose={() => setIsEditOpen(false)}
        mode="edit"
        title={`Chỉnh Sửa Thông Tin: ${selectedProduct?.name || ''}`}
        submitLabel="Lưu thay đổi"
        formData={formData}
        setFormData={setFormData}
        suppliers={suppliers}
        productUnits={productUnits}
        setProductUnits={setProductUnits}
        submitting={submitting}
        onSubmit={handleEditSubmit}
        requireSku={true}
      />

      <SubUnitsModal
        isOpen={isSubUnitOpen}
        onClose={() => setIsSubUnitOpen(false)}
        selectedProduct={selectedProduct}
        baseUom={formData.uom || selectedProduct?.uom}
        onBaseUomChange={(newUom) => setFormData((prev) => ({ ...prev, uom: newUom }))}
        units={productUnits}
        onUnitsChange={setProductUnits}
        submitting={submitting}
        onSave={handleSaveSubUnits}
      />

      <StockAdjustModal
        isOpen={isAdjustOpen}
        onClose={() => setIsAdjustOpen(false)}
        selectedProduct={selectedProduct}
        isOverview={isOverview}
        currentWarehouseObj={currentWarehouseObj}
        warehouses={warehouses}
        adjustData={adjustData}
        setAdjustData={setAdjustData}
        reasons={STOCK_ADJUST_REASONS}
        submitting={submitting}
        onSubmit={handleAdjustSubmit}
        getProductStockForWarehouse={getProductStockForWarehouse}
      />

      <WarehouseModals
        isRenameOpen={isRenameWarehouseOpen}
        onCloseRename={() => setIsRenameWarehouseOpen(false)}
        renameData={renameWarehouseData}
        setRenameData={setRenameWarehouseData}
        onSubmitRename={handleRenameWarehouseSubmit}
        isAddOpen={isAddWarehouseOpen}
        onCloseAdd={() => setIsAddWarehouseOpen(false)}
        addData={addWarehouseData}
        setAddData={setAddWarehouseData}
        onSubmitAdd={handleAddWarehouseSubmit}
        isDeleteConfirmOpen={isDeleteWhConfirmOpen}
        onCloseDeleteConfirm={() => setIsDeleteWhConfirmOpen(false)}
        warehouseToDelete={warehouseToDelete}
        onConfirmDelete={handleConfirmDeleteWarehouse}
        submitting={submitting}
      />


      <StockHistoryDrawer
        isOpen={isHistoryOpen}
        onClose={() => setIsHistoryOpen(false)}
        selectedProduct={selectedProduct}
        historyTimeMode={historyTimeMode}
        setHistoryTimeMode={setHistoryTimeMode}
        historyMonth={historyMonth}
        setHistoryMonth={setHistoryMonth}
        historyDate={historyDate}
        setHistoryDate={setHistoryDate}
        historyFromDate={historyFromDate}
        setHistoryFromDate={setHistoryFromDate}
        historyToDate={historyToDate}
        setHistoryToDate={setHistoryToDate}
        loadStockHistory={loadStockHistory}
        historyLoading={historyLoading}
        historyRecords={historyRecords}
        isOverview={isOverview}
        selectedWarehouse={selectedWarehouse}
        warehouses={warehouses}
      />
    </div>
  );
}
