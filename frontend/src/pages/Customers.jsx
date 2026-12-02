import React, { useState, useEffect, useMemo, useRef, useCallback } from 'react';
import {
  Users,
  Plus,
  Edit2,
  Sliders,
  History,
  Search,
  RefreshCw,
  Phone,
  Mail,
  MapPin,
  Printer,
  Menu,
  ChevronLeft,
  ChevronRight,
  MapPinned,
  ReceiptText,
  FileSpreadsheet,
} from 'lucide-react';
import { formatVND, parseJsonList, getCurrentMonthStr, getCurrentDateStr, getPartnerWarehouseDebt } from '../utils/formatters';
import { DEBT_ADJUST_REASONS } from '../utils/constants';
import { useNotification } from '../context/NotificationContext';
import { useExport } from '../context/ExportContext';
import SearchBar from '../components/common/SearchBar';
import SortDropdown from '../components/common/SortDropdown';
import PartnerDebtAdjustModal from '../components/partners/PartnerDebtAdjustModal';
import PartnerDebtHistoryDrawer from '../components/partners/PartnerDebtHistoryDrawer';
import PartnerFormModal from '../components/partners/PartnerFormModal';
import EmptyState from '../components/common/EmptyState';
import PrintVoucherModal from '../components/common/PrintVoucherModal';
import Pagination from '../components/common/Pagination';
import EntityTransactionLedger from '../components/common/EntityTransactionLedger';
import VoucherDetailModal from '../components/common/VoucherDetailModal';
import { customerService, settingService, warehouseService } from '../services';
import WarehouseMetricCheckboxes, { loadSavedMetrics, getMetricTimeParams, buildPriorityMetrics } from '../components/common/WarehouseMetricCheckboxes';
import useDragScroll from '../hooks/useDragScroll';
import TableScrollContainer from '../components/common/TableScrollContainer';

const CUSTOMER_SORT_OPTIONS = [
  { value: 'default', label: 'Sắp xếp: Mặc định' },
  { value: 'debt_desc', label: 'Công nợ: Nợ nhiều nhất → Ít nhất' },
  { value: 'debt_asc', label: 'Công nợ: Nợ ít nhất → Nhiều nhất' },
];

export default function Customers() {
  const tableContainerRef = useDragScroll();
  const historyTableRef = useDragScroll();
  const notify = useNotification();
  const { openExportModal } = useExport();

  const [customers, setCustomers] = useState([]);
  const [loading, setLoading] = useState(false);
  const [searchQuery, setSearchQuery] = useState('');
  const [selectedDebtWarehouse, setSelectedDebtWarehouse] = useState('all');
  const [historyWarehouse, setHistoryWarehouse] = useState('all');
  const [selectedRegion, setSelectedRegion] = useState('ALL'); // 'ALL' or specific region string
  const [sortBy, setSortBy] = useState('default');
  const regionTabsRef = useRef(null);

  // Pagination states (15 items per page)
  const [currentPage, setCurrentPage] = useState(1);
  const [totalPages, setTotalPages] = useState(1);
  const [totalCount, setTotalCount] = useState(0);
  const [totalReceivables, setTotalReceivables] = useState(0);
  const [totalPayables, setTotalPayables] = useState(0);

  // Checkbox metrics visibility (saved in localStorage, default all unticked)
  const [visibleMetrics, setVisibleMetrics] = useState(() =>
    loadSavedMetrics('dm_customer_metrics_v3')
  );

  const displayDebtReceivables = useMemo(() => {
    if (visibleMetrics.debtTotal) return totalReceivables;
    const checkedWhs = Object.keys(visibleMetrics.debtWarehouses || {}).filter((k) => visibleMetrics.debtWarehouses[k]);
    if (checkedWhs.length === 0) return 0;
    return customers.reduce((sum, c) => {
      const whDebtSum = checkedWhs.reduce((wSum, whId) => wSum + getPartnerWarehouseDebt(c, whId), 0);
      return sum + (whDebtSum > 0 ? whDebtSum : 0);
    }, 0);
  }, [visibleMetrics.debtTotal, visibleMetrics.debtWarehouses, totalReceivables, customers]);

  const displayDebtPayables = useMemo(() => {
    if (visibleMetrics.debtTotal) return totalPayables;
    const checkedWhs = Object.keys(visibleMetrics.debtWarehouses || {}).filter((k) => visibleMetrics.debtWarehouses[k]);
    if (checkedWhs.length === 0) return 0;
    return customers.reduce((sum, c) => {
      const whDebtSum = checkedWhs.reduce((wSum, whId) => wSum + getPartnerWarehouseDebt(c, whId), 0);
      return sum + (whDebtSum < 0 ? Math.abs(whDebtSum) : 0);
    }, 0);
  }, [visibleMetrics.debtTotal, visibleMetrics.debtWarehouses, totalPayables, customers]);
  const [allRegions, setAllRegions] = useState([]);
  const isFirstFilterChange = useRef(true);

  const [warehouses, setWarehouses] = useState(() => warehouseService.getWarehousesSync());
  useEffect(() => {
    warehouseService.getWarehouses().then((res) => {
      if (Array.isArray(res) && res.length > 0) setWarehouses(res);
    });
  }, []);


  const [ledgerCustomer, setLedgerCustomer] = useState(null);

  // Modals state
  const [isCreateOpen, setIsCreateOpen] = useState(false);
  const [isEditOpen, setIsEditOpen] = useState(false);
  const [isAdjustOpen, setIsAdjustOpen] = useState(false);
  const [isHistoryOpen, setIsHistoryOpen] = useState(false);
  const [isPrintModalOpen, setIsPrintModalOpen] = useState(false);
  const [printVoucher, setPrintVoucher] = useState(null);
  const [ownerInfo, setOwnerInfo] = useState(null);

  const [selectedCustomer, setSelectedCustomer] = useState(null);
  const [debtHistoryRecords, setDebtHistoryRecords] = useState([]);
  const [historyTimeMode, setHistoryTimeMode] = useState('all'); // 'all' | 'month' | 'day'
  const [selectedVoucherDetail, setSelectedVoucherDetail] = useState(null);
  const [historyMonth, setHistoryMonth] = useState(getCurrentMonthStr());
  const [historyDate, setHistoryDate] = useState(getCurrentDateStr());
  const [historyFromDate, setHistoryFromDate] = useState(getCurrentDateStr());
  const [historyToDate, setHistoryToDate] = useState(getCurrentDateStr());
  const [historyLoading, setHistoryLoading] = useState(false);

  // Form states
  const [formData, setFormData] = useState({
    code: '',
    name: '',
    contactName: '',
    phone: '',
    email: '',
    address: '',
    region: '',
    initialDebt: '',
    initialDebtWarehouse: 'warehouse1',
    notes: '',
  });

  // Extract unique regions list
  const regionOptions = useMemo(() => {
    return allRegions.map((r) => ({ id: r, value: r, label: r }));
  }, [allRegions]);

  const filteredCustomers = customers;
  const sortedCustomers = customers;

  const [adjustData, setAdjustData] = useState({
    mode: 'delta', // 'delta' or 'newDebt'
    delta: '',
    newDebt: 0,
    reason: DEBT_ADJUST_REASONS[0],
    note: '',
  });


  const [submitting, setSubmitting] = useState(false);

  const loadRegions = async () => {
    try {
      const regions = await customerService.getRegions();
      if (Array.isArray(regions)) {
        setAllRegions(regions);
      }
    } catch (e) {
      console.error(e);
    }
  };

  // Load Customers with server-side pagination (15 items/page)
  // Ticked metrics: records having data for them are listed first (server-side, before pagination)
  const priorityMetrics = buildPriorityMetrics(visibleMetrics, 'export');

  const loadCustomers = useCallback(async (page = currentPage) => {
    setLoading(true);
    try {
      const timeParams = getMetricTimeParams(visibleMetrics);
      const res = await customerService.getAll({
        page,
        pageSize: 15,
        q: searchQuery || undefined,
        region: selectedRegion !== 'ALL' ? selectedRegion : undefined,
        sortBy: sortBy !== 'default' ? sortBy : undefined,
        fromDate: timeParams.fromDate,
        toDate: timeParams.toDate,
        priorityMetrics,
      });

      if (res && res.items) {
        setCustomers(res.items);
        setCurrentPage(res.page || page);
        setTotalPages(res.totalPages || 1);
        setTotalCount(res.totalCount || 0);
        setTotalReceivables(res.totalReceivables || 0);
        setTotalPayables(res.totalPayables || 0);
      } else if (Array.isArray(res)) {
        setCustomers(res);
        setTotalCount(res.length);
        setTotalPages(Math.ceil(res.length / 15) || 1);
      }
    } catch (err) {
      notify.error(err.message || 'Không thể tải danh sách khách hàng');
    } finally {
      setLoading(false);
    }
  }, [currentPage, searchQuery, selectedRegion, sortBy, priorityMetrics, visibleMetrics.timeMode, visibleMetrics.timeDate, visibleMetrics.timeMonth, visibleMetrics.timeFromDate, visibleMetrics.timeToDate, notify]);

  // Initial load
  useEffect(() => {
    loadRegions();
    settingService.getSettings().then((res) => setOwnerInfo(res)).catch(() => {});
  }, []);

  // Fetch when page changes
  useEffect(() => {
    loadCustomers(currentPage);
  }, [currentPage]);

  // Reload current page when metric time filter changes
  const isFirstTimeChange = useRef(true);
  useEffect(() => {
    if (isFirstTimeChange.current) {
      isFirstTimeChange.current = false;
      return;
    }
    loadCustomers(currentPage);
  }, [visibleMetrics.timeMode, visibleMetrics.timeDate, visibleMetrics.timeMonth, visibleMetrics.timeFromDate, visibleMetrics.timeToDate]);

  // Reset to page 1 when filters or search change
  useEffect(() => {
    if (isFirstFilterChange.current) {
      isFirstFilterChange.current = false;
      return;
    }
    if (currentPage === 1) {
      loadCustomers(1);
    } else {
      setCurrentPage(1);
    }
  }, [selectedRegion, sortBy, searchQuery, priorityMetrics]);

  // Open Create
  const handleOpenCreate = () => {
    setFormData({
      code: '',
      name: '',
      contactName: '',
      phone: '',
      email: '',
      address: '',
      region: '',
      initialDebt: '',
      initialDebtWarehouse: 'warehouse1',
      notes: '',
    });
    setIsCreateOpen(true);
  };

  // Open Edit
  const handleOpenEdit = (customer) => {
    setSelectedCustomer(customer);
    setFormData({
      name: customer.name,
      contactName: customer.contactName || '',
      phone: parseJsonList(customer.phonesJson) || '',
      email: customer.email || '',
      address: parseJsonList(customer.addressesJson) || '',
      region: customer.region || '',
      notes: customer.notes || '',
    });
    setIsEditOpen(true);
  };

  // Open Adjust
  const handleOpenAdjust = (customer) => {
    setSelectedCustomer(customer);
    const targetWh = selectedDebtWarehouse !== 'all' ? selectedDebtWarehouse : 'warehouse1';
    setAdjustData({
      mode: 'delta',
      delta: '',
      warehouse: targetWh,
      newDebt: customer.warehouseDebts?.[targetWh] ?? 0,
      reason: DEBT_ADJUST_REASONS[0],
      note: '',
    });
    setIsAdjustOpen(true);
  };

  // Load Debt History via customerService
  const loadDebtHistory = async (customerId, period, warehouseOverride) => {
    setHistoryLoading(true);
    try {
      const params = typeof period === 'object' ? { ...period } : { month: period || undefined };
      const targetWh = warehouseOverride !== undefined ? warehouseOverride : historyWarehouse;
      if (targetWh && targetWh !== 'all') params.warehouse = targetWh;
      const records = await customerService.getDebtHistory(customerId, params);
      setDebtHistoryRecords(records || []);
    } catch (err) {
      notify.error(err.message || 'Không thể tải lịch sử sổ nợ khách hàng');
    } finally {
      setHistoryLoading(false);
    }
  };

  // Open Debt History via customerService
  const handleOpenHistory = async (customer) => {
    setSelectedCustomer(customer);
    setIsHistoryOpen(true);
    setSelectedVoucherDetail(null);
    const targetPeriod = historyTimeMode === 'all' ? undefined : (historyTimeMode === 'day' ? historyDate : (historyTimeMode === 'range' ? { fromDate: historyFromDate, toDate: historyToDate } : historyMonth));
    loadDebtHistory(customer.id, targetPeriod);
  };


  // Submit Create via customerService
  const handleCreateSubmit = async (e) => {
    e.preventDefault();
    setSubmitting(true);
    try {
      const phoneList = formData.phone ? formData.phone.split(/[,;/\n]+/).map((p) => p.trim()).filter(Boolean) : [];
      await customerService.create({
        ...formData,
        phones: phoneList,
        addresses: formData.address.trim() ? [formData.address.trim()] : [],
      });
      notify.success('Thêm khách hàng thành công!');
      setIsCreateOpen(false);
      loadCustomers();
    } catch (err) {
      notify.error(err.message || 'Thao tác thất bại');
    } finally {
      setSubmitting(false);
    }
  };

  // Submit Edit via customerService
  const handleEditSubmit = async (e) => {
    e.preventDefault();
    setSubmitting(true);
    try {
      const phoneList = formData.phone ? formData.phone.split(/[,;/\n]+/).map((p) => p.trim()).filter(Boolean) : [];
      await customerService.update(selectedCustomer.id, {
        ...formData,
        phones: phoneList,
        addresses: formData.address.trim() ? [formData.address.trim()] : [],
      });
      notify.success('Cập nhật khách hàng thành công!');
      setIsEditOpen(false);
      loadCustomers();
    } catch (err) {
      notify.error(err.message || 'Cập nhật thất bại');
    } finally {
      setSubmitting(false);
    }
  };

  // Submit Debt Adjust via customerService
  const handleAdjustSubmit = async (e) => {
    e.preventDefault();
    setSubmitting(true);
    try {
      const payload = {
        warehouse: adjustData.warehouse || 'warehouse1',
        reason: adjustData.reason,
        note: adjustData.note,
        delta: adjustData.mode === 'delta' ? Number(adjustData.delta || 0) : undefined,
        newDebt: adjustData.mode === 'newDebt' ? Number(adjustData.newDebt || 0) : undefined,
      };

      await customerService.adjustDebt(selectedCustomer.id, payload);
      notify.success('Điều chỉnh công nợ khách hàng thành công!');
      setIsAdjustOpen(false);
      loadCustomers();
    } catch (err) {
      notify.error(err.message || 'Điều chỉnh công nợ thất bại');
    } finally {
      setSubmitting(false);
    }
  };

  const scrollTabs = (direction) => {
    if (regionTabsRef.current) {
      const scrollAmount = direction === 'left' ? -220 : 220;
      regionTabsRef.current.scrollBy({ left: scrollAmount, behavior: 'smooth' });
    }
  };

  return (
    <div>
      {/* Header */}
      <div className="page-header">
        <div className="page-title-group">
          <h1 className="page-title">
            <Users size={28} color="var(--primary)" />
            <span>Quản Lý Khách Hàng & Công Nợ</span>
          </h1>
          <p className="page-subtitle">
            Theo dõi danh sách khách hàng và sổ nợ hai chiều
          </p>
        </div>
        <div className="page-actions">
          <button
            className="btn btn-outline"
            onClick={() => openExportModal({ tab: 'matrix', partnerType: 'customer' })}
            style={{ gap: '6px' }}
          >
            <FileSpreadsheet size={16} />
            <span>Xuất Excel</span>
          </button>
          <button className="btn btn-outline" onClick={loadCustomers} disabled={loading}>
            <RefreshCw size={16} className={loading ? 'animate-spin' : ''} />
            <span>Tải lại</span>
          </button>
          <button className="btn btn-primary" onClick={handleOpenCreate}>
            <Plus size={16} />
            <span>Thêm khách hàng mới</span>
          </button>
        </div>
      </div>

      {/* Filter Bar with 2-way Debt Totals & Sorting */}
      <div className="filter-bar">
        <SearchBar
          value={searchQuery}
          onChange={setSearchQuery}
          placeholder="Tìm theo tên khách, mã KH, số điện thoại, email..."
          style={{ flex: 1, minWidth: '280px' }}
        />

        <SortDropdown
          value={sortBy}
          onChange={setSortBy}
          options={CUSTOMER_SORT_OPTIONS}
          style={{ minWidth: '240px' }}
        />

        {/* Metric Checkboxes */}
        <WarehouseMetricCheckboxes
          warehouses={warehouses}
          visibleMetrics={visibleMetrics}
          onChange={setVisibleMetrics}
          showCashBook={true}
          showDebt={true}
          primaryDirection="export"
          storageKey="dm_customer_metrics_v3"
        />

        <div style={{ display: 'flex', alignItems: 'center', gap: '1.25rem', marginLeft: 'auto', flexWrap: 'wrap' }}>
          <div style={{ display: 'flex', alignItems: 'center', gap: '0.4rem' }}>
            <span style={{ fontSize: '0.8125rem', color: 'var(--text-secondary)' }}>{visibleMetrics.debtTotal ? 'Phải thu:' : 'Phải thu (kho):'}</span>
            <span className="mono" style={{ fontSize: '1.0625rem', fontWeight: 800, color: 'var(--danger)' }}>
              {formatVND(displayDebtReceivables)}
            </span>
          </div>
          <div style={{ display: 'flex', alignItems: 'center', gap: '0.4rem' }}>
            <span style={{ fontSize: '0.8125rem', color: 'var(--text-secondary)' }}>{visibleMetrics.debtTotal ? 'Phải trả:' : 'Phải trả (kho):'}</span>
            <span className="mono" style={{ fontSize: '1.0625rem', fontWeight: 800, color: 'var(--success)' }}>
              {formatVND(displayDebtPayables)}
            </span>
          </div>
        </div>
      </div>

      {/* Region Tabs Strip (Excel-like Sheet Tabs Bar) */}
      <div
        style={{
          display: 'flex',
          alignItems: 'center',
          backgroundColor: '#f8fafc',
          border: '1px solid var(--border-color, #e2e8f0)',
          borderRadius: 'var(--radius, 8px) var(--radius, 8px) 0 0',
          marginBottom: 0,
          position: 'relative',
          userSelect: 'none',
        }}
      >
        {/* Left Menu / Hamburger Icon */}
        <div
          style={{
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'center',
            padding: '0.6rem 0.75rem',
            color: 'var(--text-muted, #64748b)',
            borderRight: '1px solid var(--border-color, #e2e8f0)',
            backgroundColor: '#ffffff',
            flexShrink: 0,
          }}
          title="Danh sách khu vực"
        >
          <Menu size={16} />
        </div>

        {/* Scroll Left Button */}
        <button
          type="button"
          onClick={() => scrollTabs('left')}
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

        {/* Scrollable Tabs Container */}
        <div
          ref={regionTabsRef}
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
            if (regionTabsRef.current && e.deltaY !== 0) {
              regionTabsRef.current.scrollLeft += e.deltaY;
            }
          }}
        >
          {/* Tab 1: Công nợ tổng (Tất cả) */}
          <button
            type="button"
            onClick={() => setSelectedRegion('ALL')}
            style={{
              display: 'inline-flex',
              alignItems: 'center',
              gap: '6px',
              padding: '0.65rem 1rem',
              fontSize: '0.875rem',
              fontWeight: selectedRegion === 'ALL' ? 700 : 500,
              color: selectedRegion === 'ALL' ? '#0f172a' : '#64748b',
              backgroundColor: selectedRegion === 'ALL' ? '#ffffff' : 'transparent',
              border: 'none',
              cursor: 'pointer',
              borderBottom: selectedRegion === 'ALL' ? '3px solid #16a34a' : '3px solid transparent',
              transition: 'all 0.15s ease',
              flexShrink: 0,
            }}
          >
            <span>Tổng</span>
            <span
              style={{
                fontSize: '0.75rem',
                padding: '1px 6px',
                borderRadius: '10px',
                backgroundColor: selectedRegion === 'ALL' ? '#dcfce7' : '#e2e8f0',
                color: selectedRegion === 'ALL' ? '#166534' : '#475569',
                fontWeight: 600,
              }}
            >
              {totalCount}
            </span>
          </button>

          {/* Dynamic Region Tabs */}
          {allRegions.map((region) => {
            const isSelected = selectedRegion === region;
            const count = selectedRegion === 'ALL'
              ? customers.filter((c) => (c.region || '').trim() === region.trim()).length
              : isSelected
              ? totalCount
              : 0;
            return (
              <button
                key={region}
                type="button"
                onClick={() => setSelectedRegion(region)}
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
                  textTransform: 'uppercase',
                }}
              >
                <span>{region}</span>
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
          })}

          {/* Tab for customers without region if any */}
          {(selectedRegion === 'NONE' || customers.some((c) => !c.region || !c.region.trim())) && (
            <button
              type="button"
              onClick={() => setSelectedRegion('NONE')}
              style={{
                display: 'inline-flex',
                alignItems: 'center',
                gap: '6px',
                padding: '0.65rem 1rem',
                fontSize: '0.875rem',
                fontWeight: selectedRegion === 'NONE' ? 700 : 500,
                color: selectedRegion === 'NONE' ? '#0f172a' : '#64748b',
                backgroundColor: selectedRegion === 'NONE' ? '#ffffff' : 'transparent',
                border: 'none',
                cursor: 'pointer',
                borderBottom: selectedRegion === 'NONE' ? '3px solid #16a34a' : '3px solid transparent',
                transition: 'all 0.15s ease',
                flexShrink: 0,
                fontStyle: 'italic',
              }}
            >
              <span>Chưa phân khu vực</span>
              <span
                style={{
                  fontSize: '0.75rem',
                  padding: '1px 6px',
                  borderRadius: '10px',
                  backgroundColor: selectedRegion === 'NONE' ? '#dcfce7' : '#e2e8f0',
                  color: selectedRegion === 'NONE' ? '#166534' : '#475569',
                  fontWeight: 600,
                }}
              >
                {selectedRegion === 'NONE' ? totalCount : 0}
              </span>
            </button>
          )}
        </div>

        {/* Scroll Right Button */}
        <button
          type="button"
          onClick={() => scrollTabs('right')}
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

      {/* Customers Table */}
      {sortedCustomers.length === 0 && !loading ? (
        <EmptyState
          icon={Users}
          title={selectedRegion !== 'ALL' ? `Không có khách hàng thuộc khu vực "${selectedRegion}"` : "Không tìm thấy khách hàng"}
          description={selectedRegion !== 'ALL' ? 'Bạn có thể chọn khu vực khác hoặc chuyển về "Công nợ tổng".' : "Chưa có khách hàng nào được tạo hoặc không có kết quả phù hợp."}
          action={
            selectedRegion !== 'ALL' ? (
              <button className="btn btn-outline btn-sm" onClick={() => setSelectedRegion('ALL')}>
                <span>Xem tất cả khu vực</span>
              </button>
            ) : (
              <button className="btn btn-primary btn-sm" onClick={handleOpenCreate}>
                <Plus size={15} />
                <span>Thêm khách hàng ngay</span>
              </button>
            )
          }
        />
      ) : (
        <TableScrollContainer targetRef={tableContainerRef}>
        <div ref={tableContainerRef} className="table-responsive" style={{ borderTop: 'none', borderRadius: '0 0 var(--radius, 8px) var(--radius, 8px)' }}>
          <table className="data-table">
            <thead>
              <tr>
                <th>Mã KH</th>
                <th>Tên Khách Hàng</th>
                <th>Khu Vực</th>
                <th>Số Điện Thoại</th>
                <th>Địa Chỉ</th>
                {/* Cột Xuất theo từng kho & Tổng */}
                {warehouses.map((wh) => (
                  visibleMetrics.exportWarehouses?.[wh.id] ? (
                    <th key={`th-exp-${wh.id}`} style={{ textAlign: 'right', color: '#ea580c' }}>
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
                    <th key={`th-imp-${wh.id}`} style={{ textAlign: 'right', color: '#1d4ed8' }}>
                      Nhập {wh.shortName || wh.name}
                    </th>
                  ) : null
                ))}
                {visibleMetrics.importTotal && (
                  <th style={{ textAlign: 'right', color: '#1d4ed8', fontWeight: 800 }}>
                    Tổng Nhập
                  </th>
                )}

                {visibleMetrics.receipt && <th style={{ textAlign: 'right', color: '#16a34a' }}>Đã Thu</th>}
                {visibleMetrics.payment && <th style={{ textAlign: 'right', color: '#dc2626' }}>Đã Chi</th>}
                {/* Cột Công nợ theo từng kho */}
                {warehouses.map((wh) => (
                  visibleMetrics.debtWarehouses?.[wh.id] ? (
                    <th key={`th-debt-${wh.id}`} style={{ textAlign: 'right', color: '#7e22ce' }}>
                      Nợ {wh.shortName || wh.name}
                    </th>
                  ) : null
                ))}
                {/* Cột Công nợ Tổng */}
                {visibleMetrics.debtTotal && (
                  <>
                    <th style={{ textAlign: 'right' }}>Phải Thu</th>
                    <th style={{ textAlign: 'right' }}>Phải Trả</th>
                  </>
                )}
                <th style={{ textAlign: 'center' }}>Thao Tác</th>
              </tr>
            </thead>
            <tbody>
              {sortedCustomers.map((c) => {
                const isSelected = ledgerCustomer?.id === c.id;
                return (
                  <tr
                    key={c.id}
                    onClick={() => setLedgerCustomer(isSelected ? null : c)}
                    style={{
                      cursor: 'pointer',
                      backgroundColor: isSelected ? 'rgba(37, 99, 235, 0.08)' : undefined,
                      transition: 'background-color 0.15s ease',
                    }}
                    title="Bấm vào để xem sổ chi tiết Nhập / Xuất / Thu / Chi"
                  >
                    <td className="mono" style={{ fontWeight: 700, color: 'var(--primary)' }}>
                      {c.code}
                    </td>
                    <td>
                      <div style={{ fontWeight: 600 }}>{c.name}</div>
                      {c.email && (
                        <div style={{ fontSize: '0.75rem', color: 'var(--text-muted)', display: 'flex', alignItems: 'center', gap: '0.25rem', marginTop: '2px' }}>
                          <Mail size={12} />
                          <span>{c.email}</span>
                        </div>
                      )}
                    </td>
                    <td>
                      {c.region ? (
                        <span
                          style={{
                            display: 'inline-flex',
                            alignItems: 'center',
                            gap: '4px',
                            padding: '2px 8px',
                            fontSize: '0.75rem',
                            fontWeight: 600,
                            borderRadius: '4px',
                            backgroundColor: '#eff6ff',
                            color: '#1e40af',
                            border: '1px solid #bfdbfe',
                          }}
                        >
                          <MapPinned size={11} />
                          <span>{c.region}</span>
                        </span>
                      ) : (
                        <span style={{ color: 'var(--text-muted)', fontSize: '0.8125rem' }}>—</span>
                      )}
                    </td>
                    <td>
                      {c.phonesJson ? (
                        <div style={{ fontSize: '0.8125rem', display: 'flex', alignItems: 'center', gap: '0.35rem' }}>
                          <Phone size={13} color="var(--primary)" />
                          <span className="mono">{parseJsonList(c.phonesJson)}</span>
                        </div>
                      ) : (
                        '—'
                      )}
                    </td>
                    <td style={{ fontSize: '0.8125rem', maxWidth: '240px' }}>
                      {c.addressesJson ? (
                        <div style={{ display: 'flex', alignItems: 'flex-start', gap: '0.25rem' }}>
                          <MapPin size={12} style={{ flexShrink: 0, marginTop: '3px' }} />
                          <span style={{ overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>
                            {parseJsonList(c.addressesJson)}
                          </span>
                        </div>
                      ) : (
                        '—'
                      )}
                    </td>
                    {/* Các cột hiển thị theo Tick Box: Xuất từng kho */}
                    {warehouses.map((wh) => {
                      if (!visibleMetrics.exportWarehouses?.[wh.id]) return null;
                      const whExp = c.warehouseExports?.[wh.id] || c.warehouseExports?.[wh.id.toLowerCase()] || 0;
                      return (
                        <td key={`td-exp-${wh.id}`} style={{ textAlign: 'right' }} className="mono">
                          {whExp > 0 ? (
                            <span style={{ fontWeight: 700, color: '#ea580c' }}>{formatVND(whExp)}</span>
                          ) : (
                            <span style={{ color: 'var(--text-muted)' }}>0 ₫</span>
                          )}
                        </td>
                      );
                    })}

                    {/* Tổng Xuất */}
                    {visibleMetrics.exportTotal && (
                      <td style={{ textAlign: 'right' }} className="mono">
                        {c.totalExportAmount > 0 ? (
                          <span style={{ fontWeight: 800, color: '#ea580c' }}>{formatVND(c.totalExportAmount)}</span>
                        ) : (
                          <span style={{ color: 'var(--text-muted)' }}>0 ₫</span>
                        )}
                      </td>
                    )}

                    {/* Nhập từng kho */}
                    {warehouses.map((wh) => {
                      if (!visibleMetrics.importWarehouses?.[wh.id]) return null;
                      const whImp = c.warehouseImports?.[wh.id] || c.warehouseImports?.[wh.id.toLowerCase()] || 0;
                      return (
                        <td key={`td-imp-${wh.id}`} style={{ textAlign: 'right' }} className="mono">
                          {whImp > 0 ? (
                            <span style={{ fontWeight: 700, color: '#1d4ed8' }}>{formatVND(whImp)}</span>
                          ) : (
                            <span style={{ color: 'var(--text-muted)' }}>0 ₫</span>
                          )}
                        </td>
                      );
                    })}

                    {/* Tổng Nhập */}
                    {visibleMetrics.importTotal && (
                      <td style={{ textAlign: 'right' }} className="mono">
                        {c.totalImportAmount > 0 ? (
                          <span style={{ fontWeight: 800, color: '#1d4ed8' }}>{formatVND(c.totalImportAmount)}</span>
                        ) : (
                          <span style={{ color: 'var(--text-muted)' }}>0 ₫</span>
                        )}
                      </td>
                    )}

                    {/* Sổ quỹ */}
                    {visibleMetrics.receipt && (
                      <td style={{ textAlign: 'right' }} className="mono">
                        {c.totalReceiptAmount > 0 ? (
                          <span style={{ fontWeight: 700, color: '#16a34a' }}>{formatVND(c.totalReceiptAmount)}</span>
                        ) : (
                          <span style={{ color: 'var(--text-muted)' }}>0 ₫</span>
                        )}
                      </td>
                    )}
                    {visibleMetrics.payment && (
                      <td style={{ textAlign: 'right' }} className="mono">
                        {c.totalPaymentAmount > 0 ? (
                          <span style={{ fontWeight: 700, color: '#dc2626' }}>{formatVND(c.totalPaymentAmount)}</span>
                        ) : (
                          <span style={{ color: 'var(--text-muted)' }}>0 ₫</span>
                        )}
                      </td>
                    )}
                    {/* Cột Công nợ theo từng kho */}
                    {warehouses.map((wh) => {
                      if (!visibleMetrics.debtWarehouses?.[wh.id]) return null;
                      const whDebt = getPartnerWarehouseDebt(c, wh.id);
                      return (
                        <td key={`td-debt-${wh.id}`} style={{ textAlign: 'right' }} className="mono">
                          {whDebt > 0 ? (
                            <div>
                              <span style={{ fontWeight: 800, color: 'var(--danger)' }}>
                                {formatVND(whDebt)}
                              </span>
                              <div style={{ fontSize: '0.6875rem', color: 'var(--danger)', marginTop: '2px', fontWeight: 600 }}>
                                Phải thu
                              </div>
                            </div>
                          ) : whDebt < 0 ? (
                            <div>
                              <span style={{ fontWeight: 800, color: 'var(--success)' }}>
                                {formatVND(Math.abs(whDebt))}
                              </span>
                              <div style={{ fontSize: '0.6875rem', color: 'var(--success)', marginTop: '2px', fontWeight: 600 }}>
                                Phải trả
                              </div>
                            </div>
                          ) : (
                            <span style={{ color: 'var(--text-muted)' }}>0 ₫</span>
                          )}
                        </td>
                      );
                    })}

                    {/* Cột Công nợ Tổng */}
                    {visibleMetrics.debtTotal && (
                      <>
                        {/* Cột 1: Phải Thu (Khách nợ cửa hàng) */}
                        <td style={{ textAlign: 'right' }}>
                          {c.debt > 0 ? (
                            <div>
                              <span className="mono" style={{ fontWeight: 800, color: 'var(--danger)' }}>
                                {formatVND(c.debt)}
                              </span>
                            </div>
                          ) : (
                            <span style={{ color: 'var(--text-muted)' }}>0 ₫</span>
                          )}
                        </td>
                        {/* Cột 2: Phải Trả (Cửa hàng nợ khách / KH gửi tiền trước theo đợt) */}
                        <td style={{ textAlign: 'right' }}>
                          {c.debt < 0 ? (
                            <div>
                              <span className="mono" style={{ fontWeight: 800, color: 'var(--success)' }}>
                                {formatVND(Math.abs(c.debt))}
                              </span>
                              <div style={{ fontSize: '0.6875rem', color: 'var(--success)', marginTop: '2px', fontWeight: 600 }}>
                                KH gửi trước
                              </div>
                            </div>
                          ) : (
                            <span style={{ color: 'var(--text-muted)' }}>0 ₫</span>
                          )}
                        </td>
                      </>
                    )}
                    <td style={{ textAlign: 'center' }}>
                      <div style={{ display: 'inline-flex', gap: '0.35rem' }} onClick={(e) => e.stopPropagation()}>
                        <button
                          className="btn btn-outline btn-icon"
                          style={{ width: '32px', height: '32px', color: '#2563eb', borderColor: '#bfdbfe', backgroundColor: '#eff6ff' }}
                          title="Xem sổ chi tiết Nhập / Xuất / Thu / Chi (4 cột)"
                          onClick={() => setLedgerCustomer(c)}
                        >
                          <ReceiptText size={15} />
                        </button>
                        <button
                          className="btn btn-outline btn-icon"
                          style={{ width: '32px', height: '32px' }}
                          title="Sửa thông tin khách hàng"
                          onClick={() => handleOpenEdit(c)}
                        >
                          <Edit2 size={15} />
                        </button>

                        <button
                          className="btn btn-outline btn-icon"
                          style={{ width: '32px', height: '32px', color: 'var(--warning-text)' }}
                          title="Điều chỉnh công nợ"
                          onClick={() => handleOpenAdjust(c)}
                        >
                          <Sliders size={15} />
                        </button>
                        <button
                          className="btn btn-outline btn-icon"
                          style={{ width: '32px', height: '32px', color: 'var(--info-text)' }}
                          title="Xem sổ nợ / Lịch sử công nợ"
                          onClick={() => handleOpenHistory(c)}
                        >
                          <History size={15} />
                        </button>
                      </div>
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
        </TableScrollContainer>
      )}

      {/* Modal Sổ Chi Tiết Giao Dịch & Sổ Nợ Khách Hàng */}
      {ledgerCustomer && (
        <EntityTransactionLedger
          entityType="customer"
          entityId={ledgerCustomer.id}
          entityName={ledgerCustomer.name}
          entityCode={ledgerCustomer.code}
          asModal={true}
          onClose={() => setLedgerCustomer(null)}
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
        itemLabel="khách hàng"
      />

      <PartnerFormModal
        isOpen={isCreateOpen}
        onClose={() => setIsCreateOpen(false)}
        mode="create"
        partnerType="customer"
        formData={formData}
        setFormData={setFormData}
        regionOptions={regionOptions}
        submitting={submitting}
        onSubmit={handleCreateSubmit}
      />

      <PartnerFormModal
        isOpen={isEditOpen}
        onClose={() => setIsEditOpen(false)}
        mode="edit"
        partnerType="customer"
        selectedPartner={selectedCustomer}
        formData={formData}
        setFormData={setFormData}
        regionOptions={regionOptions}
        submitting={submitting}
        onSubmit={handleEditSubmit}
      />

      <PartnerDebtAdjustModal
        isOpen={isAdjustOpen}
        onClose={() => setIsAdjustOpen(false)}
        partnerType="customer"
        partner={selectedCustomer}
        adjustData={adjustData}
        setAdjustData={setAdjustData}
        reasons={DEBT_ADJUST_REASONS}
        submitting={submitting}
        onSubmit={handleAdjustSubmit}
      />

      <PartnerDebtHistoryDrawer
        isOpen={isHistoryOpen}
        onClose={() => setIsHistoryOpen(false)}
        partnerType="customer"
        partner={selectedCustomer}
        warehouses={warehouses}
        historyWarehouse={historyWarehouse}
        setHistoryWarehouse={setHistoryWarehouse}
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
        historyLoading={historyLoading}
        debtHistoryRecords={debtHistoryRecords}
        loadDebtHistory={loadDebtHistory}
        selectedVoucherDetail={selectedVoucherDetail}
        onSelectVoucherDetail={(r) => setSelectedVoucherDetail({ record: r, sourceType: r.sourceType, referenceType: r.referenceType, referenceId: r.referenceId, customer: selectedCustomer })}
      />

      {/* Modal Chi Tiết Chứng Từ (Phiếu xuất / nhập / thu / chi) bên trái */}
      <VoucherDetailModal
        isOpen={!!selectedVoucherDetail}
        onClose={() => setSelectedVoucherDetail(null)}
        voucherInfo={selectedVoucherDetail}
        placement="left"
      />

      {/* Print Voucher Modal */}
      <PrintVoucherModal
        isOpen={isPrintModalOpen}
        onClose={() => {
          setIsPrintModalOpen(false);
          setPrintVoucher(null);
        }}
        voucher={printVoucher?.voucher}
        type={printVoucher?.type || 'receipt'}
        ownerInfo={ownerInfo}
      />
    </div>
  );
}
