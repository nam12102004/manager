import React, { useState, useEffect, useMemo, useCallback } from 'react';
import {
  FileSpreadsheet,
  CalendarDays,
  Building,
  User,
  Package,
  X,
  Bookmark,
  Check,
  AlertTriangle,
  RefreshCw,
  Hash,
  Banknote,
  Tag,
  TrendingUp,
  ChevronLeft,
  ChevronRight,
  ChevronRight as ArrowStep,
  UserCheck,
} from 'lucide-react';
import { useExport } from '../context/ExportContext';
import { useNotification } from '../context/NotificationContext';
import MultiSearchableSelect from '../components/common/MultiSearchableSelect';
import ExcelPreview from '../components/common/ExcelPreview';
import { exportService, warehouseService, employeeService } from '../services';
import { getCurrentMonthStr, getCurrentDateStr } from '../utils/formatters';
import {
  PERIOD_MODES,
  GRANULARITIES,
  REPORT_TYPES,
  GROUP_BY_OPTIONS,
  getAllowedGranularities,
  estimateBucketCount,
  formatPeriodDescription,
} from '../utils/exportPeriod';

import {
  PRESET_STORAGE_KEY,
  BUILT_IN_PRESETS,
  REPORT_ACCENTS,
  STYLES,
  REPORT_ICONS,
} from '../components/excel-export/excelExportConstants';
import { ToggleCard, Switch } from '../components/excel-export/ExportControls';
import ExportJobsSidebar from '../components/excel-export/ExportJobsSidebar';
import EmployeeSalesTab from '../components/excel-export/EmployeeSalesTab';
import ExportSummaryCard from '../components/excel-export/ExportSummaryCard';

export default function ExcelExport() {
  const notify = useNotification();
  const { jobs, startReportExport, downloadJob, updateJobFileName, dismissJob } = useExport();

  const [activeTab, setActiveTab] = useState('report'); // 'report'
  const [submitting, setSubmitting] = useState(false);
  const [customFileName, setCustomFileName] = useState('');

  // Dependencies
  const [customers, setCustomers] = useState([]);
  const [suppliers, setSuppliers] = useState([]);
  const [products, setProducts] = useState([]);
  const [warehouses, setWarehouses] = useState([]);
  const [employees, setEmployees] = useState([]);
  const [loadingDeps, setLoadingDeps] = useState(false);

  // Employee Export configuration state
  const [empTargetMode, setEmpTargetMode] = useState('all'); // 'all' | 'single'
  const [selectedEmployeeId, setSelectedEmployeeId] = useState('');
  const [empTimeMode, setEmpTimeMode] = useState('month'); // 'month' | 'day' | 'range' | 'all'
  const [empMonth, setEmpMonth] = useState(getCurrentMonthStr());
  const [empDay, setEmpDay] = useState(getCurrentDateStr());
  const [empFromDate, setEmpFromDate] = useState(() => {
    const d = new Date();
    d.setDate(1);
    return getCurrentDateStr(d);
  });
  const [empToDate, setEmpToDate] = useState(getCurrentDateStr());
  const [employeeStats, setEmployeeStats] = useState([]);
  const [loadingEmpStats, setLoadingEmpStats] = useState(false);

  // Report configuration state
  const [reportType, setReportType] = useState('sales');
  const [periodMode, setPeriodMode] = useState('month');
  const [granularity, setGranularity] = useState('day');
  const [groupBy, setGroupBy] = useState('product');
  const [partnerType, setPartnerType] = useState('customer');
  const [debtMode, setDebtMode] = useState('from_beginning'); // 'from_beginning' | 'in_period'

  // Dynamic period values
  const [day, setDay] = useState(getCurrentDateStr());
  const [fromDate, setFromDate] = useState(() => {
    const d = new Date();
    d.setDate(1);
    return getCurrentDateStr(d);
  });
  const [toDate, setToDate] = useState(getCurrentDateStr());
  const [month, setMonth] = useState(getCurrentMonthStr());
  const [fromMonth, setFromMonth] = useState(`${new Date().getFullYear()}-01`);
  const [toMonth, setToMonth] = useState(getCurrentMonthStr());
  const [year, setYear] = useState(new Date().getFullYear());

  // Filter targets (multi-select arrays)
  const [selectedProductIds, setSelectedProductIds] = useState([]);
  const [selectedCustomerIds, setSelectedCustomerIds] = useState([]);
  const [selectedSupplierIds, setSelectedSupplierIds] = useState([]);
  const [selectedWarehouses, setSelectedWarehouses] = useState([]);
  const [selectedEmployeeIds, setSelectedEmployeeIds] = useState([]);
  const [enableWarehouseBreakdown, setEnableWarehouseBreakdown] = useState(false);

  // Metrics and output options
  const [includeQuantity, setIncludeQuantity] = useState(true);
  const [includeRevenue, setIncludeRevenue] = useState(true);
  const [includePrice, setIncludePrice] = useState(false);
  const [includeDetailSheet, setIncludeDetailSheet] = useState(true);

  // Presets state
  const [customPresets, setCustomPresets] = useState(() => {
    try {
      const saved = localStorage.getItem(PRESET_STORAGE_KEY);
      return saved ? JSON.parse(saved) : [];
    } catch {
      return [];
    }
  });
  const [activePresetId, setActivePresetId] = useState('preset-sales-product-day');
  const [isSavingPreset, setIsSavingPreset] = useState(false);
  const [newPresetName, setNewPresetName] = useState('');

  const allPresets = [...BUILT_IN_PRESETS, ...customPresets];

  const loadDependencies = () => {
    setLoadingDeps(true);
    Promise.all([
      exportService.getDependencies(),
      warehouseService.getWarehouses(),
      employeeService.getAll().catch(() => []),
    ])
      .then(([{ customers: custs, products: prods, suppliers: supps }, whList, empList]) => {
        setCustomers(custs || []);
        setSuppliers(supps || []);
        setProducts(prods || []);
        setWarehouses(whList || []);
        setEmployees(Array.isArray(empList) ? empList : []);
      })
      .catch((err) => console.error('Failed to load export dependencies', err))
      .finally(() => setLoadingDeps(false));
  };

  useEffect(() => {
    loadDependencies();
  }, []);

  // Load employee sales statistics based on the selected time filter
  const loadEmployeeStats = useCallback(async () => {
    setLoadingEmpStats(true);
    try {
      const params = {};
      if (empTimeMode === 'month' && empMonth) params.month = empMonth;
      else if (empTimeMode === 'day' && empDay) params.date = empDay;
      else if (empTimeMode === 'range') {
        if (empFromDate) params.fromDate = empFromDate;
        if (empToDate) params.toDate = empToDate;
      }
      const data = await employeeService.getAll(params);
      const list = Array.isArray(data) ? data : [];
      setEmployeeStats(list);
    } catch (err) {
      console.error('Failed to load employee stats', err);
    } finally {
      setLoadingEmpStats(false);
    }
  }, [empTimeMode, empMonth, empDay, empFromDate, empToDate]);

  useEffect(() => {
    if (activeTab === 'employee') {
      loadEmployeeStats();
    }
  }, [activeTab, loadEmployeeStats]);

  const shiftEmpMonth = (delta) => {
    const [y, m] = (empMonth || getCurrentMonthStr()).split('-').map(Number);
    const d = new Date(y, m - 1 + delta, 1);
    const nextY = d.getFullYear();
    const nextM = String(d.getMonth() + 1).padStart(2, '0');
    setEmpMonth(`${nextY}-${nextM}`);
  };

  const shiftEmpDay = (delta) => {
    const d = new Date(empDay || getCurrentDateStr());
    d.setDate(d.getDate() + delta);
    setEmpDay(getCurrentDateStr(d));
  };

  const persistPresets = (list) => {
    setCustomPresets(list);
    try {
      localStorage.setItem(PRESET_STORAGE_KEY, JSON.stringify(list));
    } catch (e) {
      console.error(e);
    }
  };

  // Auto-sync partnerType when switching to sales or purchases
  const handleSelectReportType = (nextType) => {
    setReportType(nextType);
    setActivePresetId(null);
    if (nextType === 'sales') setPartnerType('customer');
    else if (nextType === 'purchases') setPartnerType('supplier');
  };

  // Adjust granularities when periodMode changes
  const allowedGranularities = useMemo(() => {
    return getAllowedGranularities(periodMode, { fromDate, toDate, fromMonth, toMonth });
  }, [periodMode, fromDate, toDate, fromMonth, toMonth]);

  useEffect(() => {
    const isCurrentAllowed = allowedGranularities.some((g) => g.value === granularity);
    if (!isCurrentAllowed && allowedGranularities.length > 0) {
      setGranularity(allowedGranularities[0].value);
    }
  }, [allowedGranularities, granularity]);

  // Adjust GroupBy when reportType changes
  const allowedGroupBys = useMemo(() => {
    const def = REPORT_TYPES.find((r) => r.value === reportType);
    return def ? def.allowedGroupBys : ['product'];
  }, [reportType]);

  useEffect(() => {
    if (!allowedGroupBys.includes(groupBy)) {
      const def = REPORT_TYPES.find((r) => r.value === reportType);
      setGroupBy(def?.defaultGroupBy || allowedGroupBys[0] || 'product');
    }
  }, [allowedGroupBys, groupBy, reportType]);

  const periodParams = useMemo(
    () => ({ day, fromDate, toDate, month, fromMonth, toMonth, year }),
    [day, fromDate, toDate, month, fromMonth, toMonth, year]
  );

  // Estimated bucket count check
  const estimatedBuckets = useMemo(
    () => Math.round(estimateBucketCount(periodMode, granularity, periodParams)),
    [periodMode, granularity, periodParams]
  );

  // Date navigation helpers
  const shiftDay = (delta) => {
    const d = new Date(day || getCurrentDateStr());
    d.setDate(d.getDate() + delta);
    setDay(getCurrentDateStr(d));
    setActivePresetId(null);
  };

  const shiftMonth = (delta) => {
    const [y, m] = (month || getCurrentMonthStr()).split('-').map(Number);
    const d = new Date(y, m - 1 + delta, 1);
    setMonth(getCurrentMonthStr(d));
    setActivePresetId(null);
  };

  const applyQuickDayRange = (daysBack) => {
    const end = new Date();
    const start = new Date();
    start.setDate(end.getDate() - daysBack + 1);
    setFromDate(getCurrentDateStr(start));
    setToDate(getCurrentDateStr(end));
    setActivePresetId(null);
  };

  const applyQuickMonthRange = (monthsBack) => {
    const end = new Date();
    const start = new Date(end.getFullYear(), end.getMonth() - monthsBack + 1, 1);
    setFromMonth(getCurrentMonthStr(start));
    setToMonth(getCurrentMonthStr(end));
    setActivePresetId(null);
  };

  const toggleWarehouseChip = (whId) => {
    setActivePresetId(null);
    if (!enableWarehouseBreakdown) {
      setSelectedWarehouses((prev) => (prev.length === 1 && prev[0] === whId ? [] : [whId]));
    } else {
      setSelectedWarehouses((prev) =>
        prev.includes(whId) ? prev.filter((id) => id !== whId) : [...prev, whId]
      );
    }
  };

  const handleApplyPreset = (preset) => {
    setActivePresetId(preset.id);
    setActiveTab('report');

    if (preset.tab === 'employee') {
      return;
    }

    if (preset.reportType) setReportType(preset.reportType);
    if (preset.periodMode) setPeriodMode(preset.periodMode);
    else if (preset.timeScope) {
      setPeriodMode(preset.timeScope === 'custom' ? 'dayRange' : preset.timeScope);
    }
    if (preset.granularity) setGranularity(preset.granularity);
    if (preset.groupBy) setGroupBy(preset.groupBy);
    if (preset.partnerType) setPartnerType(preset.partnerType);
    if (preset.debtMode) setDebtMode(preset.debtMode);
    else if (preset.reportType === 'debt') setDebtMode('from_beginning');

    if (preset.includeQuantity !== undefined) setIncludeQuantity(preset.includeQuantity);
    if (preset.includeRevenue !== undefined) setIncludeRevenue(preset.includeRevenue);
    if (preset.includePrice !== undefined) setIncludePrice(preset.includePrice);
    if (preset.includeDetailSheet !== undefined) setIncludeDetailSheet(preset.includeDetailSheet);

    if (preset.selectedProductIds) setSelectedProductIds(preset.selectedProductIds);
    if (preset.selectedCustomerIds) setSelectedCustomerIds(preset.selectedCustomerIds);
    if (preset.selectedSupplierIds) setSelectedSupplierIds(preset.selectedSupplierIds);
    if (preset.selectedWarehouses) setSelectedWarehouses(preset.selectedWarehouses);
    if (preset.selectedEmployeeIds) setSelectedEmployeeIds(preset.selectedEmployeeIds);
    else if (preset.selectedEmployeeIds === undefined && preset.isBuiltIn) setSelectedEmployeeIds([]);
    if (preset.enableWarehouseBreakdown !== undefined) {
      setEnableWarehouseBreakdown(preset.enableWarehouseBreakdown);
    } else {
      setEnableWarehouseBreakdown(false);
    }
  };

  const handleSaveCustomPreset = () => {
    if (!newPresetName.trim()) {
      notify.warning('Vui lòng nhập tên cho mẫu xuất!');
      return;
    }
    const newPreset = {
      id: 'custom-' + Date.now(),
      name: newPresetName.trim(),
      isBuiltIn: false,
      tab: activeTab,
      reportType,
      periodMode,
      granularity,
      groupBy,
      partnerType,
      debtMode: reportType === 'debt' ? debtMode : undefined,
      day,
      fromDate,
      toDate,
      month,
      fromMonth,
      toMonth,
      year,
      selectedProductIds,
      selectedCustomerIds,
      selectedSupplierIds,
      selectedWarehouses,
      selectedEmployeeIds,
      enableWarehouseBreakdown,
      includeQuantity,
      includeRevenue,
      includePrice,
      includeDetailSheet,
      createdAt: new Date().toISOString(),
    };
    persistPresets([...customPresets, newPreset]);
    setActivePresetId(newPreset.id);
    setNewPresetName('');
    setIsSavingPreset(false);
    notify.success(`Đã lưu mẫu "${newPreset.name}"`);
  };

  const handleDeleteCustomPreset = (presetId, e) => {
    e.stopPropagation();
    persistPresets(customPresets.filter((p) => p.id !== presetId));
    if (activePresetId === presetId) setActivePresetId(null);
  };

  const touch = (setter) => (v) => {
    setter(v);
    setActivePresetId(null);
  };

  // Convert options for MultiSearchableSelect
  const customerOptions = useMemo(
    () =>
      customers.map((c) => ({
        id: c.id,
        value: c.id,
        label: c.name,
        code: c.code,
        phone: c.phone || '',
      })),
    [customers]
  );

  const supplierOptions = useMemo(
    () =>
      suppliers.map((s) => ({
        id: s.id,
        value: s.id,
        label: s.name,
        code: s.code,
        phone: s.phone || '',
      })),
    [suppliers]
  );

  const isSupplier = partnerType === 'supplier';

  const filteredProducts = useMemo(() => {
    if (isSupplier && selectedSupplierIds.length > 0) {
      const selectedSet = new Set(selectedSupplierIds.map((id) => Number(id)));
      return products.filter((p) => p.supplierId != null && selectedSet.has(Number(p.supplierId)));
    }
    return products;
  }, [products, isSupplier, selectedSupplierIds]);

  // Prune selected products that do not belong to the selected suppliers
  useEffect(() => {
    if (isSupplier && selectedSupplierIds.length > 0 && selectedProductIds.length > 0) {
      const validIds = new Set(filteredProducts.map((p) => p.id));
      setSelectedProductIds((prev) => {
        const next = prev.filter((id) => validIds.has(Number(id)));
        return next.length === prev.length ? prev : next;
      });
    }
  }, [filteredProducts, isSupplier, selectedSupplierIds]);

  const productOptions = useMemo(
    () =>
      filteredProducts.map((p) => ({
        id: p.id,
        value: p.id,
        label: p.name,
        code: p.sku,
        subLabel: p.uom || '',
      })),
    [filteredProducts]
  );

  const warehouseOptions = useMemo(
    () =>
      warehouses.map((w) => ({
        id: w.id,
        value: w.id,
        label: w.name,
        code: w.shortName || w.id,
      })),
    [warehouses]
  );

  const employeeOptions = useMemo(
    () =>
      employees.map((e) => ({
        id: e.id,
        value: e.id,
        label: e.name,
        code: e.code || `NV${e.id}`,
        phone: e.phone || '',
      })),
    [employees]
  );

  const showPartnerFilter =
    reportType !== 'inventory' &&
    (reportType === 'cashflow' ||
      reportType === 'debt' ||
      reportType === 'sales' ||
      reportType === 'purchases' ||
      (reportType === 'inout' && groupBy === 'product_partner'));

  const showPartnerTypeSwitcher =
    reportType === 'cashflow' ||
    reportType === 'debt' ||
    (reportType === 'inout' && groupBy === 'product_partner');

  const showProductFilter =
    reportType === 'sales' ||
    reportType === 'purchases' ||
    reportType === 'inventory' ||
    reportType === 'inout';

  const showWarehouseFilter =
    showProductFilter || reportType === 'debt';

  // Format summary labels
  const reportTypeMeta = REPORT_TYPES.find((r) => r.value === reportType);
  const periodText = formatPeriodDescription(periodMode, periodParams);
  const granularityLabel = GRANULARITIES.find((g) => g.value === granularity)?.label || 'Theo ngày';

  const defaultReportFileName = useMemo(() => {
    const typeMap = {
      sales: 'BaoCao_XuatHang_DoanhSo',
      purchases: 'BaoCao_NhapHang_ChiPhi',
      inventory: 'BaoCao_TonKho',
      inout: 'BaoCao_XuatNhapTon',
      cashflow: 'BaoCao_DongTien_ThuChi',
      debt: 'BaoCao_TongHop_CongNo',
    };
    const base = typeMap[reportType] || 'BaoCao';
    const cleanPeriod = (periodText || '').replace(/[\s\/\\]+/g, '_').replace(/[^a-zA-Z0-9_\-]/g, '');
    return `${base}_${cleanPeriod || 'DuLieu'}.xlsx`;
  }, [reportType, periodText]);

  const getGroupByDisplayLabel = (val) => {
    const partnerWord = isSupplier ? 'Nhà cung cấp' : 'Khách hàng';
    switch (val) {
      case 'product':
        return '📦 Theo sản phẩm';
      case 'product_partner':
        return `📦 Sản phẩm ▸ ${partnerWord}`;
      case 'partner':
        return `👤 Theo ${partnerWord.toLowerCase()}`;
      case 'partner_product':
        return `👤 ${partnerWord} ▸ Sản phẩm`;
      case 'warehouse_product':
        return '🏠 Kho hàng ▸ Sản phẩm';
      case 'employee':
        return '🧑‍💼 Theo nhân viên phụ trách';
      case 'employee_product':
        return '🧑‍💼 Nhân viên ▸ Sản phẩm';
      case 'employee_partner':
        return `🧑‍💼 Nhân viên ▸ ${partnerWord}`;
      default:
        return val;
    }
  };

  const partnerCountText =
    partnerType === 'customer'
      ? selectedCustomerIds.length === 0
        ? 'Tất cả khách hàng'
        : `${selectedCustomerIds.length} khách hàng`
      : selectedSupplierIds.length === 0
      ? 'Tất cả nhà cung cấp'
      : `${selectedSupplierIds.length} nhà cung cấp`;

  const productCountText =
    selectedProductIds.length === 0
      ? isSupplier && selectedSupplierIds.length > 0
        ? `Tất cả SP của ${selectedSupplierIds.length} NCC đã chọn (${filteredProducts.length} SP)`
        : 'Tất cả sản phẩm'
      : `${selectedProductIds.length} sản phẩm`;

  const isWhBreakdownActive = useMemo(() => {
    return (
      enableWarehouseBreakdown &&
      (selectedWarehouses.length > 1 || (selectedWarehouses.length === 0 && warehouses.length > 1))
    );
  }, [enableWarehouseBreakdown, selectedWarehouses, warehouses]);

  const warehouseCountText = useMemo(() => {
    if (selectedWarehouses.length === 0) {
      return isWhBreakdownActive ? 'Tất cả kho (tách cột)' : 'Tất cả kho';
    }
    return isWhBreakdownActive
      ? `${selectedWarehouses.length} kho (tách cột)`
      : `${selectedWarehouses.length} kho`;
  }, [selectedWarehouses, isWhBreakdownActive]);

  const metricsSummary = useMemo(() => {
    if (reportType === 'inventory') {
      const list = [];
      if (includeQuantity) list.push('Số lượng tồn');
      if (includeRevenue) list.push('Giá trị tồn');
      if (includePrice) list.push('Đơn giá vốn');
      return list.join(', ') || 'Chưa chọn';
    }
    if (reportType === 'inout') return 'Nhập, Xuất, Chênh lệch';
    if (reportType === 'cashflow') return 'Tổng thu, Tổng chi, Chênh lệch';
    if (reportType === 'debt') {
      return debtMode === 'from_beginning'
        ? 'Công nợ từ đầu (ĐK lũy kế, CK)'
        : 'Phát sinh trong kỳ (ĐK = 0, CK)';
    }
    const list = [];
    if (includeQuantity) list.push('Số lượng');
    if (includeRevenue) list.push(reportType === 'purchases' ? 'Tiền nhập' : 'Doanh số');
    if (includePrice) list.push('Đơn giá');
    return list.join(', ') || 'Chưa chọn';
  }, [reportType, debtMode, includeQuantity, includeRevenue, includePrice]);

  const canSubmit =
    activeTab === 'report'
      ? (reportType === 'inout' ||
          reportType === 'cashflow' ||
          reportType === 'debt' ||
          reportType === 'inventory' ||
          includeQuantity ||
          includeRevenue ||
          includePrice) &&
        estimatedBuckets <= 370
      : empTargetMode === 'all' || Boolean(selectedEmployeeId);

  // Mutual constraint: groupBy without product vs includePrice
  const isPriceBlockedGroup = groupBy === 'partner' || groupBy === 'employee' || groupBy === 'employee_partner';
  const isPriceAllowed =
    reportType === 'inventory' ||
    (reportType !== 'sales' && reportType !== 'purchases' && reportType !== 'employee_sales') ||
    !isPriceBlockedGroup;

  // Mutual filter: If currently in non-product group, includePrice cannot be active
  useEffect(() => {
    if ((reportType === 'sales' || reportType === 'purchases' || reportType === 'employee_sales') && isPriceBlockedGroup && includePrice) {
      setIncludePrice(false);
    }
  }, [reportType, isPriceBlockedGroup, includePrice]);

  const handleSelectGroupBy = (val) => {
    touch(setGroupBy)(val);
    if ((val === 'partner' || val === 'employee' || val === 'employee_partner') && includePrice) {
      setIncludePrice(false);
    }
  };

  const handleTogglePrice = () => {
    const nextVal = !includePrice;
    touch(setIncludePrice)(nextVal);
    // If turning on price while partner/employee without product is selected, auto switch to product group
    if (nextVal && isPriceBlockedGroup && (reportType === 'sales' || reportType === 'purchases' || reportType === 'employee_sales')) {
      setGroupBy(groupBy.startsWith('employee') ? 'employee_product' : 'product');
    }
  };

  const previewRequestDto = useMemo(() => {
    return {
      reportType,
      period: {
        mode: periodMode,
        date: periodMode === 'day' ? day : null,
        day: periodMode === 'day' ? day : null,
        fromDate: periodMode === 'dayRange' ? fromDate : null,
        toDate: periodMode === 'dayRange' ? toDate : null,
        month: periodMode === 'month' ? month : null,
        fromMonth: periodMode === 'monthRange' ? fromMonth : null,
        toMonth: periodMode === 'monthRange' ? toMonth : null,
        year: periodMode === 'year' ? Number(year) : null,
      },
      granularity,
      groupBy,
      partnerScope: partnerType,
      partnerType,
      productIds: selectedProductIds.length > 0 ? selectedProductIds.map(Number) : [],
      customerIds:
        partnerType === 'customer' && selectedCustomerIds.length > 0
          ? selectedCustomerIds.map(Number)
          : [],
      supplierIds:
        partnerType === 'supplier' && selectedSupplierIds.length > 0
          ? selectedSupplierIds.map(Number)
          : [],
      warehouses: selectedWarehouses.length > 0 ? selectedWarehouses : [],
      employeeIds: selectedEmployeeIds.length > 0 ? selectedEmployeeIds.map(Number) : [],
      breakdownByWarehouse: isWhBreakdownActive,
      includeQuantity,
      includeAmount: includeRevenue,
      includeRevenue,
      includeAvgPrice: includePrice,
      includePrice,
      debtMode: reportType === 'debt' ? debtMode : undefined,
      includeDetailSheet,
    };
  }, [
    reportType,
    debtMode,
    periodMode,
    day,
    fromDate,
    toDate,
    month,
    fromMonth,
    toMonth,
    year,
    granularity,
    groupBy,
    partnerType,
    selectedProductIds,
    selectedCustomerIds,
    selectedSupplierIds,
    selectedWarehouses,
    selectedEmployeeIds,
    isWhBreakdownActive,
    includeQuantity,
    includeRevenue,
    includePrice,
    includeDetailSheet,
  ]);

  const handleStartExport = async () => {
    if (!canSubmit || submitting) return;
    setSubmitting(true);
    try {
      if (activeTab === 'report') {
        const titleParts = [
          reportTypeMeta?.label || 'Báo cáo',
          periodText,
          granularityLabel,
        ];
        if (reportType === 'debt') {
          titleParts.push(debtMode === 'from_beginning' ? 'Công nợ từ đầu' : 'Chỉ phát sinh');
        }
        if (selectedProductIds.length > 0) titleParts.push(`${selectedProductIds.length} SP`);
        if (selectedEmployeeIds.length > 0) titleParts.push(`${selectedEmployeeIds.length} NV`);

        const finalFileName = customFileName.trim() || defaultReportFileName;
        await startReportExport(previewRequestDto, titleParts.join(' · '), finalFileName);
      } else if (activeTab === 'employee') {
        const params = {};
        if (empTargetMode === 'single' && selectedEmployeeId) {
          params.employeeId = Number(selectedEmployeeId);
        }
        if (empTimeMode === 'month' && empMonth) params.month = empMonth;
        else if (empTimeMode === 'day' && empDay) params.date = empDay;
        else if (empTimeMode === 'range') {
          if (empFromDate) params.fromDate = empFromDate;
          if (empToDate) params.toDate = empToDate;
        }

        const targetEmp = employees.find((e) => e.id === Number(selectedEmployeeId));
        const periodLabel =
          empTimeMode === 'month'
            ? empMonth
            : empTimeMode === 'day'
            ? empDay
            : empTimeMode === 'range'
            ? `${empFromDate}_den_${empToDate}`
            : 'ToanBo';
        const defaultFileName = targetEmp
          ? `BaoCao_DoanhSo_SP_${targetEmp.name.replace(/\s+/g, '_')}_${periodLabel}.xlsx`
          : `BaoCao_DoanhSo_NhanVien_${periodLabel}.xlsx`;

        const filename = await employeeService.exportExcel(params, defaultFileName);
        notify.success(`Đã xuất báo cáo Excel "${filename}" thành công!`);
      }
    } catch (err) {
      notify.error(err.message || 'Xuất Excel thất bại');
    } finally {
      setSubmitting(false);
    }
  };

  const handleQuickExportEmployee = async (emp) => {
    setSubmitting(true);
    try {
      const params = { employeeId: emp.id };
      if (empTimeMode === 'month' && empMonth) params.month = empMonth;
      else if (empTimeMode === 'day' && empDay) params.date = empDay;
      else if (empTimeMode === 'range') {
        if (empFromDate) params.fromDate = empFromDate;
        if (empToDate) params.toDate = empToDate;
      }
      const periodLabel =
        empTimeMode === 'month'
          ? empMonth
          : empTimeMode === 'day'
          ? empDay
          : empTimeMode === 'range'
          ? `${empFromDate}_den_${empToDate}`
          : 'ToanBo';
      const defaultFileName = `BaoCao_DoanhSo_SP_${emp.name.replace(/\s+/g, '_')}_${periodLabel}.xlsx`;
      const filename = await employeeService.exportExcel(params, defaultFileName);
      notify.success(`Đã xuất báo cáo Excel cho nhân viên "${emp.name}"!`);
    } catch (err) {
      notify.error(err.message || 'Xuất Excel nhân viên thất bại');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div>
      <style>{STYLES}</style>

      {/* Header */}
      <div className="page-header">
        <div className="page-title-group">
          <h1 className="page-title">
            <FileSpreadsheet size={28} color="var(--success)" />
            <span>Xuất Excel</span>
          </h1>
        </div>
        <div className="page-actions">
          <button className="btn btn-outline" onClick={loadDependencies} disabled={loadingDeps}>
            <RefreshCw size={16} className={loadingDeps ? 'animate-spin' : ''} />
            <span>Làm mới danh mục</span>
          </button>
        </div>
      </div>



      {/* Quick Presets */}
      <div className="xe-presets">
        <span className="xe-presets-label">
          <Bookmark size={13} />
          Mẫu nhanh
        </span>
        {allPresets.map((preset) => (
          <span
            key={preset.id}
            className={`xe-chip ${activePresetId === preset.id ? 'active' : ''} ${
              preset.isBuiltIn ? '' : 'custom'
            }`}
            onClick={() => handleApplyPreset(preset)}
            role="button"
            tabIndex={0}
            onKeyDown={(e) => e.key === 'Enter' && handleApplyPreset(preset)}
          >
            {activePresetId === preset.id && <Check size={12} strokeWidth={3} />}
            {preset.name}
            {!preset.isBuiltIn && (
              <button
                type="button"
                className="xe-chip-x"
                onClick={(e) => handleDeleteCustomPreset(preset.id, e)}
                title="Xóa mẫu"
                aria-label="Xóa mẫu"
              >
                <X size={12} />
              </button>
            )}
          </span>
        ))}
      </div>

      <div className="xe-layout">
        {/* LEFT: Configuration panel */}
        <div className="xe-card">
          {activeTab === 'report' ? (
            <>
              {/* Step 1: Report Type */}
              <div className="xe-section">
                <div className="xe-section-head">
                  <span className="xe-step">1</span>
                  <span className="xe-section-title">Loại báo cáo</span>
                </div>
                <div className="xe-report-grid">
                  {REPORT_TYPES.map((rt) => {
                    const IconComponent = REPORT_ICONS[rt.value] || TrendingUp;
                    const isActive = reportType === rt.value;
                    const accent = REPORT_ACCENTS[rt.value] || REPORT_ACCENTS.sales;
                    return (
                      <button
                        key={rt.value}
                        type="button"
                        className={`xe-report-card ${isActive ? 'active' : ''}`}
                        onClick={() => handleSelectReportType(rt.value)}
                        style={
                          isActive
                            ? {
                                borderColor: accent.color,
                                background: accent.bg,
                                boxShadow: `0 0 0 2px ${accent.glow}`,
                              }
                            : undefined
                        }
                      >
                        <div className="xe-report-card-top">
                          <div
                            className="xe-report-card-icon"
                            style={
                              isActive
                                ? { background: accent.color, color: '#ffffff' }
                                : { color: accent.color }
                            }
                          >
                            <IconComponent size={18} />
                          </div>
                          <span
                            className="xe-check"
                            style={
                              isActive
                                ? { background: accent.color, borderColor: accent.color, color: '#fff' }
                                : undefined
                            }
                          >
                            {isActive && <Check size={11} strokeWidth={3} />}
                          </span>
                        </div>
                        <div className="xe-report-card-title">{rt.label}</div>
                      </button>
                    );
                  })}
                </div>
              </div>

              {/* Step 2: Time Scope & Granularity (Hidden for Point-in-time Inventory) */}
              {reportType !== 'inventory' && (
              <div className="xe-section">
                <div className="xe-section-head">
                  <span className="xe-step">2</span>
                  <span className="xe-section-title">Thời gian & Mốc thống kê</span>
                </div>

                <div className="xe-time-grid">
                  {/* Left: Period Mode + Picker */}
                  <div>
                    <div className="xe-label">Khoảng thời gian</div>
                    <div className="xe-period-pills" role="tablist">
                      {PERIOD_MODES.map((pm) => (
                        <button
                          key={pm.value}
                          type="button"
                          role="tab"
                          aria-selected={periodMode === pm.value}
                          className={`xe-period-pill ${periodMode === pm.value ? 'active' : ''}`}
                          onClick={() => touch(setPeriodMode)(pm.value)}
                        >
                          {pm.label}
                        </button>
                      ))}
                    </div>

                    {/* Dynamic Time Picker Box */}
                    <div className="xe-time-picker-box">
                      {periodMode === 'day' && (
                        <>
                          <button
                            type="button"
                            className="xe-nav-btn"
                            onClick={() => shiftDay(-1)}
                            title="Ngày trước"
                          >
                            <ChevronLeft size={16} />
                          </button>
                          <input
                            type="date"
                            className="form-input mono"
                            style={{ width: 155, height: 34, padding: '4px 10px' }}
                            value={day}
                            onChange={(e) => touch(setDay)(e.target.value)}
                          />
                          <button
                            type="button"
                            className="xe-nav-btn"
                            onClick={() => shiftDay(1)}
                            title="Ngày sau"
                          >
                            <ChevronRight size={16} />
                          </button>
                          <button
                            type="button"
                            className="xe-quick-btn"
                            onClick={() => touch(setDay)(getCurrentDateStr())}
                          >
                            Hôm nay
                          </button>
                        </>
                      )}

                      {periodMode === 'dayRange' && (
                        <>
                          <div style={{ display: 'flex', alignItems: 'center', gap: 6, flexWrap: 'wrap' }}>
                            <input
                              type="date"
                              className="form-input mono"
                              style={{ width: 145, height: 34, padding: '4px 8px' }}
                              value={fromDate}
                              onChange={(e) => touch(setFromDate)(e.target.value)}
                            />
                            <ArrowStep size={14} color="var(--text-muted)" />
                            <input
                              type="date"
                              className="form-input mono"
                              style={{ width: 145, height: 34, padding: '4px 8px' }}
                              value={toDate}
                              onChange={(e) => touch(setToDate)(e.target.value)}
                            />
                          </div>
                          <div style={{ display: 'flex', gap: 5 }}>
                            <button type="button" className="xe-quick-btn" onClick={() => applyQuickDayRange(7)}>
                              7 ngày
                            </button>
                            <button type="button" className="xe-quick-btn" onClick={() => applyQuickDayRange(30)}>
                              30 ngày
                            </button>
                          </div>
                        </>
                      )}

                      {periodMode === 'month' && (
                        <>
                          <button
                            type="button"
                            className="xe-nav-btn"
                            onClick={() => shiftMonth(-1)}
                            title="Tháng trước"
                          >
                            <ChevronLeft size={16} />
                          </button>
                          <input
                            type="month"
                            className="form-input mono"
                            style={{ width: 155, height: 34, padding: '4px 10px' }}
                            value={month}
                            onChange={(e) => touch(setMonth)(e.target.value)}
                          />
                          <button
                            type="button"
                            className="xe-nav-btn"
                            onClick={() => shiftMonth(1)}
                            title="Tháng sau"
                          >
                            <ChevronRight size={16} />
                          </button>
                          <button
                            type="button"
                            className="xe-quick-btn"
                            onClick={() => touch(setMonth)(getCurrentMonthStr())}
                          >
                            Tháng này
                          </button>
                        </>
                      )}

                      {periodMode === 'monthRange' && (
                        <>
                          <div style={{ display: 'flex', alignItems: 'center', gap: 6, flexWrap: 'wrap' }}>
                            <input
                              type="month"
                              className="form-input mono"
                              style={{ width: 140, height: 34, padding: '4px 8px' }}
                              value={fromMonth}
                              onChange={(e) => touch(setFromMonth)(e.target.value)}
                            />
                            <ArrowStep size={14} color="var(--text-muted)" />
                            <input
                              type="month"
                              className="form-input mono"
                              style={{ width: 140, height: 34, padding: '4px 8px' }}
                              value={toMonth}
                              onChange={(e) => touch(setToMonth)(e.target.value)}
                            />
                          </div>
                          <div style={{ display: 'flex', gap: 5 }}>
                            <button type="button" className="xe-quick-btn" onClick={() => applyQuickMonthRange(3)}>
                              3 tháng
                            </button>
                            <button type="button" className="xe-quick-btn" onClick={() => applyQuickMonthRange(6)}>
                              6 tháng
                            </button>
                          </div>
                        </>
                      )}

                      {periodMode === 'year' && (
                        <>
                          <button
                            type="button"
                            className="xe-nav-btn"
                            onClick={() => touch(setYear)(Number(year) - 1)}
                            title="Năm trước"
                          >
                            <ChevronLeft size={16} />
                          </button>
                          <input
                            type="number"
                            min="2000"
                            max="2100"
                            className="form-input mono"
                            style={{ width: 110, height: 34, padding: '4px 10px', textAlign: 'center', fontWeight: 700 }}
                            value={year}
                            onChange={(e) => touch(setYear)(e.target.value)}
                          />
                          <button
                            type="button"
                            className="xe-nav-btn"
                            onClick={() => touch(setYear)(Number(year) + 1)}
                            title="Năm sau"
                          >
                            <ChevronRight size={16} />
                          </button>
                          <button
                            type="button"
                            className="xe-quick-btn"
                            onClick={() => touch(setYear)(new Date().getFullYear())}
                          >
                            Năm nay
                          </button>
                        </>
                      )}

                      {periodMode === 'all' && (
                        <span style={{ fontSize: '0.82rem', color: 'var(--text-secondary)', fontWeight: 500 }}>
                          Lấy toàn bộ dữ liệu lịch sử từ chứng từ đầu tiên đến hiện tại
                        </span>
                      )}
                    </div>
                  </div>

                  {/* Right: Column Granularity */}
                  <div>
                    <div className="xe-label">Mốc thống kê từng cột</div>
                    <div className="xe-gran-list">
                      {GRANULARITIES.map((g) => {
                        const isAllowed = allowedGranularities.some((a) => a.value === g.value);
                        const isActive = granularity === g.value;
                        const estCols = Math.round(
                          estimateBucketCount(periodMode, g.value, periodParams)
                        );
                        return (
                          <button
                            key={g.value}
                            type="button"
                            disabled={!isAllowed}
                            className={`xe-gran-card ${isActive ? 'active' : ''}`}
                            onClick={() => touch(setGranularity)(g.value)}
                          >
                            <span className="xe-gran-title">{g.label}</span>
                            <span className="xe-gran-badge">
                              {isAllowed ? `~${estCols} cột` : 'Khóa'}
                            </span>
                          </button>
                        );
                      })}
                    </div>
                  </div>
                </div>

                {estimatedBuckets > 370 && (
                  <div className="xe-warning-box">
                    <AlertTriangle size={16} />
                    <span>
                      Khoảng thời gian này vượt quá 370 cột. Vui lòng chọn mốc Theo tuần hoặc Theo tháng.
                    </span>
                  </div>
                )}
              </div>
              )}

              {/* Step 3: Grouping & Metrics */}
              <div className="xe-section">
                <div className="xe-section-head">
                  <span className="xe-step">{reportType === 'inventory' ? 2 : 3}</span>
                  <span className="xe-section-title">Gom nhóm & Tùy chọn hiển thị</span>
                </div>

                {/* Group By Cards */}
                <div style={{ marginBottom: 16 }}>
                  <div className="xe-label">Cấu trúc gom nhóm dòng</div>
                  <div className="xe-group-grid">
                    {GROUP_BY_OPTIONS.filter((g) => allowedGroupBys.includes(g.value)).map((g) => {
                      const isActive = groupBy === g.value;
                      const isPartnerOnly = g.value === 'partner';
                      const isEmployeeOnly = g.value === 'employee' || g.value === 'employee_partner';
                      const isBlockedByPrice =
                        (isPartnerOnly || isEmployeeOnly) &&
                        includePrice &&
                        (reportType === 'sales' || reportType === 'purchases' || reportType === 'employee_sales');

                      return (
                        <button
                          key={g.value}
                          type="button"
                          disabled={isBlockedByPrice}
                          className={`xe-group-card ${isActive ? 'active' : ''} ${
                            isBlockedByPrice ? 'disabled' : ''
                          }`}
                          onClick={() => {
                            if (isBlockedByPrice) return;
                            handleSelectGroupBy(g.value);
                          }}
                          title={
                            isBlockedByPrice
                              ? 'Không thể gom nhóm không có Sản phẩm khi đang chọn chỉ số Đơn giá (cần có Sản phẩm)'
                              : undefined
                          }
                        >
                          <span className="xe-group-radio">
                            {isActive && <Check size={10} strokeWidth={3} />}
                          </span>
                          <div style={{ display: 'flex', flexDirection: 'column', gap: 2 }}>
                            <span className="xe-group-text">{getGroupByDisplayLabel(g.value)}</span>
                            {isBlockedByPrice && (
                              <span style={{ fontSize: '0.68rem', color: 'var(--danger)', fontWeight: 600 }}>
                                Khóa (đang chọn Đơn giá)
                              </span>
                            )}
                          </div>
                        </button>
                      );
                    })}
                  </div>
                </div>

                {/* Metrics for Sales / Purchases / Inventory */}
                {(reportType === 'sales' || reportType === 'purchases' || reportType === 'inventory' || reportType === 'employee_sales') && (
                  <div style={{ marginBottom: 14 }}>
                    <div className="xe-label">
                      <span>Chỉ số hiển thị</span>
                      {!includeQuantity && !includeRevenue && !includePrice && (
                        <span style={{ color: 'var(--danger)', marginLeft: 8, fontWeight: 500 }}>
                          Chọn ít nhất Số lượng, {reportType === 'inventory' ? 'Giá trị tồn' : (reportType === 'purchases' ? 'Tiền nhập' : 'Doanh số')} hoặc Đơn giá
                        </span>
                      )}
                    </div>
                    <div className="xe-toggle-grid">
                      <ToggleCard
                        on={includeQuantity}
                        onClick={() => touch(setIncludeQuantity)(!includeQuantity)}
                        icon={Hash}
                        title={reportType === 'inventory' ? 'Số lượng tồn' : 'Số lượng'}
                      />
                      <ToggleCard
                        on={includeRevenue}
                        onClick={() => touch(setIncludeRevenue)(!includeRevenue)}
                        icon={Banknote}
                        title={reportType === 'inventory' ? 'Giá trị tồn' : (reportType === 'purchases' ? 'Tiền nhập' : 'Doanh số')}
                      />
                      <ToggleCard
                        on={includePrice}
                        onClick={handleTogglePrice}
                        disabled={!isPriceAllowed}
                        disabledTooltip="Không hỗ trợ khi chỉ gom nhóm Đối tác (cần có Sản phẩm)"
                        icon={Tag}
                        title={reportType === 'inventory' ? 'Đơn giá vốn' : 'Đơn giá'}
                      />
                    </div>
                  </div>
                )}

                {/* Debt calculation mode switcher */}
                {reportType === 'debt' && (
                  <div style={{ marginBottom: 16 }}>
                    <div className="xe-label" style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
                      <span>Phương thức tính công nợ</span>
                    </div>
                    <div className="xe-mode-grid" style={{ gridTemplateColumns: 'repeat(auto-fit, minmax(280px, 1fr))' }}>
                      <button
                        type="button"
                        className={`xe-mode-card ${debtMode === 'from_beginning' ? 'active' : ''}`}
                        onClick={() => touch(setDebtMode)('from_beginning')}
                      >
                        <span className="xe-mode-icon" style={{
                          background: debtMode === 'from_beginning' ? 'var(--primary-light)' : 'var(--bg-tertiary)',
                          color: debtMode === 'from_beginning' ? 'var(--primary)' : 'var(--text-muted)'
                        }}>
                          <Bookmark size={18} />
                        </span>
                        <div style={{ display: 'flex', flexDirection: 'column', gap: 3 }}>
                          <div style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
                            <span style={{ fontWeight: 700, fontSize: '0.875rem' }}>Công nợ từ đầu</span>
                            <span style={{
                              background: 'var(--primary)',
                              color: '#fff',
                              fontSize: '0.6875rem',
                              fontWeight: 700,
                              padding: '1px 6px',
                              borderRadius: 4
                            }}>
                              Mặc định
                            </span>
                          </div>
                          <span style={{ fontSize: '0.75rem', color: 'var(--text-secondary)', lineHeight: 1.35 }}>
                            Công nợ đầu kì sẽ là công nợ từ đầu tới khoảng thời gian lọc
                          </span>
                        </div>
                      </button>

                      <button
                        type="button"
                        className={`xe-mode-card ${debtMode === 'in_period' ? 'active' : ''}`}
                        onClick={() => touch(setDebtMode)('in_period')}
                      >
                        <span className="xe-mode-icon" style={{
                          background: debtMode === 'in_period' ? 'var(--info-light)' : 'var(--bg-tertiary)',
                          color: debtMode === 'in_period' ? 'var(--info)' : 'var(--text-muted)'
                        }}>
                          <CalendarDays size={18} />
                        </span>
                        <div style={{ display: 'flex', flexDirection: 'column', gap: 3 }}>
                          <span style={{ fontWeight: 700, fontSize: '0.875rem' }}>
                            Công nợ phát sinh trong khoảng thời gian đấy
                          </span>
                          <span style={{ fontSize: '0.75rem', color: 'var(--text-secondary)', lineHeight: 1.35 }}>
                            Đầu kỳ = 0, chỉ tính phát sinh tăng/giảm trong khoảng thời gian lọc
                          </span>
                        </div>
                      </button>
                    </div>
                  </div>
                )}

                {/* Detail sheet toggle */}
                <Switch
                  on={includeDetailSheet}
                  onChange={touch(setIncludeDetailSheet)}
                  label={reportType === 'inventory' ? 'Kèm sheet phân bổ tồn kho chi tiết theo từng kho' : 'Kèm sheet dữ liệu chi tiết từng giao dịch'}
                />
              </div>

              {/* Step 4: Target Filters */}
              <div className="xe-section">
                <div className="xe-section-head">
                  <span className="xe-step">{reportType === 'inventory' ? 3 : 4}</span>
                  <span className="xe-section-title">Bộ lọc đối tượng</span>
                </div>

                {/* Partner Type Switcher when applicable (cashflow, debt, inout with partner) */}
                {showPartnerTypeSwitcher && showPartnerFilter && (
                  <div className="xe-partner-tabs" role="tablist">
                    <button
                      type="button"
                      className={`xe-partner-tab ${!isSupplier ? 'active' : ''}`}
                      onClick={() => touch(setPartnerType)('customer')}
                    >
                      <User size={15} />
                      <span>Khách hàng</span>
                    </button>
                    <button
                      type="button"
                      className={`xe-partner-tab ${isSupplier ? 'active' : ''}`}
                      onClick={() => touch(setPartnerType)('supplier')}
                    >
                      <Building size={15} />
                      <span>Nhà cung cấp</span>
                    </button>
                  </div>
                )}

                <div className="xe-field-grid">
                  {/* Partner MultiSelect */}
                  {showPartnerFilter && (
                    <div>
                      <div className="xe-label">
                        {isSupplier ? (
                          <Building size={14} color="var(--warning)" />
                        ) : (
                          <User size={14} color="var(--primary)" />
                        )}
                        <span>{isSupplier ? 'Nhà cung cấp' : 'Khách hàng'}</span>
                      </div>

                      {isSupplier ? (
                        <MultiSearchableSelect
                          options={supplierOptions}
                          value={selectedSupplierIds}
                          onChange={touch(setSelectedSupplierIds)}
                          placeholder="Tất cả nhà cung cấp"
                          searchPlaceholder="Tìm NCC theo tên, mã, SĐT..."
                          disabled={loadingDeps}
                        />
                      ) : (
                        <MultiSearchableSelect
                          options={customerOptions}
                          value={selectedCustomerIds}
                          onChange={touch(setSelectedCustomerIds)}
                          placeholder="Tất cả khách hàng"
                          searchPlaceholder="Tìm khách hàng theo tên, mã, SĐT..."
                          disabled={loadingDeps}
                        />
                      )}
                    </div>
                  )}

                  {/* Product MultiSelect */}
                  {showProductFilter && (
                    <div>
                      <div className="xe-label">
                        <Package size={14} color="var(--primary)" />
                        <span>Sản phẩm</span>
                      </div>
                      <MultiSearchableSelect
                        options={productOptions}
                        value={selectedProductIds}
                        onChange={touch(setSelectedProductIds)}
                        placeholder={
                          isSupplier && selectedSupplierIds.length > 0
                            ? filteredProducts.length > 0
                              ? `Tất cả SP của ${selectedSupplierIds.length} NCC (${filteredProducts.length})`
                              : 'NCC đã chọn không có sản phẩm nào'
                            : 'Tất cả sản phẩm'
                        }
                        searchPlaceholder="Tìm theo tên sản phẩm, mã SKU..."
                        disabled={loadingDeps}
                      />
                    </div>
                  )}

                  {/* Employee MultiSelect */}
                  {(reportType === 'sales' || reportType === 'employee_sales') && (
                    <div>
                      <div className="xe-label">
                        <UserCheck size={14} color="#16a34a" />
                        <span>Nhân viên phụ trách</span>
                      </div>
                      <MultiSearchableSelect
                        options={employeeOptions}
                        value={selectedEmployeeIds}
                        onChange={touch(setSelectedEmployeeIds)}
                        placeholder="Tất cả nhân viên"
                        searchPlaceholder="Tìm theo tên, SĐT nhân viên..."
                        disabled={loadingDeps}
                      />
                    </div>
                  )}
                </div>

                {/* Warehouses */}
                {showWarehouseFilter && warehouses.length > 0 && (
                  <div style={{ marginTop: 14 }}>
                    <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', marginBottom: 8, flexWrap: 'wrap', gap: 8 }}>
                      <div className="xe-label" style={{ margin: 0 }}>
                        <Building size={14} color="var(--text-secondary)" />
                        <span>Kho hàng</span>
                      </div>

                      <label
                        className="xe-wh-breakdown-toggle"
                        style={{
                          display: 'inline-flex',
                          alignItems: 'center',
                          gap: 7,
                          fontSize: '0.8rem',
                          fontWeight: 600,
                          color: enableWarehouseBreakdown ? 'var(--primary)' : 'var(--text-secondary)',
                          cursor: 'pointer',
                          userSelect: 'none',
                        }}
                      >
                        <input
                          type="checkbox"
                          checked={enableWarehouseBreakdown}
                          onChange={(e) => {
                            const checked = e.target.checked;
                            setEnableWarehouseBreakdown(checked);
                            setActivePresetId(null);
                            if (!checked && selectedWarehouses.length > 1) {
                              setSelectedWarehouses(selectedWarehouses.slice(0, 1));
                            }
                          }}
                          style={{
                            width: 15,
                            height: 15,
                            accentColor: 'var(--primary)',
                            cursor: 'pointer',
                          }}
                        />
                        <span>
                          {reportType === 'inventory'
                            ? 'Tách cột tồn kho theo từng kho trên 1 sheet'
                            : reportType === 'debt'
                            ? 'Tách cột công nợ theo từng kho trên 1 sheet'
                            : 'Tách cột doanh số theo từng kho trên 1 sheet'}
                        </span>
                      </label>
                    </div>

                    {warehouses.length <= 6 ? (
                      <div className="xe-wh-chips">
                        <button
                          type="button"
                          className={`xe-wh-chip ${selectedWarehouses.length === 0 ? 'active' : ''}`}
                          onClick={() => {
                            setActivePresetId(null);
                            setSelectedWarehouses([]);
                          }}
                        >
                          {selectedWarehouses.length === 0 && <Check size={13} strokeWidth={3} />}
                          <span>Tất cả kho</span>
                        </button>
                        {warehouses.map((w) => {
                          const active = selectedWarehouses.includes(w.id);
                          return (
                            <button
                              key={w.id}
                              type="button"
                              className={`xe-wh-chip ${active ? 'active' : ''}`}
                              onClick={() => toggleWarehouseChip(w.id)}
                            >
                              {active && <Check size={13} strokeWidth={3} />}
                              <span>{w.shortName || w.name}</span>
                            </button>
                          );
                        })}
                      </div>
                    ) : (
                      <MultiSearchableSelect
                        options={warehouseOptions}
                        value={selectedWarehouses}
                        onChange={touch(setSelectedWarehouses)}
                        placeholder="Tất cả kho hàng"
                        searchPlaceholder="Tìm theo tên kho..."
                        disabled={loadingDeps}
                      />
                    )}
                  </div>
                )}
              </div>
            </>
          ) : (
            <EmployeeSalesTab
              empTargetMode={empTargetMode}
              setEmpTargetMode={setEmpTargetMode}
              selectedEmployeeId={selectedEmployeeId}
              setSelectedEmployeeId={setSelectedEmployeeId}
              employees={employees}
              empTimeMode={empTimeMode}
              setEmpTimeMode={setEmpTimeMode}
              empMonth={empMonth}
              setEmpMonth={setEmpMonth}
              empDay={empDay}
              setEmpDay={setEmpDay}
              empFromDate={empFromDate}
              setEmpFromDate={setEmpFromDate}
              empToDate={empToDate}
              setEmpToDate={setEmpToDate}
              shiftEmpMonth={shiftEmpMonth}
              shiftEmpDay={shiftEmpDay}
              loadingEmpStats={loadingEmpStats}
              loadEmployeeStats={loadEmployeeStats}
              employeeStats={employeeStats}
              submitting={submitting}
              onQuickExportEmployee={handleQuickExportEmployee}
            />
          )}
        </div>

        {/* RIGHT: Summary & Running export queue */}
        <div className="xe-side">
          <ExportSummaryCard
            activeTab={activeTab}
            reportType={reportType}
            reportTypeMeta={reportTypeMeta}
            periodText={periodText}
            granularityLabel={granularityLabel}
            estimatedBuckets={estimatedBuckets}
            groupBy={groupBy}
            getGroupByDisplayLabel={getGroupByDisplayLabel}
            showPartnerFilter={showPartnerFilter}
            partnerCountText={partnerCountText}
            showProductFilter={showProductFilter}
            productCountText={productCountText}
            showWarehouseFilter={showWarehouseFilter}
            warehouseCountText={warehouseCountText}
            isWhBreakdownActive={isWhBreakdownActive}
            selectedEmployeeIds={selectedEmployeeIds}
            metricsSummary={metricsSummary}
            debtMode={debtMode}
            includeDetailSheet={includeDetailSheet}
            empTargetMode={empTargetMode}
            employees={employees}
            selectedEmployeeId={selectedEmployeeId}
            empTimeMode={empTimeMode}
            empMonth={empMonth}
            empDay={empDay}
            empFromDate={empFromDate}
            empToDate={empToDate}
            employeeStats={employeeStats}
            defaultReportFileName={defaultReportFileName}
            customFileName={customFileName}
            setCustomFileName={setCustomFileName}
            canSubmit={canSubmit}
            submitting={submitting}
            onStartExport={handleStartExport}
            isSavingPreset={isSavingPreset}
            setIsSavingPreset={setIsSavingPreset}
            newPresetName={newPresetName}
            setNewPresetName={setNewPresetName}
            onSaveCustomPreset={handleSaveCustomPreset}
          />


          {/* Running & recent export jobs */}
          <ExportJobsSidebar
            jobs={jobs}
            downloadJob={downloadJob}
            updateJobFileName={updateJobFileName}
            dismissJob={dismissJob}
          />
        </div>
      </div>

      {/* Live Excel Template Preview */}
      {activeTab === 'report' && (
        <ExcelPreview
          requestPayload={previewRequestDto}
          includeDetailSheet={includeDetailSheet}
        />
      )}
    </div>
  );
}
